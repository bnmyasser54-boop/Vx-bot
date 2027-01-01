using System;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RSBot.Core;

namespace RSBot.WebDashboard
{
    /// <summary>
    /// Minimal local HTTP server that serves the live HTML dashboard
    /// and a JSON status API. Binds to localhost only.
    /// </summary>
    public static class DashboardServer
    {
        public const int DefaultPort = 8080;

        private static HttpListener _listener;
        private static CancellationTokenSource _cts;
        private static Task _loopTask;
        private static readonly object _lock = new object();

        public static bool IsRunning => _listener != null && _listener.IsListening;

        public static int Port { get; private set; } = DefaultPort;

        public static string Url => $"http://localhost:{Port}/";

        public static void Start(int port = DefaultPort)
        {
            lock (_lock)
            {
                if (IsRunning)
                    return;

                Port = port;
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://localhost:{Port}/");
                _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
                _listener.Start();

                _cts = new CancellationTokenSource();
                _loopTask = Task.Run(() => ListenLoop(_cts.Token));
            }
        }

        public static void Stop()
        {
            lock (_lock)
            {
                if (!IsRunning)
                    return;

                try
                {
                    _cts?.Cancel();
                    _listener?.Stop();
                    _listener?.Close();
                }
                catch
                {
                    // Best effort shutdown.
                }

                _listener = null;
                _cts = null;
                _loopTask = null;
            }
        }

        private static async Task ListenLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch
                {
                    break; // Listener stopped.
                }

                // Fire and forget per-request handling.
                _ = Task.Run(() => HandleRequest(context), token);
            }
        }

        private static async Task HandleRequest(HttpListenerContext context)
        {
            try
            {
                string path = context.Request.Url?.AbsolutePath ?? "/";

                if (path == "/api/status")
                {
                    await WriteResponse(context, "application/json", BuildStatusJson());
                }
                else
                {
                    await WriteResponse(context, "text/html; charset=utf-8", DashboardPage.Html);
                }
            }
            catch
            {
                // Client disconnected etc. Ignore.
            }
            finally
            {
                try
                {
                    context.Response.Close();
                }
                catch
                {
                    // Ignore.
                }
            }
        }

        private static async Task WriteResponse(HttpListenerContext context, string contentType, string body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            context.Response.ContentType = contentType;
            context.Response.ContentLength64 = bytes.Length;
            context.Response.StatusCode = 200;
            await context.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
        }

        private static string BuildStatusJson()
        {
            var player = Game.Player;
            bool inGame = player != null;

            var status = new
            {
                botRunning = Kernel.Bot != null && Kernel.Bot.Running,
                inGame,
                name = inGame ? player.Name ?? "-" : "-",
                level = inGame ? (int)player.Level : 0,
                hp = inGame ? player.Health : 0,
                maxHp = inGame ? player.MaximumHealth : 1,
                mp = inGame ? player.Mana : 0,
                maxMp = inGame ? player.MaximumMana : 1,
                gold = inGame ? player.Gold : 0UL,
                experience = inGame ? player.Experience : 0L,
                regionX = inGame ? (int)player.Position.Region.X : 0,
                regionY = inGame ? (int)player.Position.Region.Y : 0,
                worldId = inGame ? (int)player.Position.WorldId : 0,
                posX = inGame ? Math.Round(player.Position.X, 1) : 0.0,
                posY = inGame ? Math.Round(player.Position.Y, 1) : 0.0,
                timestamp = DateTime.Now.ToString("HH:mm:ss"),
            };

            return JsonSerializer.Serialize(status);
        }
    }
}
