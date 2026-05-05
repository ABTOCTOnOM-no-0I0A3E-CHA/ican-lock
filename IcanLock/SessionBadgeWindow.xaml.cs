using System.Windows;

namespace IcanLock;

public partial class SessionBadgeWindow : Window
{
    public SessionBadgeWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            // Прижимаем к правому верхнему углу основного экрана
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - ActualWidth - 16;
            Top = workArea.Top + 16;
        };
    }

    public void SetTimerText(string text) => TimerText.Text = text;
}
