using System;
using System.IO;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// Builds a prefilled bug-report email and locates the game's log folder.
    /// Nothing is sent automatically; the player decides whether to send the email or attach the log.
    /// </summary>
    public static class BugReport
    {
        public const string Email = "antvespolidev@gmail.com";

        /// <summary>For tests: intercepts opening external URLs/folders so nothing launches outside the test.</summary>
        internal static Action<string> OpenUrl;

        public static string BuildMailtoUrl() =>
            BuildMailtoUrl(Application.version, SystemInfo.operatingSystem, SystemInfo.graphicsDeviceName, Words.Code);

        public static string BuildMailtoUrl(string version, string os, string gpu, string language)
        {
            version = string.IsNullOrEmpty(version) ? "unknown" : version;
            os = string.IsNullOrEmpty(os) ? "unknown" : os;
            gpu = string.IsNullOrEmpty(gpu) ? "unknown" : gpu;
            language = string.IsNullOrEmpty(language) ? "en" : language;

            string subject = $"Relic Rumble {version} bug report";
            string body =
                "What happened:\n\n" +
                "Steps to repeat it:\n\n" +
                "---\n" +
                $"Version: {version}\n" +
                $"OS: {os}\n" +
                $"Graphics: {gpu}\n" +
                $"Language: {language}\n" +
                "(Attach Player.log from the folder that just opened if you can. Note: it can contain your Windows user name.)";

            return $"mailto:{Email}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
        }

        public static string LogFolder() => LogFolder(Application.consoleLogPath, Application.persistentDataPath);

        internal static string LogFolder(string consoleLogPath, string fallbackFolder)
        {
            if (!string.IsNullOrEmpty(consoleLogPath))
            {
                string dir = Path.GetDirectoryName(consoleLogPath);
                if (!string.IsNullOrEmpty(dir)) return dir;
            }
            return fallbackFolder ?? "";
        }

        internal static string FolderUri(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return "";
            try { return new Uri(Path.GetFullPath(folder)).AbsoluteUri; }
            catch { return folder; }
        }

        public static void OpenReport()
        {
            OpenTarget(BuildMailtoUrl());
            string folder = LogFolder();
            if (!string.IsNullOrEmpty(folder)) OpenTarget(FolderUri(folder));
        }

        internal static void OpenTarget(string target)
        {
            if (OpenUrl != null) { OpenUrl(target); return; }
            Application.OpenURL(target);
        }
    }
}
