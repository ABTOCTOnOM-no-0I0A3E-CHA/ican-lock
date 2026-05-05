using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
using IcanLock.Services;
using Key = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextCompositionEventArgs = System.Windows.Input.TextCompositionEventArgs;

namespace IcanLock;

public partial class MainWindow : Window
{
    private readonly KeyboardHook _hook = new();
    private readonly DispatcherTimer _heartbeatTimer = new();
    private readonly DispatcherTimer _sessionTickTimer = new();
    private readonly DispatcherTimer _clockTimer = new();
    private DateTime? _sessionEndsAt;
    private bool _warningShown;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        BrandTitle.Text = App.Config.Branding.Title;
        BrandSubtitle.Text = App.Config.Branding.Subtitle;
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _hook.Enable();
        StartClock();

        // Первая настройка: если StudioId не привязан — показываем мастер
        // выбора студии. Лок-экран до этого не запускаем.
        if (string.IsNullOrEmpty(App.Config.Pc.StudioId))
        {
            Hide();
            var setup = new SetupWindow();
            var ok = setup.ShowDialog() == true;
            if (!ok)
            {
                System.Windows.Application.Current.Shutdown();
                return;
            }
            Show();
        }

        StartHeartbeat();
        await CheckExistingSessionAsync();
        ShowLockScreen();
        PinBox.Focus();
    }

    private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // Юзер не может закрыть kiosk через Alt+F4 / системное меню окна.
        // Закрытие разрешено ТОЛЬКО через Environment.Exit() из UpdateService
        // (он минует этот хендлер). Если кто-то послал Close любым другим
        // путём — отклоняем.
        e.Cancel = true;
    }

    private void StartClock()
    {
        _clockTimer.Interval = TimeSpan.FromSeconds(1);
        _clockTimer.Tick += (_, _) =>
        {
            ClockText.Text = DateTime.Now.ToString("dd MMMM yyyy  HH:mm:ss");
        };
        _clockTimer.Start();
    }

    private void StartHeartbeat()
    {
        _heartbeatTimer.Interval = TimeSpan.FromSeconds(App.Config.Session.HeartbeatSeconds);
        _heartbeatTimer.Tick += async (_, _) => await SendHeartbeatAsync();
        _heartbeatTimer.Start();
        _ = SendHeartbeatAsync();
    }

    private async Task SendHeartbeatAsync()
    {
        try
        {
            var lockState = _sessionEndsAt is not null ? "active" : "locked";
            var result = await App.Api.HeartbeatAsync(lockState, rustdeskId: null);

            // Если бэк говорит что сессия закончилась (или была force-locked
            // из админки) — у нас нет sessionEndsAt → ничего не делаем.
            // Если у нас есть активная сессия, а бэк показывает null —
            // значит админ её завершил, надо заблокировать.
            if (result.SessionEndsAt is null && _sessionEndsAt is not null)
            {
                ExpireSession("Сессия завершена администратором");
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"heartbeat fail: {ex.Message}");
        }
    }

    private async Task CheckExistingSessionAsync()
    {
        // После ребута Windows внутри сессии — узнаем у бэка, не восстанавливать ли.
        try
        {
            var state = await App.Api.GetHostStateAsync();
            if (state.CurrentBooking is not null && state.CurrentBooking.SessionEndsAt > DateTime.UtcNow)
            {
                StartSession(state.CurrentBooking.SessionEndsAt);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"state check fail: {ex.Message}");
        }
    }

    private void ShowLockScreen()
    {
        // Закрываем мини-таймер (если показан после прошлой сессии)
        _badgeWindow?.Close();
        _badgeWindow = null;

        Show();
        Topmost = true;
        WindowState = WindowState.Maximized;
        Activate();
        PinBox.Clear();
        PinBox.Focus();
    }

    private SessionBadgeWindow? _badgeWindow;

    private void HideLockScreen()
    {
        // ПОЛНОСТЬЮ скрываем главное окно. Explorer работает как обычный
        // shell, юзер видит нативный рабочий стол со всеми иконками.
        // Поверх показываем маленькое отдельное окно-badge с таймером.
        Hide();

        if (_badgeWindow == null)
        {
            _badgeWindow = new SessionBadgeWindow(this);
            _badgeWindow.Show();
        }
        else
        {
            _badgeWindow.Show();
        }
    }

    /// <summary>
    /// Зовётся из MenuWindow когда юзер жмёт «Заблокировать сейчас».
    /// Возвращает lock-экран без закрытия программ — на случай если
    /// юзер отойдёт от ПК и захочет потом вернуться по тому же PIN.
    /// </summary>
    public void RequestLockNow()
    {
        _badgeWindow?.Close();
        _badgeWindow = null;
        Show();
        Topmost = true;
        WindowState = WindowState.Maximized;
        Activate();
        PinBox.Clear();
        PinBox.Focus();
        StatusText.Text = "Сессия активна, введите PIN чтобы вернуться";
        StatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
    }

    /// <summary>
    /// Зовётся из MenuWindow когда юзер жмёт «Завершить сессию досрочно».
    /// Закрывает программы и помечает бронь как завершённую.
    /// </summary>
    public async void RequestEndSession()
    {
        // TODO: дёрнуть бек /bookings/{id}/end-session чтобы он пометил
        // бронь completed. Пока локально expire-аем — бек сам подхватит
        // через payment-sync worker.
        await Task.Yield();
        ExpireSession("Сессия завершена пользователем");
    }

    public void UpdateBadgeText(string text)
    {
        _badgeWindow?.SetTimerText(text);
    }

    private void StartSession(DateTime endsAtUtc)
    {
        _sessionEndsAt = endsAtUtc;
        _warningShown = false;
        UpdateService.IsSessionActive = true;
        HideLockScreen();
        StartExplorer();

        _sessionTickTimer.Interval = TimeSpan.FromSeconds(1);
        _sessionTickTimer.Tick -= SessionTick;
        _sessionTickTimer.Tick += SessionTick;
        _sessionTickTimer.Start();
    }

    private void SessionTick(object? sender, EventArgs e)
    {
        if (_sessionEndsAt is null) return;

        var remaining = _sessionEndsAt.Value - DateTime.UtcNow;
        if (remaining.TotalSeconds <= 0)
        {
            ExpireSession("Время сессии вышло");
            return;
        }

        var text = remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Minutes:00}:{remaining.Seconds:00}";
        UpdateBadgeText(text);

        if (!_warningShown && remaining.TotalMinutes <= App.Config.Session.WarningMinutesBeforeEnd)
        {
            _warningShown = true;
            ShowWarning(remaining);
        }
    }

    private void ShowWarning(TimeSpan remaining)
    {
        // Показ системного MessageBox перекроет даже full-screen игры.
        // Не блокируем main thread — спросим в отдельном потоке.
        Task.Run(() =>
        {
            System.Windows.MessageBox.Show(
                $"Сессия закончится через {(int)Math.Ceiling(remaining.TotalMinutes)} мин. " +
                "Сохраните файлы и выйдите из программ.",
                "ICAN — внимание",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        });
    }

    private void ExpireSession(string reason)
    {
        _sessionEndsAt = null;
        _warningShown = false;
        UpdateService.IsSessionActive = false;
        _sessionTickTimer.Stop();
        KillUserPrograms();
        ShowLockScreen();
        StatusText.Text = reason;
    }

    private void StartExplorer()
    {
        try
        {
            // explorer.exe сам найдёт что показать. Если уже запущен — ничего.
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"explorer start fail: {ex.Message}");
        }
    }

    private void KillUserPrograms()
    {
        // Грубовато, но по сути нам надо «вернуть систему в чистое состояние»
        // в момент окончания сессии. Список процессов которые НЕ трогаем —
        // системные + сам IcanLock.
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "IcanLock", "explorer", "dwm", "winlogon", "csrss",
            "services", "lsass", "svchost", "RuntimeBroker",
            "ApplicationFrameHost", "ShellExperienceHost",
            "rustdesk", "rustdesk_service",
        };

        var currentSession = Process.GetCurrentProcess().SessionId;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.SessionId != currentSession) continue;
                if (keep.Contains(p.ProcessName)) continue;
                if (p.Id == Process.GetCurrentProcess().Id) continue;
                p.Kill();
            }
            catch
            {
                // игнорим — не у всех процессов мы можем читать инфо
            }
        }
    }

    // ─────────── PIN-box ввод ───────────

    private void PinBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        // Только цифры
        if (!Regex.IsMatch(e.Text, @"^\d+$")) e.Handled = true;
    }

    private void PinBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _ = TryRedeemAsync();
        }
    }

    private async void PinBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        // Авто-redeem при вводе 6 цифр (без Enter)
        if (PinBox.Text.Length == 6 && Regex.IsMatch(PinBox.Text, @"^\d{6}$"))
        {
            await TryRedeemAsync();
        }
    }

    private void ChangeStudioBtn_Click(object sender, RoutedEventArgs e)
    {
        var setup = new SetupWindow { Owner = this };
        setup.ShowDialog();
    }

    private async void UpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        UpdateStatusText.Text = "Проверяем сервер…";
        UpdateBtn.IsEnabled = false;
        try
        {
            await App.Updater.ForceCheckAsync();
            // Если апдейт был — мы уже не здесь (процесс выходит и
            // запускает обновлённый exe). Если до сих пор тут — значит
            // версия совпадает с сервером.
            UpdateStatusText.Text = $"Актуальная версия " +
                System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = "Ошибка: " + ex.Message;
        }
        finally
        {
            UpdateBtn.IsEnabled = true;
        }
    }

    private async Task TryRedeemAsync()
    {
        if (_busy) return;
        var pin = PinBox.Text;
        if (!Regex.IsMatch(pin, @"^\d{6}$"))
        {
            StatusText.Text = "PIN должен быть 6 цифр";
            return;
        }

        _busy = true;
        StatusText.Text = "Проверяем код…";
        StatusText.Foreground = System.Windows.Media.Brushes.White;

        try
        {
            var result = await App.Api.RedeemPinAsync(pin);
            StartSession(result.SessionEndsAt);
        }
        catch (ApiException ex)
        {
            StatusText.Foreground = System.Windows.Media.Brushes.Red;
            StatusText.Text = ex.Message;
            PinBox.Clear();
        }
        catch (Exception ex)
        {
            StatusText.Foreground = System.Windows.Media.Brushes.Red;
            StatusText.Text = $"Ошибка сети: {ex.Message}";
            PinBox.Clear();
        }
        finally
        {
            _busy = false;
            PinBox.Focus();
        }
    }

    // ─────────── click-through для активной сессии ───────────

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

    private void SetClickThrough(bool enabled)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        var ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        if (enabled) ex |= WS_EX_TRANSPARENT | WS_EX_LAYERED;
        else ex &= ~WS_EX_TRANSPARENT;
        SetWindowLong(hwnd, GWL_EXSTYLE, ex);
    }
}
