using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace RelicRumble.Net
{
    /// <summary>
    /// Where new versions of the game come from. GitHub is the first. On Steam, where Steam replaces the files itself,
    /// Prepare has nothing to do and Restart hands over to Steam. The rule about online games stays the same.
    /// </summary>
    public interface IUpdates
    {
        /// <summary>The version everyone should have. Throws when it can't find out.</summary>
        Task<string> Newest();
        /// <summary>Gets the newest version ready without touching the game. Throws when that fails or is stopped.</summary>
        Task Prepare(Action<float> progress, CancellationToken stop);
        /// <summary>Called once everything is ready, just before the game closes.</summary>
        void Restart();
        /// <summary>Where players can get it themselves.</summary>
        string Page { get; }
    }

    /// <summary>What latest.json says about the newest release. GitHub writes it after each release.</summary>
    [Serializable]
    public class GameRelease
    {
        public string version, tag, file, sha256;
        public long bytes;

        /// <summary>Null when anything in it is missing or looks wrong. It can't name another website or folder.</summary>
        public static GameRelease Parse(string json)
        {
            GameRelease release;
            try { release = JsonUtility.FromJson<GameRelease>(json); }
            catch (ArgumentException) { return null; }
            return release != null && IsName(release.version) && IsName(release.tag) && IsName(release.file) && release.bytes > 0 &&
                Regex.IsMatch(release.sha256 ?? "", @"\A[0-9a-f]{64}\z") ? release : null;
        }

        private static bool IsName(string text) => text != null && text.Length <= 100 && Regex.IsMatch(text, @"\A[A-Za-z0-9][A-Za-z0-9._-]*\z");
    }

    /// <summary>Releases on GitHub. Staging and prod builds each follow their own.</summary>
    public sealed class GitHubUpdates : IUpdates
    {
        private const string Releases = "https://github.com/vespoli95/relic-rumble/releases/";
        private const int CheckSeconds = 6;
        private const float StuckSeconds = 30;

        /// <summary>For tests: hears what would be started instead of starting it.</summary>
        internal static Action<string, string> Launch;

        private readonly string _channel, _root, _from;
        private GameRelease _release;

        /// <param name="root">The folder with the game's .exe.</param>
        /// <param name="from">For tests: a folder on this PC that is laid out like the releases on GitHub.</param>
        public GitHubUpdates(string channel, string root, string from = null)
        {
            _channel = channel;
            _root = root;
            _from = from == null ? Releases : new Uri(Path.GetFullPath(from) + "/").AbsoluteUri;
        }

        public string Page => Releases;

        // GitHub's "latest" skips pre-releases, which is what staging makes. Staging keeps its file on a release of its own.
        internal string LatestUrl => _from + (_channel == "prod" ? "latest/download/latest.json" : $"download/{_channel}/latest.json");

        public async Task<string> Newest()
        {
            using var request = UnityWebRequest.Get(LatestUrl);
            request.timeout = CheckSeconds;
            request.SetRequestHeader("Cache-Control", "no-cache");
            var going = request.SendWebRequest();
            while (!going.isDone) await Task.Yield();
            if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
            _release = GameRelease.Parse(request.downloadHandler.text) ?? throw new InvalidDataException("latest.json is damaged.");
            return _release.version;
        }

        public async Task Prepare(Action<float> progress, CancellationToken stop)
        {
            var release = _release ?? throw new InvalidOperationException("There is nothing to update to.");
            // Another copy of the game may be at it already.
            using var claim = UpdateFiles.Claim(_root);
            string zip = UpdateFiles.In(_root, "download.zip"), fresh = UpdateFiles.In(_root, UpdateFiles.New);
            await Task.Run(() => UpdateFiles.Empty(_root), stop);
            await Download(release, zip, share => progress(share * .9f), stop);
            float unpacked = 0;
            var work = Task.Run(() =>
            {
                Verify(zip, release);
                UpdateFiles.Unpack(zip, fresh, share => unpacked = share, stop);
                File.Delete(zip);
                UpdateFiles.KeepArguments(_root, Environment.GetCommandLineArgs());
            }, stop);
            while (!work.IsCompleted)
            {
                progress(.9f + unpacked * .1f);
                await Task.Yield();
            }
            await work;
            progress(1);
        }

        private async Task Download(GameRelease release, string to, Action<float> progress, CancellationToken stop)
        {
            using var request = new UnityWebRequest($"{_from}download/{release.tag}/{release.file}", UnityWebRequest.kHttpVerbGET,
                new DownloadHandlerFile(to) { removeFileOnAbort = true }, null);
            var going = request.SendWebRequest();
            ulong seen = 0;
            float since = Time.realtimeSinceStartup;
            while (!going.isDone)
            {
                ulong got = request.downloadedBytes;
                if (got != seen) (seen, since) = (got, Time.realtimeSinceStartup);
                bool stuck = Time.realtimeSinceStartup - since > StuckSeconds, tooMuch = got > (ulong)release.bytes;
                if (stop.IsCancellationRequested || stuck || tooMuch)
                {
                    request.Abort();
                    stop.ThrowIfCancellationRequested();
                    throw new IOException(stuck ? "The download stopped." : "The download is larger than it should be.");
                }
                progress(Mathf.Clamp01(got / (float)release.bytes));
                await Task.Yield();
            }
            stop.ThrowIfCancellationRequested();
            if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
        }

        private static void Verify(string zip, GameRelease release)
        {
            using var file = File.OpenRead(zip);
            if (file.Length != release.bytes) throw new InvalidDataException($"The download has {file.Length} bytes, not {release.bytes}.");
            using var sha = SHA256.Create();
            string got = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (got != release.sha256) throw new InvalidDataException("The download is damaged.");
        }

        /// <summary>Windows can't replace a game that is running, so the new version does it once this one has closed.</summary>
        public void Restart()
        {
            string fresh = UpdateFiles.In(_root, UpdateFiles.New);
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            string arguments = UpdateFiles.Line("-batchmode", "-nographics", "-logFile", UpdateFiles.In(_root, "install.log"), UpdateFiles.FinishFlag, self.Id.ToString());
            (Launch ?? UpdateFiles.Start)(Path.Combine(fresh, UpdateFiles.Exe), arguments);
        }
    }
}
