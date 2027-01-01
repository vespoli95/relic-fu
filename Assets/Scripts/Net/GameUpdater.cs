using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RelicRumble.Net
{
    public enum UpdateStage { None, Found, Downloading, Restarting, Failed }

    /// <summary>
    /// Looks for a newer version when the game starts and before every online game. PartyHudUI shows it, and only in
    /// places where nobody is playing. Builds that don't come from a release never look.
    /// </summary>
    public sealed class GameUpdater : MonoBehaviour
    {
        public static GameUpdater Instance { get; private set; }
        /// <summary>True in the copy of the game that only installs an update. Nothing else may start in it.</summary>
        public static bool IsInstalling { get; private set; }

        /// <summary>For tests: a stand-in for GitHub, and for closing the game.</summary>
        internal static IUpdates Source;
        internal static Action Quit = () => Application.Quit();

        public UpdateStage Stage { get; private set; }
        public string Newest { get; private set; }
        /// <summary>From 0 to 1.</summary>
        public float Progress { get; private set; }
        /// <summary>Any other version counts as old, so that a bad release can be taken back.</summary>
        public bool IsOutdated => Newest != null && Newest != Application.version;
        public string Page => Source?.Page;

        private CancellationTokenSource _stop;
        private Task _work = Task.CompletedTask, _check;
        // Set when the game comes back from an update. Trying again by itself could go on forever.
        private bool _askFirst;

        // ---- Which updates this build gets ----

        private static string Root => Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));

        /// <summary>GitHub writes the channel next to the game's other files. Without one, the build never updates.</summary>
        internal static IUpdates Choose(string channel, string root, bool isBatch, string from)
        {
            // GitHub's own tests play this build with no screen, and must not trade it for another one.
            if (isBatch && from == null) return null;
            return channel?.Trim() is "staging" or "prod" ? new GitHubUpdates(channel.Trim(), root, from) : null;
        }

        private static IUpdates FromBuild()
        {
            string file = Path.Combine(Application.streamingAssetsPath, "channel.txt");
            if (Application.isEditor || !File.Exists(file)) return null;
            return Choose(File.ReadAllText(file), Root, Application.isBatchMode, Argument("-updateFrom"));
        }

        internal static string Argument(string name)
        {
            string[] all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        private static bool HasArgument(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        // ---- Installing, in a copy of the new version ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (Application.isEditor || !int.TryParse(Argument(UpdateFiles.FinishFlag), out int game)) return;
            IsInstalling = true;
            // This copy is in <game>/.update/new.
            string root = Path.GetDirectoryName(Path.GetDirectoryName(Root));
            if (UpdateFiles.In(root, UpdateFiles.New) == Root) UpdateFiles.Finish(root, () => HasClosed(game), UpdateFiles.Start);
            Application.Quit();
        }

        internal static bool HasClosed(int id, int milliseconds = 60000)
        {
            try
            {
                using var game = Process.GetProcessById(id);
                return game.WaitForExit(milliseconds);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { return true; } // Already gone
        }

        // ---- In the game ----

        private void Awake()
        {
            Instance = this;
            Source ??= FromBuild();
        }

        private void OnDestroy()
        {
            _stop?.Cancel();
            Instance = null;
        }

        private async void Start()
        {
            if (Source == null) return;
            if (!Application.isEditor) _work = Task.Run(() => UpdateFiles.Clean(Root));
            bool updated = HasArgument(UpdateFiles.UpdatedFlag), failed = HasArgument(UpdateFiles.FailedFlag);
            _askFirst = updated || failed;
            await Check();
            Debug.Log($"[RelicRumble] Version {Application.version}{(updated ? ", just updated" : failed ? ", the update failed" : "")}. Newest: {Newest ?? "unknown"}.");
            if (Application.isBatchMode && !Application.isEditor && (updated || failed)) Quit(); // The update test is over.
        }

        /// <summary>Asks for the newest version. If nobody answers, what is already known still counts.</summary>
        public Task Check() => _check == null || _check.IsCompleted ? _check = Ask() : _check;

        private async Task Ask()
        {
            if (Source == null) return;
            try { Newest = await Source.Newest(); }
            catch (Exception e) { Debug.LogWarning($"[RelicRumble] Could not look for a new version: {e.Message}"); }
            if (IsOutdated && Stage == UpdateStage.None) Stage = _askFirst ? UpdateStage.Failed : UpdateStage.Found;
            if (!IsOutdated && Stage is UpdateStage.Found or UpdateStage.Failed) Stage = UpdateStage.None;
        }

        /// <summary>False when there is a newer version. When nobody knows, the host still refuses anyone with another build.</summary>
        public async Task<bool> MayPlayOnline()
        {
            await Check();
            return !IsOutdated;
        }

        public async void Begin()
        {
            if (Stage != UpdateStage.Found && Stage != UpdateStage.Failed) return;
            Stage = UpdateStage.Downloading;
            _askFirst = false;
            Progress = 0;
            var stop = _stop = new CancellationTokenSource();
            var before = _work;
            var done = new TaskCompletionSource<bool>();
            _work = done.Task;
            try
            {
                // An earlier try may still be letting go of its files.
                await before;
                await Source.Prepare(share => { if (_stop == stop) Progress = share; }, stop.Token);
                if (_stop != stop) return;
                Source.Restart();
                Stage = UpdateStage.Restarting;
                Quit();
            }
            catch (Exception e)
            {
                if (_stop != stop) return;
                Debug.LogWarning($"[RelicRumble] The update failed: {e.Message}");
                Stage = UpdateStage.Failed;
            }
            finally { done.SetResult(true); }
        }

        /// <summary>For tests: as if nobody had looked for updates yet.</summary>
        internal void Forget()
        {
            Cancel();
            Source = null;
            Newest = null;
            Stage = UpdateStage.None;
            _askFirst = false;
        }

        /// <summary>Stops the download. Nothing in the game has changed yet.</summary>
        public void Cancel()
        {
            if (Stage != UpdateStage.Downloading && Stage != UpdateStage.Failed) return;
            _stop?.Cancel();
            _stop = null;
            Stage = UpdateStage.Found;
        }
    }
}
