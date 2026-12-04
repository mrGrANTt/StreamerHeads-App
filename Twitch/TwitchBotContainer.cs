using System.Net.Http;
using TwitchLib.Client;
using TwitchLib.Client.Models;

namespace StreamerHeads.Twitch
{
    public delegate Task CommandHandler(string sender, List<string> args, ReplySender replay);
    public delegate void ReplySender(string msg);

    internal class TwitchBotContainer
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

        public void SetCommands(Dictionary<string, CommandHandler> d)
        {
            handlers = d;
        }


        // === PRIVATE ==============================================================

        private volatile Dictionary<string, CommandHandler> handlers = new(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim _semaphore = new(3, 3);
        private TwitchClient client = new();
        private readonly TwitchOAuth oauth = new();

        private void OnDisconnected(
            object? sender,
            TwitchLib.Communication.Events.OnDisconnectedEventArgs e)
        {
            App.Success("[TwitchBot] Twitch disconnected!");
        }

        private async void OnCommand(
            object? sender,
            TwitchLib.Client.Events.OnChatCommandReceivedArgs e)
        {
            await _semaphore.WaitAsync();
            try
            {
                string command = e.Command.CommandText;
                string username = e.Command.ChatMessage.DisplayName;

                foreach (KeyValuePair<string, CommandHandler> handle in handlers)
                {
                    if (command.Equals(handle.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        App.Log($"[TwitchBot] '!{handle.Key}' was run by '{username}'");
                        await handle.Value.Invoke(
                            username,
                            e.Command.ArgumentsAsList,
                            (m) =>
                            {
                                App.Log($"[TwitchBot] '{handle.Key}' by '{username}' returned: '{m}'");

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
                    }
                }
            }
            catch (Exception ex) 
            {
                App.Error($"[TwtichBot] Unecspected exception: {ex.Message}");
            } finally
            {
                _semaphore.Release();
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