using System.IO;
using IcanLock.Services;
using Microsoft.Extensions.Configuration;

namespace IcanLock;

public partial class App : System.Windows.Application
{
    public static AppConfig Config { get; private set; } = null!;
    public static ApiClient Api { get; private set; } = null!;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile(configPath, optional: false)
            .Build();

        Config = configuration.Get<AppConfig>() ?? throw new InvalidOperationException("appsettings.json invalid");

        if (string.IsNullOrWhiteSpace(Config.Pc.HostName))
        {
            Config.Pc.HostName = Environment.MachineName;
        }

        Api = new ApiClient(Config);

        var window = new MainWindow();
        window.Show();
    }
}
