using IcanLock.Services;

namespace IcanLock;

public partial class App : System.Windows.Application
{
    public static AppConfig Config { get; private set; } = null!;
    public static ApiClient Api { get; private set; } = null!;
    public static UpdateService Updater { get; private set; } = null!;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        Config = AppConfig.Load();
        Api = new ApiClient(Config);
        Updater = new UpdateService();

        var window = new MainWindow();
        window.Show();
    }
}
