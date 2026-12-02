
using System.Net.Http;
using TwitchLib.Client;
using TwitchLib.Client.Models;

namespace StreamerHeads.Twitch
{
    public delegate void CommandHandler(string sender, List<string> args, ReplaySender replay);
    public delegate void ReplaySender(string msg);

    internal class TwitchBotConteiner
    {
        // === PUBLIC ===============================================================


        public async Task Init()
        {
            try
            {
                App.Log("[TwitchBot] Starting authorization...");

                TwitchOAuth.TwitchTokens tokens = await oauth.GetTokensAsync();
                string username = await oauth.GetUsernameAsync();

                ConnectionCredentials connections = new ConnectionCredentials(
                    username,
                    $"oauth:{tokens.AccessToken}"
                );

                client = new TwitchClient();

                client.OnConnected += OnConnected;
                client.OnChatCommandReceived += OnCommand;
                client.OnDisconnected += OnDisconnected;

                client.Initialize(connections, username);

                client.Connect();

                App.Log($"[TwitchBot] Connecting as {username}...");
            }
            catch (Exception ex)
            {
                App.Error($"[TwitchBot] Connection failed: {ex.Message}");
            }
        }

        public void Stop()
        {
            if (!client.IsInitialized) return;
            client.Disconnect();

            client.OnConnected -= OnConnected;
            client.OnChatCommandReceived -= OnCommand;
            client.OnDisconnected -= OnDisconnected;
        }

        public bool isConnected() => client.IsConnected;

        public async Task Reconnect(string token)
        {
            try
            {
                await oauth.SetAccessToken(token);
                Stop();
                await Init();

                App.ShowSettingsError("");
            }
            catch (ArgumentException ex)
            {
                App.ShowSettingsError($"Invalid token: {ex.Message}");
            }
            catch (HttpRequestException ex)
            {
                App.ShowSettingsError($"Twitch connection error: {ex.Message}");
            }
            catch (Exception ex)
            {
                App.ShowSettingsError(ex.Message);
            }
        }

        public void addCommand(CommandHandler command, params string[] alias)
        {
            handlers.Add(alias.ToList(), command);
            App.Log($"\t| {alias[0]} added");
        }
        public void ClearCommands()
        {
            handlers.Clear();
        }
        

        // === PRIVATE ==============================================================

        private Dictionary<List<string>, CommandHandler> handlers = new();

        private TwitchClient client = new();
        private readonly TwitchOAuth oauth = new();

        private void OnDisconnected(
            object? sender,
            TwitchLib.Communication.Events.OnDisconnectedEventArgs e)
        {
            App.Success("[TwitchBot] Twitch disconnected!");
        }

        private void OnCommand(
            object? sender,
            TwitchLib.Client.Events.OnChatCommandReceivedArgs e)
        {
            string command = e.Command.CommandText;
            string username = e.Command.ChatMessage.DisplayName;

            foreach (KeyValuePair<List<string>, CommandHandler> handle in handlers)
            {
                foreach (string alias in handle.Key)
                {
                    if (command.Equals(alias, StringComparison.OrdinalIgnoreCase))
                    {
                        App.Log($"[TwitchBot] '!{alias}' was run by '{username}'");

                        handle.Value.Invoke(
                            username,
                            e.Command.ArgumentsAsList,
                            (m) =>
                            {
                                App.Log($"[TwitchBot] '{alias}' by '{username}' returned: '{m}'");

                                if (client.JoinedChannels.Count > 0)
                                {
                                    client.SendReply(
                                        client.JoinedChannels[0],
                                        e.Command.ChatMessage.Id,
                                        m
                                    );
                                }
                            }
                        );

                        return;
                    }
                }
            }
        }

        private void OnConnected(
            object? sender,
            TwitchLib.Client.Events.OnConnectedArgs e)
        {
            string username = e.BotUsername;

            client.JoinChannel(username);

            App.Success($"[TwitchBot] Connected as {username}");
        }
    }
}