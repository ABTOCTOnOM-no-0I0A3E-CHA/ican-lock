using System.Windows;

namespace IcanLock;

public partial class SessionBadgeWindow : Window
{
    private readonly MainWindow _main;

    public SessionBadgeWindow(MainWindow main)
    {
        InitializeComponent();
        _main = main;
        Loaded += (_, _) =>
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - ActualWidth - 16;
            Top = workArea.Top + 16;
        };
    }

    public void SetTimerText(string text) => TimerText.Text = text;

    private void Border_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var menu = new MenuWindow(_main);
        menu.Owner = this;
        menu.ShowDialog();
    }
}
