using System.Windows;
using Microsoft.Win32;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;

namespace IcanLock;

public partial class MenuWindow : Window
{
    private readonly MainWindow _main;

    public MenuWindow(MainWindow main)
    {
        InitializeComponent();
        _main = main;
        CurrentStudioText.Text = string.IsNullOrEmpty(App.Config.Pc.StudioId)
            ? "(не задана)"
            : App.Config.Pc.StudioId;
    }

    private void LockBtn_Click(object sender, RoutedEventArgs e)
    {
        Close();
        _main.RequestLockNow();
    }

    private void EndBtn_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Завершить сессию? Все открытые приложения закроются.",
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;
        Close();
        _main.RequestEndSession();
    }

    private void ChangeStudioBtn_Click(object sender, RoutedEventArgs e)
    {
        var setup = new SetupWindow { Owner = this };
        if (setup.ShowDialog() == true)
        {
            CurrentStudioText.Text = App.Config.Pc.StudioId;
            StatusText.Text = "Студия изменена. Применится при следующем heartbeat.";
            StatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
        }
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
}
