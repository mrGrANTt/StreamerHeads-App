using StreamerHeads.Overlay;
using StreamerHeads.Skins;
using StreamerHeads.Twitch;
using StreamerHeads.UI;
using System.Collections.ObjectModel;
using System.Data;
using System.Net.Http;
using System.Windows;

namespace StreamerHeads;

public partial class App : Application
{
    private static TwitchBotConteiner bot = new TwitchBotConteiner();
    private static OverlayServer server = new OverlayServer();
    private static readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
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
        new Task(async () => await checkProcessorsStatus(), serverCheckTask.Token).Start();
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

    public static void SaveCommands(ObservableCollection<CommandEntry> a)
    {
        CommandEntry.Save(a);
        bot.ClearCommands();
        foreach (CommandEntry e in a)
            bot.addCommand(GetCommandHendler(e.Action), e.Aliases.Split(" "));
    }

    public static void LoadCommands()
    {
        var a = CommandEntry.Load();
        foreach (CommandEntry e in a) {
            bot.addCommand(GetCommandHendler(e.Action), e.Aliases.Split(" "));
            window.AddNewCommand(e.Aliases, e.Action);
        }
    }

    private static CommandHandler GetCommandHendler(string value)
    {
        switch (value) {
            case ":skin": return SkinsGrabber.SkinCommandHandle;
            default: return (user, args, reply) => reply.Invoke(value);
        };
    }

    public static void SendSkin(string user, ReplaySender reply)
    {
        new Task(async () => await server.BroadcastSkinAsync(user, reply)).Start(); 
    }

    public static void ShowSettingsError(string message) { window.ShowSettingsError(message); }

    public static void applyNewTwitchTocken(string token) { new Task(async () => await bot.Reconnect(token)).Start(); }

    private static async Task checkProcessorsStatus()
    {
        bool b1= bot.isConnected(), b2 = false;

        try
        {
            HttpResponseMessage response = await _client.GetAsync("http://localhost:8080/test");
            if (!response.IsSuccessStatusCode)
                b2=false;
            else
            {
                string content = await response.Content.ReadAsStringAsync();
                b2 = content.Trim() == "online";
            }
        }
        catch (HttpRequestException)
        {
            b2 = false;
        }
        catch (TaskCanceledException)
        {
            b2 = false;
        }
        catch (Exception ex)
        {
            App.Error($"[HealthCheck] Ошибка при проверке сервера: {ex.Message}");

            b2 = false;
        }
        finally
        {
            window.updateTwitchStatus(b1);
            window.updateServerStatus(b2);
            window.updateAllStafStatus(b1&&b2);

            await Task.Delay(1000);
            await checkProcessorsStatus();
        }
    }
}