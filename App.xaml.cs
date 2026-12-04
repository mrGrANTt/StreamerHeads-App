using StreamerHeads.Overlay;
using StreamerHeads.Skins;
using StreamerHeads.Twitch;
using StreamerHeads.UI;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;

namespace StreamerHeads;

public partial class App : Application
{
    private static readonly Dictionary<string, CommandHandler> COMMANDS_TYPS = new()
    {
        {":skin", SkinsGrabber.SkinCommandHandle},
    };

    private static TwitchBotContainer bot = new TwitchBotContainer();
    private static OverlayServer server = new OverlayServer();
    private static CancellationTokenSource serverCheckTask = new CancellationTokenSource();
    private static MainWindow? window = null;

    public static void Log(string message)
    {
        sendMSG(message, "LOG");
    }
    public static void Error(string message)
    {
        sendMSG(message, "ERROR");
    }
    public static void Success(string message)
    {
        sendMSG(message, "SUCCESS");
    }

    public static int GetPort() { return 8080; }

    private static void sendMSG(string message, string n)
    {
        if (window != null)
        {
            window.AddLog(message, n);
        }
    }

    public static void StartupBackend(MainWindow window)
    {
        App.window = window;
        _ = MonitorAsync(serverCheckTask.Token);
        _ = StartComponentsAsync();
    }

    private static async Task StartComponentsAsync()
    {
        try
        {
            Log("Loading commands...");
            LoadCommands();

            Log("Start component init:");
            await bot.Init();
            SkinsGrabber.Init();
            server.Init();
        }
        catch (Exception ex) { Error($"Startup failed: {ex}"); }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        TaskScheduler.UnobservedTaskException += (s, e) => {
            MessageBox.Show($"Произошла непредвиденная ошибка: {e.Exception.Message}\n{e.Exception.StackTrace}", "Ошибка",
                                                                MessageBoxButton.OK, MessageBoxImage.Error);
        };
        DispatcherUnhandledException += (s, e) => {
            MessageBox.Show($"Произошла непредвиденная ошибка: {e.Exception.Message}\n{e.Exception.StackTrace}", "Ошибка",
                                                                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        serverCheckTask.Cancel();
        serverCheckTask.Dispose();
        bot.Stop();
        server.Stop();

        base.OnExit(e);
    }


    private static CommandHandler GetCommandHandler(string value)
    {
        if (value.Length > 0 && value[0] == ':' && COMMANDS_TYPS.ContainsKey(value)) return COMMANDS_TYPS[value];
        return async (user, args, reply) => reply.Invoke(value);
    }

    public static void SaveCommands(ObservableCollection<CommandEntry> arr)
    {
        CommandEntryController.Save(arr);
        var d = BuildHandlers(arr);
        bot.SetCommands(d);
    }

    public static void LoadCommands()
    {
        var arr = CommandEntryController.Load();
        var d = BuildHandlers(arr);
        bot.SetCommands(d);
    }

    private static Dictionary<string, CommandHandler> BuildHandlers(IEnumerable<CommandEntry> entries)
    {
        var d = new Dictionary<string, CommandHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var handler = GetCommandHandler(entry.Action);
            foreach (var alias in entry.Aliases.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!d.TryAdd(alias, handler))
                    Error($"Alias '{alias}' is duplicated, the first definition is used");
                else
                    Log($"\t| {alias} added");
            }
        }
        return d;
    }

    public async static Task<int[]> SendSkin(string user, ReplySender reply)
    {
        return await server.BroadcastSkinAsync(user, reply); 
    }

    public static void ShowSettingsError(string message) { window.ShowSettingsError(message); }

    public static async Task applyNewTwitchToken(string token) {
        try { await bot.Reconnect(token); }
        catch (Exception ex) { ShowSettingsError(ex.Message); }
    }

    private static async Task MonitorAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                bool twitch = bot.isConnected();
                bool web = server.IsRunning();
                if (window!=null)
                    window.UpdateStatuses(twitch, web);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { App.Error($"[Monitor] Monitoring exception: {ex.Message}"); }
    }
}