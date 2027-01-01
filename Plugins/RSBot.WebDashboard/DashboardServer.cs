using System;
using System.Linq;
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
    /// and JSON APIs. Binds to localhost only.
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

                switch (path)
                {
                    case "/api/status":
                        await WriteResponse(context, "application/json", BuildStatusJson());
                        break;
                    case "/api/character":
                        await WriteResponse(context, "application/json", BuildCharacterJson());
                        break;
                    case "/api/inventory":
                        await WriteResponse(context, "application/json", BuildInventoryJson());
                        break;
                    case "/api/skills":
                        await WriteResponse(context, "application/json", BuildSkillsJson());
                        break;
                    case "/api/party":
                        await WriteResponse(context, "application/json", BuildPartyJson());
                        break;
                    default:
                        await WriteResponse(context, "text/html; charset=utf-8", DashboardPage.Html);
                        break;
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

        // ------------------------------------------------------------------
        // API: status
        // ------------------------------------------------------------------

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

        // ------------------------------------------------------------------
        // API: character (full details)
        // ------------------------------------------------------------------

        private static string BuildCharacterJson()
        {
            var player = Game.Player;
            if (player == null)
                return JsonSerializer.Serialize(new { inGame = false });

            var character = new
            {
                inGame = true,
                name = player.Name ?? "-",
                level = (int)player.Level,
                maxLevel = (int)player.MaxLevel,
                hp = player.Health,
                maxHp = player.MaximumHealth,
                mp = player.Mana,
                maxMp = player.MaximumMana,
                gold = player.Gold,
                experience = player.Experience,
                skillPoints = player.SkillPoints,
                skillExperience = player.SkillExperience,
                statPoints = (int)player.StatPoints,
                strength = (int)player.Strength,
                berzerkLevel = (int)player.BerzerkLevel,
                regionX = (int)player.Position.Region.X,
                regionY = (int)player.Position.Region.Y,
                worldId = (int)player.Position.WorldId,
                posX = Math.Round(player.Position.X, 1),
                posY = Math.Round(player.Position.Y, 1),
            };

            return JsonSerializer.Serialize(character);
        }

        // ------------------------------------------------------------------
        // API: inventory
        // ------------------------------------------------------------------

        private static string BuildInventoryJson()
        {
            var player = Game.Player;
            if (player == null || player.Inventory == null)
                return JsonSerializer.Serialize(new { inGame = false, items = new object[0] });

            var items = player.Inventory
                .GetNormalPartItems()
                .Select(i => new
                {
                    slot = (int)i.Slot,
                    name = SafeName(() => i.Record.GetRealName()),
                    amount = (int)i.Amount,
                    optLevel = (int)i.OptLevel,
                    durability = i.Durability,
                })
                .ToArray();

            var equipped = player.Inventory
                .GetEquippedPartItems()
                .Select(i => new
                {
                    slot = (int)i.Slot,
                    name = SafeName(() => i.Record.GetRealName()),
                    optLevel = (int)i.OptLevel,
                    durability = i.Durability,
                })
                .ToArray();

            var result = new
            {
                inGame = true,
                freeSlots = (int)player.Inventory.FreeSlots,
                items,
                equipped,
            };

            return JsonSerializer.Serialize(result);
        }

        // ------------------------------------------------------------------
        // API: skills
        // ------------------------------------------------------------------

        private static string BuildSkillsJson()
        {
            var player = Game.Player;
            if (player == null || player.Skills == null)
                return JsonSerializer.Serialize(new { inGame = false });

            var masteries = player.Skills.Masteries
                .Select(m => new
                {
                    name = SafeName(() => m.Record.Name),
                    level = (int)m.Level,
                })
                .ToArray();

            var skills = player.Skills.KnownSkills
                .Select(s => new
                {
                    name = SafeName(() => s.Record.GetRealName()),
                    enabled = s.Enabled,
                })
                .ToArray();

            var result = new
            {
                inGame = true,
                skillPoints = player.SkillPoints,
                masteries,
                skills,
            };

            return JsonSerializer.Serialize(result);
        }

        // ------------------------------------------------------------------
        // API: party
        // ------------------------------------------------------------------

        private static string BuildPartyJson()
        {
            var party = Game.Party;
            bool inParty = party != null && party.IsInParty;

            var members = inParty
                ? party.Members
                    .Select(m => new
                    {
                        name = m.Name ?? "-",
                        level = (int)m.Level,
                        guild = m.Guild ?? "-",
                        healthMana = (int)m.HealthMana,
                        isLeader = party.IsLeader && m.Name == party.Leader?.Name,
                    })
                    .ToArray()
                : new object[0];

            var result = new
            {
                inParty,
                count = members.Length,
                members,
            };

            return JsonSerializer.Serialize(result);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static string SafeName(Func<string> getter)
        {
            try
            {
                return getter() ?? "-";
            }
            catch
            {
                return "-";
            }
        }
    }
}
