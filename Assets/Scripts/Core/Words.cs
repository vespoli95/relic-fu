using System;
using System.Collections.Generic;
using System.Text;
using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// The game's languages. The English text in the code is the key to every translation, and the translations are in
    /// Resources/Languages. Everything the menus draw goes through Show, so most code only writes English.
    /// Texts with names or numbers in them are made with Pack. They can be stored and sent to other PCs, and each PC
    /// shows them in its own language.
    /// </summary>
    public static class Words
    {
        public readonly struct Language
        {
            public readonly string Code, Name;
            public Language(string code, string name) { Code = code; Name = name; }
        }

        /// <summary>English comes first. The others are in the order of their own names.</summary>
        public static readonly Language[] Languages =
        {
            new("en", "English"), new("de", "Deutsch"), new("es", "Español"), new("fr", "Français"),
            new("it", "Italiano"), new("pl", "Polski"), new("pt-BR", "Português (Brasil)"),
            new("ru", "Русский"), new("zh-Hans", "简体中文"), new("ja", "日本語"), new("ko", "한국어")
        };

        // Characters that Unicode sets aside for private use, so no name or translation has them.
        private const char Open = '\uE000', Next = '\uE001', Close = '\uE002', AsIs = '\uE003', Capitals = '\uE004';
        private const int MaxDepth = 6;

        private static readonly string[] GivenNames = { "Bot", "Player", "Gamepad" };
        private static readonly Dictionary<string, string> Shown = new();
        private static Dictionary<string, string> _texts;
        private static string _code, _chosen, _used;

        /// <summary>For tests: collects every text that has no translation.</summary>
        internal static ICollection<string> Missing;

        // ---- Which language ----

        /// <summary>The language on this PC: the one chosen in Settings, or else the one Windows uses.</summary>
        public static string Code
        {
            get
            {
                string chosen = PersonalSettings.Current.language;
                if (chosen == _chosen) return _used;
                _chosen = chosen;
                return _used = Array.Exists(Languages, l => l.Code == chosen) ? chosen : For(Application.systemLanguage);
            }
        }

        public static int Index => Array.FindIndex(Languages, l => l.Code == Code);

        internal static string For(SystemLanguage language) => language switch
        {
            SystemLanguage.German => "de",
            SystemLanguage.Spanish => "es",
            SystemLanguage.French => "fr",
            SystemLanguage.Italian => "it",
            SystemLanguage.Polish => "pl",
            SystemLanguage.Portuguese => "pt-BR",
            SystemLanguage.Russian => "ru",
            SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => "zh-Hans",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Korean => "ko",
            _ => "en"
        };

        /// <summary>Reads a language file: an English line, then its translation, then a blank line. Skips what it can't use.</summary>
        internal static Dictionary<string, string> Read(string file)
        {
            var texts = new Dictionary<string, string>();
            foreach (string part in (file ?? "").Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                var lines = part.Trim('\n').Split('\n');
                if (lines.Length == 2 && lines[1].Trim().Length > 0) texts[lines[0]] = lines[1];
            }
            return texts;
        }

        /// <summary>The translations into one language. English has none.</summary>
        internal static Dictionary<string, string> Load(string code) =>
            code == "en" ? new Dictionary<string, string>() : Read(Resources.Load<TextAsset>("Languages/" + code)?.text);

        // ---- Its letters ----

        /// <summary>Chinese, Japanese and Korean characters have many strokes, so they can't be drawn as small as letters.</summary>
        internal static bool Dense => Code is "zh-Hans" or "ja" or "ko";

        /// <summary>One of the game's fonts. Languages with too many characters for the shared fonts have fonts of their own.</summary>
        internal static Font LoadFont(string name)
        {
            var own = Resources.Load<Font>($"Languages/Fonts/{Code}/{name}");
            return own != null ? own : Resources.Load<Font>("Scenery/" + name);
        }

        // ---- Making texts ----

        /// <summary>A text with values in it, as in Pack("Slot {0}", 3). Values are translated too, unless they are Raw.</summary>
        public static string Pack(string english, params object[] values)
        {
            var text = new StringBuilder().Append(Open).Append(english);
            foreach (object value in values) text.Append(Next).Append(value);
            return text.Append(Close).ToString();
        }

        /// <summary>A text that stays as it is in every language, such as a code or something a player typed.</summary>
        public static string Raw(string text) => $"{Open}{AsIs}{text}{Close}";

        /// <summary>Translated first, then in capitals.</summary>
        public static string Upper(string text) => $"{Open}{Capitals}{text}{Close}";

        /// <summary>A player's name. The names the game gives out, like "Bot 3", are translated. Names people typed are not.</summary>
        public static string Name(string name)
        {
            if (string.IsNullOrEmpty(name) || name == "Open Slot") return name;
            int space = name.LastIndexOf(' ');
            return space > 0 && int.TryParse(name.Substring(space + 1), out int number) && Array.IndexOf(GivenNames, name.Substring(0, space)) >= 0
                ? Pack(name.Substring(0, space) + " {0}", number)
                : Raw(name);
        }

        // ---- Showing them ----

        /// <summary>The text as this PC should show it. Texts without a translation stay in English.</summary>
        public static string Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string code = Code;
            if (code != _code)
            {
                _code = code;
                _texts = Load(code);
                Shown.Clear();
            }
            if (Shown.TryGetValue(text, out string shown)) return shown;
            // Clocks never stop making new texts.
            if (Shown.Count >= 2000) Shown.Clear();
            return Shown[text] = Unmarked(text.IndexOf(Open) < 0 ? Find(text) : Unpack(text, 0));
        }

        // A damaged text can have marks left over. The fonts have no picture for them.
        private static string Unmarked(string text)
        {
            var clean = new StringBuilder(text.Length);
            foreach (char c in text)
                if (c < Open || c > Capitals) clean.Append(c);
            return clean.Length == text.Length ? text : clean.ToString();
        }

        private static string Find(string english)
        {
            if (_texts.TryGetValue(english, out string text)) return text;
            if (Missing != null && _code != "en" && HasWord(english)) Missing.Add(english);
            return english;
        }

        private static bool HasWord(string text)
        {
            for (int i = 1; i < text.Length; i++)
                if (char.IsLetter(text[i]) && char.IsLetter(text[i - 1])) return true;
            return false;
        }

        // Translates the packed parts of a text and leaves the rest. Another PC may have sent it, so it can be damaged.
        private static string Unpack(string text, int depth)
        {
            if (depth > MaxDepth) throw new System.InvalidOperationException("too deep");
            var result = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != Open)
                {
                    if (text[i] < Open || text[i] > Capitals) result.Append(text[i]);
                    continue;
                }
                // Find the parts between this mark and the one that closes it.
                var parts = new List<string>();
                int start = i + 1, inside = 1;
                while (++i < text.Length)
                {
                    if (text[i] == Open) inside++;
                    else if (text[i] == Close && --inside == 0) break;
                    else if (text[i] == Next && inside == 1) { parts.Add(text.Substring(start, i - start)); start = i + 1; }
                }
                parts.Add(text.Substring(start, Mathf.Min(i, text.Length) - start));
                result.Append(ShowParts(parts, depth + 1));
            }
            return result.ToString();
        }

        private static string ShowParts(List<string> parts, int depth)
        {
            string first = parts[0];
            if (first.Length > 0 && first[0] == AsIs) return first.Substring(1);
            if (first.Length > 0 && first[0] == Capitals) return ShowValue(first.Substring(1), depth).ToUpperInvariant();
            var text = new StringBuilder(Find(first));
            for (int i = 1; i < parts.Count; i++) text.Replace("{" + (i - 1) + "}", ShowValue(parts[i], depth));
            return text.ToString();
        }

        private static string ShowValue(string value, int depth) => value.IndexOf(Open) < 0 ? Find(value) : Unpack(value, depth);
    }
}
