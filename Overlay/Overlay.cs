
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
            _ = StartAsync();
        }

        public void Stop()
        {
            _ = StopAsync();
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

                builder.Logging.ClearProviders();
                builder.Logging.AddConsole();

                builder.Logging.SetMinimumLevel(LogLevel.Warning);

                builder.WebHost.UseUrls("http://localhost:8080");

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
                App.Log("\t| Address: http://localhost:8080");
                App.Log("\t| WebSocket: ws://localhost:8080/ws");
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
                            break;
                        }

                        App.Log(
                            $"[Overlay:WS] Received message: {result.MessageType}, " +
                            $"{result.Count} bytes."
                        );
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

        public async Task BroadcastSkinAsync(string user, Twitch.ReplaySender reply)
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
                return;
            }

            int sentCount = 0;
            int failedCount = 0;

            foreach (var client in _clients)
            {
                WebSocket socket = client.Key;
                SemaphoreSlim sendLock = client.Value;

                if (socket.State != WebSocketState.Open)
                {
                    App.Log("[Overlay:WS] Skipping inactive client.");
                    continue;
                }

                await sendLock.WaitAsync();

                try
                {
                    if (socket.State == WebSocketState.Open)
                    {
                        await socket.SendAsync(
                            new ArraySegment<byte>(bytes),
                            WebSocketMessageType.Text,
                            true,
                            CancellationToken.None
                        );

                        sentCount++;

                        App.Log($"[Overlay:WS] Message sent to client. User: {user}");
                    }
                }
                catch (WebSocketException ex)
                {
                    failedCount++;

                    App.Error($"[Overlay:WS] Failed to send message: {ex.Message}");
                }
                catch (Exception ex)
                {
                    failedCount++;

                    App.Error($"[Overlay:WS] Unexpected sending error: {ex}");
                }
                finally
                {
                    sendLock.Release();
                }
            }

            App.Success(
                $"[Overlay:WS] Broadcast finished. " +
                $"Sent: {sentCount}, Failed: {failedCount}"
            );

            if (sentCount > 0)
            {
                reply.Invoke("✅ Голова успешно добавлена!");
            }
            else
            {
                reply.Invoke("💢 Не удалось добавить голову на экран. Попробуйте ещё раз!");
            }
        }
    }
}