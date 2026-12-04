using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace StreamerHeads.Overlay
{
    public class OverlayServer
    {
        private WebApplication? _app;

        private readonly string WEB_SERVER_PATH =
            Path.Combine(AppContext.BaseDirectory, "wwwroot");

        private readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> _clients = new();

        public void Init()
        {
            StartAsync().Wait(TimeSpan.FromSeconds(3));
        }

        public void Stop()
        {
            StopAsync().Wait(TimeSpan.FromSeconds(3));
        }
        public bool IsRunning()
        {
            return _clients.Count > 0;
        }

        private async Task StartAsync()
        {
            try
            {
                App.Log("\t| Starting HTTP server...");

                App.Log($"\t| Web root: {WEB_SERVER_PATH}");

                if (!Directory.Exists(WEB_SERVER_PATH))
                {
                    App.Error("\t| ERROR: wwwroot directory not found!");
                    return;
                }

                WebApplicationBuilder builder = WebApplication.CreateBuilder();

                builder.Logging.SetMinimumLevel(LogLevel.Warning);

                builder.WebHost.UseUrls($"http://localhost:{App.GetPort()}");

                _app = builder.Build();

                App.Log("\t| Configuring WebSocket...");
                ConfigureWebSocket();

                App.Log("\t| Configuring static files...");

                PhysicalFileProvider fileProvider =
                    new PhysicalFileProvider(WEB_SERVER_PATH);

                _app.UseDefaultFiles(new DefaultFilesOptions
                {
                    FileProvider = fileProvider
                });

                _app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = fileProvider
                });

                _app.MapGet("/test", () => "online");

                await _app.StartAsync();

                App.Success("\t| HTTP server started!");
                App.Log($"\t| Address: http://localhost:{App.GetPort()}");
                App.Log($"\t| WebSocket: ws://localhost:{App.GetPort()}/ws");
            }
            catch (Exception ex)
            {
                App.Error($"\t| ERROR while starting server: {ex}");
            }
        }

        private async Task StopAsync()
        {
            if (_app == null)
            {
                App.Log("[Overlay] Server is not running.");
                return;
            }

            try
            {
                App.Log("[Overlay] Stopping server...");

                await _app.StopAsync();
                await _app.DisposeAsync();

                _app = null;

                App.Success("[Overlay] Server stopped!");
            }
            catch (Exception ex)
            {
                App.Error($"[Overlay] ERROR while stopping server: {ex}");
            }
        }

        private void ConfigureWebSocket()
        {
            _app!.UseWebSockets();

            _app.Map("/ws", async context =>
            {
                App.Log("[Overlay:WS] Incoming connection...");

                if (!context.WebSockets.IsWebSocketRequest)
                {
                    App.Log("[Overlay:WS] Rejected: request is not WebSocket.");

                    context.Response.StatusCode = 400;
                    return;
                }

                using WebSocket socket =
                    await context.WebSockets.AcceptWebSocketAsync();

                SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);

                _clients.TryAdd(socket, sendLock);

                App.Success($"[Overlay:WS] Client connected. Total clients: {_clients.Count}");

                try
                {
                    byte[] buffer = new byte[1024];

                    while (socket.State == WebSocketState.Open)
                    {
                        WebSocketReceiveResult result = await socket.ReceiveAsync(
                            new ArraySegment<byte>(buffer),
                            context.RequestAborted
                        );

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            App.Log("[Overlay:WS] Client requested disconnection.");
                            await socket.CloseAsync( WebSocketCloseStatus.NormalClosure, "Client closed", CancellationToken.None);
                            break;
                        }

                        App.Log($"[Overlay:WS] Received message: {result.MessageType}, {result.Count} bytes.");
                    }
                }
                catch (OperationCanceledException)
                {
                    App.Error("[Overlay:WS] Connection cancelled.");
                }
                catch (WebSocketException ex)
                {
                    App.Error($"[Overlay:WS] Connection error: {ex.Message}");
                }
                catch (Exception ex)
                {
                    App.Error($"[Overlay:WS] Unexpected error: {ex}");
                }
                finally
                {
                    _clients.TryRemove(socket, out _);

                    App.Success($"[Overlay:WS] Client disconnected. Total clients: {_clients.Count}");
                }
            });
        }

        public async Task<int[]> BroadcastSkinAsync(string user, Twitch.ReplySender reply)
        {
            string message = JsonSerializer.Serialize(new
            {
                type = "skin",
                user = user
            });

            byte[] bytes = Encoding.UTF8.GetBytes(message);

            App.Log($"[Overlay:WS] Broadcasting skin: {user}");
            App.Log($"[Overlay:WS] Message: {message}");

            if (_clients.IsEmpty)
            {
                App.Log("[Overlay:WS] No connected clients. Message not sent.");
                return [0, 0];
            }

            var clients = _clients.ToArray();

            var tasks = clients.Select(client =>
                SendToClientAsync(client.Key, client.Value, bytes, user)
            );

            int[] results = await Task.WhenAll(tasks);

            int sentCount = results.Count(x => x == 1);
            int failedCount = results.Count(x => x == -1);

            App.Success(
                $"[Overlay:WS] Broadcast finished. " +
                $"Sent: {sentCount}, Failed: {failedCount}"
            );

            return [sentCount, failedCount];
        }
        private async Task<int> SendToClientAsync(WebSocket socket, SemaphoreSlim sendLock, byte[] bytes, string user)
        {
            if (socket.State != WebSocketState.Open)
            {
                App.Log("[Overlay:WS] Skipping inactive client.");
                return 0;
            }

            await sendLock.WaitAsync();

            try
            {
                if (socket.State != WebSocketState.Open)
                {
                    App.Log("[Overlay:WS] Client disconnected before sending.");
                    return 0;
                }

                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
                App.Log($"[Overlay:WS] Message sent to client. User: {user}");
                return 1;
            }
            catch (WebSocketException ex)
            {
                App.Error($"[Overlay:WS] Failed to send message: {ex.Message}");
                return -1;
            }
            catch (Exception ex)
            {
                App.Error($"[Overlay:WS] Unexpected sending error: {ex}");
                return -1;
            }
            finally
            {
                sendLock.Release();
            }
        }
    }
}