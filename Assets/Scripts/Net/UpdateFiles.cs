using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>
    /// The files of an update. Everything happens in a folder of its own inside the game's folder, until the new files
    /// trade places with the old ones. Only files that come with the game are ever moved, because players may keep
    /// other things in the same folder.
    /// </summary>
    public static class UpdateFiles
    {
        public const string Exe = "RelicRumble.exe", New = "new";
        /// <summary>Starts a new version as the one that installs itself, followed by the process to wait for.
        /// Older games pass these, so they have to keep working.</summary>
        public const string FinishFlag = "-finishUpdate", UpdatedFlag = "-updated", FailedFlag = "-updateFailed";

        private const string Folder = ".update", Ready = "ready", Old = "old", Lock = "lock", Arguments = "arguments.txt";

        /// <summary>For tests: hears where each file is about to go, and can throw to get in its way.</summary>
        internal static Action<string> Moving;

        /// <summary>A place inside the update's folder.</summary>
        internal static string In(string root, string name) => Path.Combine(root, Folder, name);

        /// <summary>Keeps other copies of the game away from the update's folder. Throws if one has it, or if this folder can't be written to.</summary>
        internal static FileStream Claim(string root)
        {
            Directory.CreateDirectory(Path.Combine(root, Folder));
            return new FileStream(In(root, Lock), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }

        /// <summary>Removes what an earlier update left behind. The caller holds the claim.</summary>
        internal static void Empty(string root)
        {
            foreach (string path in Directory.GetFileSystemEntries(Path.Combine(root, Folder)))
            {
                if (Path.GetFileName(path) == Lock) continue;
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else File.Delete(path);
            }
        }

        /// <summary>Tidies up after an update. The program that installed it may need a moment to close.</summary>
        internal static void Clean(string root, int tries = 20)
        {
            string folder = Path.Combine(root, Folder);
            for (; tries > 0 && Directory.Exists(folder); tries--)
            {
                try
                {
                    using (Claim(root)) Empty(root);
                    Directory.Delete(folder, true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    if (tries > 1) Thread.Sleep(500);
                }
            }
        }

        // ---- Unpacking ----

        /// <summary>Unpacks a release into an empty folder. Refuses one that would write anywhere else, or that isn't the whole game.</summary>
        internal static void Unpack(string zip, string to, Action<float> progress, CancellationToken stop)
        {
            string folder = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(folder);
            using (var archive = ZipFile.OpenRead(zip))
            {
                int done = 0;
                foreach (var entry in archive.Entries)
                {
                    stop.ThrowIfCancellationRequested();
                    string path = Path.Combine(folder, Safe(entry.FullName));
                    if (!Path.GetFullPath(path).StartsWith(folder, StringComparison.Ordinal)) throw new InvalidDataException("The update has a file outside its folder.");
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")) Directory.CreateDirectory(path);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using var from = entry.Open();
                        using var file = new FileStream(path, FileMode.CreateNew);
                        from.CopyTo(file);
                    }
                    progress(++done / (float)archive.Entries.Count);
                }
            }
            if (!File.Exists(folder + Exe) || !File.Exists(folder + "UnityPlayer.dll") || !Directory.Exists(folder + Path.GetFileNameWithoutExtension(Exe) + "_Data"))
                throw new InvalidDataException("The update isn't the whole game.");
        }

        // A name that means the same place on every system, or an error.
        private static string Safe(string name)
        {
            var parts = name.Replace('\\', '/').TrimEnd('/').Split('/');
            foreach (string part in parts)
                if (part.Length == 0 || part.Trim(' ', '.').Length == 0 || part.EndsWith(".") || part.EndsWith(" ") || part.Any(c => c < ' ' || "<>:\"|?*".IndexOf(c) >= 0))
                    throw new InvalidDataException("The update has a file with a bad name.");
            if (parts[0].Equals(Folder, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The update has a file with a bad name.");
            return string.Join("/", parts);
        }

        // ---- Trading places ----

        /// <summary>
        /// Runs in the new version, from inside the update's folder, after the old one has closed. Either way it starts
        /// the game again: the new version if it worked, otherwise the old one, which is as it was.
        /// </summary>
        internal static bool Finish(string root, Func<bool> hasClosed, Action<string, string> launch, float patience = 30)
        {
            bool worked = false;
            try
            {
                // The old game is still on screen, so leave it alone.
                if (!hasClosed()) { Debug.LogWarning("[RelicRumble] The game never closed, so it wasn't updated."); return false; }
                // This program runs from the unpacked files, so they can't be moved. Copying first keeps the swap itself short.
                Copy(In(root, New), In(root, Ready));
                Swap(root, patience);
                worked = true;
            }
            catch (Exception e) { Debug.LogWarning($"[RelicRumble] The update could not be installed: {e.Message}"); }
            var arguments = new List<string>();
            try { if (File.Exists(In(root, Arguments))) arguments.AddRange(File.ReadAllLines(In(root, Arguments))); }
            catch (IOException) { }
            arguments.Add(worked ? UpdatedFlag : FailedFlag);
            launch(Path.Combine(root, Exe), Line(arguments.ToArray()));
            return worked;
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            foreach (string folder in Directory.GetDirectories(from)) Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
        }

        /// <summary>Puts the new files in place of the old ones. If one of them can't move, they all go back, and it throws.</summary>
        internal static void Swap(string root, float patience)
        {
            string ready = In(root, Ready), old = In(root, Old);
            if (Directory.Exists(old)) Directory.Delete(old, true);
            Directory.CreateDirectory(old);
            var names = Directory.GetFileSystemEntries(ready).Select(Path.GetFileName).ToArray();
            var moved = new Stack<(string from, string to)>();
            var until = DateTime.UtcNow.AddSeconds(patience);
            void Go(string name, string from, string to)
            {
                Move(Path.Combine(from, name), Path.Combine(to, name), until);
                moved.Push((Path.Combine(from, name), Path.Combine(to, name)));
            }
            try
            {
                foreach (string name in names)
                    if (File.Exists(Path.Combine(root, name)) || Directory.Exists(Path.Combine(root, name))) Go(name, root, old);
                foreach (string name in names) Go(name, ready, root);
            }
            catch
            {
                until = DateTime.UtcNow.AddSeconds(patience);
                while (moved.Count > 0)
                {
                    var (from, to) = moved.Pop();
                    Move(to, from, until);
                }
                throw;
            }
        }

        // Windows, a virus scanner or the crash handler can hold on to a file for a few seconds.
        private static void Move(string from, string to, DateTime until)
        {
            while (true)
            {
                try
                {
                    Moving?.Invoke(to);
                    if (Directory.Exists(from)) Directory.Move(from, to);
                    else File.Move(from, to);
                    return;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException && DateTime.UtcNow < until) { Thread.Sleep(250); }
            }
        }

        // ---- Starting programs ----

        /// <summary>Remembers how the game was started, so that it starts the same way again.</summary>
        internal static void KeepArguments(string root, string[] all) =>
            File.WriteAllLines(In(root, Arguments), all.Skip(1).Where(a => a != UpdatedFlag && a != FailedFlag && a.IndexOf('\n') < 0));

        /// <summary>Arguments as one line, the way Windows takes them apart again.</summary>
        internal static string Line(params string[] arguments)
        {
            var line = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (line.Length > 0) line.Append(' ');
                line.Append('"');
                int slashes = 0;
                foreach (char c in argument)
                {
                    if (c == '\\') { slashes++; continue; }
                    // Backslashes only count double in front of a quote.
                    line.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                    slashes = 0;
                }
                line.Append('\\', slashes * 2).Append('"');
            }
            return line.ToString();
        }

        internal static void Start(string exe, string arguments) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, arguments)
            { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false })?.Dispose();
    }
}
