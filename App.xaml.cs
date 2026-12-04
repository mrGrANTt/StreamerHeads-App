using StreamerHeads.Overlay;
using StreamerHeads.Skins;
using StreamerHeads.Twitch;
using StreamerHeads.UI;
using System.Collections.ObjectModel;
using System.Windows;

namespace StreamerHeads;

public partial class App : Application
{
    private static Dictionary<string, CommandHandler> COMMANDS_TYPS = new Dictionary<string, CommandHandler>()
    {
        {":skin", SkinsGrabber.SkinCommandHandle},
    };

    private static TwitchBotContainer bot = new TwitchBotContainer();
    private static OverlayServer server = new OverlayServer();
    private static CancellationTokenSource serverCheckTask = new CancellationTokenSource();
    private static MainWindow window = null;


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
        new Task(async () =>
        {
            App.Log("Loading commands...");
            LoadCommands();


            App.Log("Start component init:");
            await bot.Init();
            SkinsGrabber.Init();
            server.Init();
        }).Start();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        bot.Stop();
        server.Stop();
        serverCheckTask.Cancel();

        base.OnExit(e);
    }

    private static CommandHandler GetCommandHandler(string value)
    {
        if (value.Length > 0 && value[0] == ':' && COMMANDS_TYPS.ContainsKey(value)) return COMMANDS_TYPS[value];
        return async (user, args, reply) => reply.Invoke(value);
    }

    public static void SaveCommands(ObservableCollection<CommandEntry> arr)
    {
        CommandEntryControler.Save(arr);

        var d = new Dictionary<string, CommandHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (CommandEntry entry in arr) {
            CommandHandler h = GetCommandHandler(entry.Action);
            foreach (var a in entry.Aliases.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                d[a] = h;
                App.Log($"\t| {a} added");
            }
        }
        bot.SetCommands(d);
    }

    public static void LoadCommands()
    {
        var arr = CommandEntryControler.Load();
        var d = new Dictionary<string, CommandHandler>(StringComparer.OrdinalIgnoreCase);

        foreach (CommandEntry entry in arr)
        {
            CommandHandler h = GetCommandHandler(entry.Action);
            window.AddNewCommand(entry.Aliases, entry.Action);
            foreach (var a in entry.Aliases.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                d[a] = h;
                App.Log($"\t| {a} added");
            }
        }
        bot.SetCommands(d);
    }

    public async static Task<int[]> SendSkin(string user, ReplySender reply)
    {
        return await server.BroadcastSkinAsync(user, reply); 
    }

    public static void ShowSettingsError(string message) { window.ShowSettingsError(message); }

    public static void applyNewTwitchToken(string token) { new Task(async () => await bot.Reconnect(token)).Start(); }

    private static async Task MonitorAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                bool twitch = bot.isConnected();
                bool web = server.IsRunning();
                window.UpdateStatuses(twitch, web);
            }
        }
        catch (OperationCanceledException) { }
    }
}