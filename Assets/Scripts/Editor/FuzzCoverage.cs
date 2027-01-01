#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RelicRumble.Core;
using UnityEngine.TestTools;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// Which lines of the game each fuzz target ran. It counts the same lines as the unit tests' coverage, so the two can be
    /// compared. Unity only counts when it starts with -enableCodeCoverage -debugCodeOptimization.
    /// </summary>
    internal static class FuzzCoverage
    {
        // Test tools that only run inside the built .exe. The unit tests leave them out too.
        private static readonly string[] LeftOut = { "Net/OnlineProbe.cs", "LocalGraphicsProbe.cs" };
        private const string Root = "Assets/Scripts/";
        private const int HiddenLine = 0xfeefee; // What compilers write for code that is on no line.

        public static bool IsOn => Coverage.enabled;
        /// <summary>Every line that could run, by file.</summary>
        public static readonly SortedDictionary<string, SortedSet<int>> Lines = new(StringComparer.Ordinal);
        /// <summary>The lines each target ran, by target and then by file.</summary>
        public static readonly Dictionary<string, SortedDictionary<string, SortedSet<int>>> Ran = new();

        private static MethodBase[] _methods;

        /// <summary>Forgets what ran so far.</summary>
        public static void Start()
        {
            if (IsOn) Coverage.ResetAll();
        }

        /// <summary>Files what has run since Start under this name.</summary>
        public static void Stop(string target)
        {
            if (!IsOn) return;
            _methods ??= FindMethods();
            if (!Ran.TryGetValue(target, out var ran)) Ran[target] = ran = new SortedDictionary<string, SortedSet<int>>(StringComparer.Ordinal);
            foreach (var method in _methods)
                foreach (var point in Coverage.GetSequencePointsFor(method))
                {
                    if (string.IsNullOrEmpty(point.filename) || point.line >= HiddenLine) continue;
                    string file = point.filename.Replace('\\', '/');
                    int root = file.IndexOf(Root, StringComparison.Ordinal);
                    if (root < 0) continue;
                    file = file.Substring(root + Root.Length);
                    if (LeftOut.Contains(file)) continue;
                    Add(Lines, file, (int)point.line);
                    if (point.hitCount > 0) Add(ran, file, (int)point.line);
                }
        }

        private static void Add(SortedDictionary<string, SortedSet<int>> to, string file, int line)
        {
            if (!to.TryGetValue(file, out var lines)) to[file] = lines = new SortedSet<int>();
            lines.Add(line);
        }

        private static MethodBase[] FindMethods()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var methods = new List<MethodBase>();
            foreach (var type in typeof(MatchManager).Assembly.GetTypes())
            {
                // Coroutines, lambdas and local functions are types and methods of their own, so they are in here too.
                methods.AddRange(type.GetMethods(all));
                methods.AddRange(type.GetConstructors(all));
            }
            return methods.Where(method => !method.IsAbstract && method.GetMethodBody() != null).ToArray();
        }
    }
}
#endif
