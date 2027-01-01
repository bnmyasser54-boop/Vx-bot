using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace RSBot
{
    /// <summary>
    /// VxBot automatic update check, executed at startup before the UI loads.
    ///
    /// It asks the GitHub API for the latest release, downloads the small
    /// manifest.json and compares SHA256 hashes of the local files. If files
    /// changed, VxBot.Updater.exe is launched (it downloads only the delta
    /// package with the changed files) and the bot exits so the updater can
    /// replace the files. Any failure is swallowed: the bot always starts.
    /// </summary>
    internal static class UpdateChecker
    {
        private const string DefaultRepo = "bnmyasser54-boop/Vx-bot";
        private const string UpdaterExeName = "VxBot.Updater.exe";
        private const string UpdaterConfigName = "updater.json";
        private const string ManifestAssetName = "manifest.json";
        private const string SelfNewSuffix = ".new";

        /// <summary>
        /// Returns true when an update was started and the caller should exit.
        /// </summary>
        public static bool CheckAndLaunchUpdater(string[] args)
        {
            try
            {
                if (args != null && args.Any(a => string.Equals(a, "--no-update", StringComparison.OrdinalIgnoreCase)))
                    return false;

                string installDir = AppContext.BaseDirectory.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar
                );

                // Apply a pending updater self-update staged by the updater.
                ApplyPendingUpdaterUpdate(installDir);

                var config = LoadConfig(installDir);
                if (!config.Enabled)
                    return false;

                bool updateAvailable = Task
                    .Run(() => CheckForUpdateAsync(installDir, config.Repo))
                    .GetAwaiter()
                    .GetResult();

                if (!updateAvailable)
                    return false;

                string updaterPath = Path.Combine(installDir, UpdaterExeName);
                if (!File.Exists(updaterPath))
                    return false;

                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = updaterPath,
                        WorkingDirectory = installDir,
                        UseShellExecute = true,
                    }
                );

                return true;
            }
            catch
            {
                // Never prevent the bot from starting.
                return false;
            }
        }

        private static async Task<bool> CheckForUpdateAsync(string installDir, string repo)
        {
            using (var http = new HttpClient())
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("VxBot/1.0");
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                http.Timeout = TimeSpan.FromSeconds(5);

                string releaseUrl = $"https://api.github.com/repos/{repo}/releases?per_page=1";
                string releaseJson;
                using (var response = await http.GetAsync(releaseUrl))
                {
                    if (!response.IsSuccessStatusCode)
                        return false;
                    releaseJson = await response.Content.ReadAsStringAsync();
                }

                string manifestUrl = null;
                using (var doc = JsonDocument.Parse(releaseJson))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
                        return false;

                    if (root[0].TryGetProperty("assets", out var assets))
                    {
                        foreach (var asset in assets.EnumerateArray())
                        {
                            if (
                                asset.TryGetProperty("name", out var name)
                                && string.Equals(name.GetString(), ManifestAssetName, StringComparison.OrdinalIgnoreCase)
                                && asset.TryGetProperty("browser_download_url", out var downloadUrl)
                            )
                            {
                                manifestUrl = downloadUrl.GetString();
                                break;
                            }
                        }
                    }
                }

                if (string.IsNullOrEmpty(manifestUrl))
                    return false;

                string manifestJson = await http.GetStringAsync(manifestUrl);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var manifest = JsonSerializer.Deserialize<Manifest>(manifestJson, options);
                if (manifest == null || manifest.Files == null)
                    return false;

                foreach (var file in manifest.Files)
                {
                    string localPath = Path.Combine(installDir, ToLocalPath(file.Path));
                    if (!File.Exists(localPath) || !HashMatches(localPath, file.Sha256))
                        return true;
                }

                return manifest.Deleted != null && manifest.Deleted.Count > 0;
            }
        }

        private static void ApplyPendingUpdaterUpdate(string installDir)
        {
            try
            {
                string updaterPath = Path.Combine(installDir, UpdaterExeName);
                string newUpdaterPath = updaterPath + SelfNewSuffix;
                if (File.Exists(newUpdaterPath))
                {
                    File.Copy(newUpdaterPath, updaterPath, overwrite: true);
                    File.Delete(newUpdaterPath);
                }
            }
            catch
            {
                // Best effort; the updater will simply be replaced next time.
            }
        }

        private static bool HashMatches(string path, string expectedSha256)
        {
            try
            {
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(path))
                {
                    byte[] hash = sha.ComputeHash(stream);
                    string actual = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                    return string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        private static string ToLocalPath(string manifestPath)
        {
            return manifestPath.Replace('/', Path.DirectorySeparatorChar);
        }

        private static UpdaterConfig LoadConfig(string installDir)
        {
            var config = new UpdaterConfig { Repo = DefaultRepo, Enabled = true };
            try
            {
                string configPath = Path.Combine(installDir, UpdaterConfigName);
                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var loaded = JsonSerializer.Deserialize<UpdaterConfig>(json, options);
                    if (loaded != null)
                    {
                        if (!string.IsNullOrWhiteSpace(loaded.Repo))
                            config.Repo = loaded.Repo.Trim();
                        config.Enabled = loaded.Enabled;
                    }
                }
            }
            catch
            {
                // Keep defaults.
            }

            return config;
        }

        private sealed class Manifest
        {
            public string Version { get; set; }
            public List<ManifestFile> Files { get; set; } = new List<ManifestFile>();
            public List<string> Deleted { get; set; } = new List<string>();
        }

        private sealed class ManifestFile
        {
            public string Path { get; set; }
            public string Sha256 { get; set; }
            public long Size { get; set; }
        }

        private sealed class UpdaterConfig
        {
            public string Repo { get; set; }
            public bool Enabled { get; set; } = true;
        }
    }
}
