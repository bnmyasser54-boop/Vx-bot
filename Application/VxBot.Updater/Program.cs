using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VxBot.Updater
{
    /// <summary>
    /// VxBot automatic delta updater.
    ///
    /// Flow:
    ///   1. Ask the GitHub API for the latest release of the repo.
    ///   2. Download manifest.json (small) and compare SHA256 hashes of the
    ///      local files against it.
    ///   3. Download ONLY the delta package (VxBot-Delta-{version}.zip),
    ///      which contains just the changed files, and extract it over the
    ///      install folder.
    ///   4. Delete files that were removed in the new version.
    ///   5. Relaunch the bot.
    ///
    /// The updater can also be run standalone (double-click VxBot.Updater.exe)
    /// to update manually.
    /// </summary>
    internal static class Program
    {
        private const string DefaultRepo = "bnmyasser54-boop/Vx-bot";
        private const string ConfigFileName = "updater.json";
        private const string ManifestAssetName = "manifest.json";
        private const string DeltaAssetPrefix = "VxBot-Delta-";
        private const string PortableAssetPrefix = "OasisBot-Portable-";
        private const string MainExeName = "OasisBot.exe";
        private const string SelfExeName = "VxBot.Updater.exe";
        private const string SelfNewSuffix = ".new";

        private static async Task<int> Main(string[] args)
        {
            try
            {
                Console.Title = "VxBot Updater";
            }
            catch
            {
                // No console attached; ignore.
            }

            string installDir = AppContext.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar
            );
            string repo = LoadRepo(installDir);

            try
            {
                Console.WriteLine("========================================");
                Console.WriteLine("           VxBot Updater");
                Console.WriteLine("========================================");
                Console.WriteLine($"Install folder : {installDir}");
                Console.WriteLine($"Update source  : github.com/{repo}");
                Console.WriteLine();

                using (var http = CreateHttpClient())
                {
                    Console.WriteLine("Checking for updates...");
                    var release = await GetLatestReleaseAsync(http, repo);
                    if (release == null)
                    {
                        Console.WriteLine("No releases found. Nothing to do.");
                        PauseAndExit(0);
                        return 0;
                    }

                    string manifestUrl = FindAsset(release, ManifestAssetName);
                    if (manifestUrl == null)
                    {
                        Console.WriteLine("manifest.json not found in the latest release. Nothing to do.");
                        PauseAndExit(0);
                        return 0;
                    }

                    var manifest = await DownloadManifestAsync(http, manifestUrl);
                    Console.WriteLine($"Latest version : {manifest.Version}");

                    var changed = new List<ManifestFile>();
                    foreach (var file in manifest.Files)
                    {
                        string localPath = Path.Combine(installDir, ToLocalPath(file.Path));
                        if (!File.Exists(localPath) || !HashMatches(localPath, file.Sha256))
                            changed.Add(file);
                    }

                    if (changed.Count == 0 && manifest.Deleted.Count == 0)
                    {
                        Console.WriteLine("You are already up to date.");
                        LaunchMainApp(installDir);
                        PauseAndExit(0);
                        return 0;
                    }

                    long downloadBytes = changed.Sum(f => f.Size);
                    Console.WriteLine(
                        $"Update available : {changed.Count} file(s), ~{FormatBytes(downloadBytes)} to download."
                    );

                    string deltaUrl =
                        FindAssetByPrefix(release, DeltaAssetPrefix)
                        ?? FindAssetByPrefix(release, PortableAssetPrefix);
                    if (deltaUrl == null)
                    {
                        Console.WriteLine("No update package found in the release.");
                        PauseAndExit(1);
                        return 1;
                    }

                    // Make sure the bot has fully exited so its files are unlocked.
                    if (!WaitForMainAppExit(installDir, TimeSpan.FromSeconds(30)))
                    {
                        Console.WriteLine("The bot is still running. Close it and run the updater again.");
                        PauseAndExit(1);
                        return 1;
                    }

                    string zipPath = Path.Combine(Path.GetTempPath(), "VxBot-Update.zip");
                    Console.WriteLine("Downloading update package...");
                    await DownloadFileAsync(http, deltaUrl, zipPath);
                    Console.WriteLine($"Downloaded {FormatBytes(new FileInfo(zipPath).Length)}.");

                    Console.WriteLine("Applying update...");
                    ApplyUpdate(zipPath, installDir, manifest, changed);
                    try
                    {
                        File.Delete(zipPath);
                    }
                    catch
                    {
                        // Best effort cleanup.
                    }

                    Console.WriteLine();
                    Console.WriteLine("Update complete. Starting VxBot...");
                    LaunchMainApp(installDir);
                    PauseAndExit(0);
                    return 0;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Update failed: {ex.Message}");
                Console.WriteLine("Starting VxBot anyway...");
                LaunchMainApp(installDir);
                PauseAndExit(1);
                return 1;
            }
        }

        // ------------------------------------------------------------------
        // GitHub API
        // ------------------------------------------------------------------

        private static HttpClient CreateHttpClient()
        {
            var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("VxBot.Updater/1.0");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            http.Timeout = TimeSpan.FromSeconds(60);
            return http;
        }

        private static async Task<ReleaseInfo> GetLatestReleaseAsync(HttpClient http, string repo)
        {
            string url = $"https://api.github.com/repos/{repo}/releases?per_page=1";
            using (var response = await http.GetAsync(url))
            {
                if (!response.IsSuccessStatusCode)
                    return null;

                string json = await response.Content.ReadAsStringAsync();
                using (var doc = JsonDocument.Parse(json))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
                        return null;

                    var first = root[0];
                    var release = new ReleaseInfo
                    {
                        Tag = first.TryGetProperty("tag_name", out var tag) ? tag.GetString() : string.Empty,
                    };

                    if (first.TryGetProperty("assets", out var assets))
                    {
                        foreach (var asset in assets.EnumerateArray())
                        {
                            release.Assets.Add(
                                new AssetInfo
                                {
                                    Name = asset.TryGetProperty("name", out var name) ? name.GetString() : string.Empty,
                                    Url = asset.TryGetProperty("browser_download_url", out var dl)
                                        ? dl.GetString()
                                        : string.Empty,
                                }
                            );
                        }
                    }

                    return release;
                }
            }
        }

        private static string FindAsset(ReleaseInfo release, string name)
        {
            var asset = release.Assets.FirstOrDefault(a =>
                string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)
            );
            return asset?.Url;
        }

        private static string FindAssetByPrefix(ReleaseInfo release, string prefix)
        {
            var asset = release.Assets.FirstOrDefault(a =>
                a.Name != null && a.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            );
            return asset?.Url;
        }

        // ------------------------------------------------------------------
        // Manifest
        // ------------------------------------------------------------------

        private static async Task<Manifest> DownloadManifestAsync(HttpClient http, string url)
        {
            string json = await http.GetStringAsync(url);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            return JsonSerializer.Deserialize<Manifest>(json, options) ?? new Manifest();
        }

        // ------------------------------------------------------------------
        // Update application
        // ------------------------------------------------------------------

        private static void ApplyUpdate(
            string zipPath,
            string installDir,
            Manifest manifest,
            List<ManifestFile> changed
        )
        {
            string selfPath = Path.Combine(installDir, SelfExeName);

            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                        continue; // Directory entry.

                    string targetPath = Path.Combine(installDir, ToLocalPath(entry.FullName));

                    // A running executable cannot be overwritten, so stage the
                    // new updater as ".new". The bot swaps it in on next start.
                    if (string.Equals(targetPath, selfPath, StringComparison.OrdinalIgnoreCase))
                        targetPath = selfPath + SelfNewSuffix;

                    string targetDir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(targetDir))
                        Directory.CreateDirectory(targetDir);

                    ExtractWithRetry(entry, targetPath);
                }
            }

            // Delete files that no longer exist in the new version.
            foreach (var deleted in manifest.Deleted)
            {
                try
                {
                    string path = Path.Combine(installDir, ToLocalPath(deleted));
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch
                {
                    // Best effort.
                }
            }

            // Verify the updated files against the manifest hashes.
            int mismatches = 0;
            foreach (var file in changed)
            {
                string localPath = Path.Combine(installDir, ToLocalPath(file.Path));
                if (string.Equals(localPath, selfPath, StringComparison.OrdinalIgnoreCase))
                    localPath = selfPath + SelfNewSuffix;

                if (!HashMatches(localPath, file.Sha256))
                {
                    Console.WriteLine($"Warning: {file.Path} failed verification.");
                    mismatches++;
                }
            }

            if (mismatches == 0)
                Console.WriteLine("All files verified.");
        }

        private static void ExtractWithRetry(ZipArchiveEntry entry, string targetPath)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    entry.ExtractToFile(targetPath, overwrite: true);
                    return;
                }
                catch (IOException) when (attempt < 9)
                {
                    Thread.Sleep(500);
                }
            }

            // Final attempt (throws if it still fails).
            entry.ExtractToFile(targetPath, overwrite: true);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static bool WaitForMainAppExit(string installDir, TimeSpan timeout)
        {
            string mainExePath = Path.Combine(installDir, MainExeName);
            var deadline = DateTime.UtcNow + timeout;

            while (DateTime.UtcNow < deadline)
            {
                bool running = Process.GetProcessesByName("OasisBot").Any(p =>
                {
                    try
                    {
                        return string.Equals(p.MainModule.FileName, mainExePath, StringComparison.OrdinalIgnoreCase);
                    }
                    catch
                    {
                        return true; // Assume it is ours if we cannot tell.
                    }
                });

                if (!running)
                    return true;

                Thread.Sleep(500);
            }

            return false;
        }

        private static void LaunchMainApp(string installDir)
        {
            string mainExePath = Path.Combine(installDir, MainExeName);
            if (!File.Exists(mainExePath))
                return;

            try
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = mainExePath,
                        WorkingDirectory = installDir,
                        UseShellExecute = true,
                    }
                );
            }
            catch
            {
                // Best effort.
            }
        }

        private static async Task DownloadFileAsync(HttpClient http, string url, string destinationPath)
        {
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                using (var source = await response.Content.ReadAsStreamAsync())
                using (var dest = File.Create(destinationPath))
                {
                    await source.CopyToAsync(dest);
                }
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

        private static string LoadRepo(string installDir)
        {
            try
            {
                string configPath = Path.Combine(installDir, ConfigFileName);
                if (File.Exists(configPath))
                {
                    string json = File.ReadAllText(configPath);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var config = JsonSerializer.Deserialize<UpdaterConfig>(json, options);
                    if (config != null && !string.IsNullOrWhiteSpace(config.Repo))
                        return config.Repo.Trim();
                }
            }
            catch
            {
                // Fall back to the default repo.
            }

            return DefaultRepo;
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
                return $"{bytes} B";
            if (bytes < 1024 * 1024)
                return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024.0):F1} MB";
        }

        private static void PauseAndExit(int exitCode)
        {
            // Keep the window open when run interactively so the user can read
            // the output. When launched by the bot this is harmless (the window
            // closes after a short pause).
            try
            {
                if (Environment.UserInteractive)
                {
                    Console.WriteLine();
                    Console.WriteLine("Press any key to close...");
                    Console.ReadKey(intercept: true);
                }
            }
            catch
            {
                // No console attached; ignore.
            }

            Environment.Exit(exitCode);
        }

        // ------------------------------------------------------------------
        // Models
        // ------------------------------------------------------------------

        private sealed class ReleaseInfo
        {
            public string Tag { get; set; }
            public List<AssetInfo> Assets { get; set; } = new List<AssetInfo>();
        }

        private sealed class AssetInfo
        {
            public string Name { get; set; }
            public string Url { get; set; }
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
