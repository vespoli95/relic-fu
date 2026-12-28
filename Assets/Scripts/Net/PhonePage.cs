using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>
    /// The phone controller in this PC's language. The page itself is a finished file in English, so the translations go in
    /// as the game gets ready to serve it: a script that swaps the texts, and the letters its fonts don't have.
    /// </summary>
    public static class PhonePage
    {
        // The page drops accents from the names people type on their phones.
        private const string OldNames = @"/[^\w\s\-'.!]/g", NewNames = @"/[^\p{L}\p{N}_\s\-'.!]/gu";

        /// <summary>The compressed page to serve.</summary>
        public static byte[] Controller()
        {
            byte[] page = Resources.Load<TextAsset>("Controller").bytes;
            string code = Words.Code;
            var file = Resources.Load<TextAsset>("Languages/Phones/" + code);
            if (file == null) return page;

            string html = Unzip(page).Replace("<html lang=\"en\">", $"<html lang=\"{code}\">").Replace(OldNames, NewNames);
            string script = Resources.Load<TextAsset>("Languages/Phones/Script").text.Replace("TEXTS", Json(Words.Read(file.text)));
            string letters = Resources.Load<TextAsset>("Languages/Phones/Letters").text;
            return Zip(html.Replace("</head>", $"<style>{letters}</style><script>{script}</script></head>"));
        }

        private static string Json(Dictionary<string, string> texts)
        {
            var json = new StringBuilder("{");
            foreach (var pair in texts) json.Append(json.Length > 1 ? "," : "").Append(Quote(pair.Key)).Append(':').Append(Quote(pair.Value));
            return json.Append('}').ToString();
        }

        private static string Quote(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("<", "\\u003c") + "\"";

        internal static string Unzip(byte[] bytes)
        {
            using var from = new StreamReader(new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress), Encoding.UTF8);
            return from.ReadToEnd();
        }

        private static byte[] Zip(string text)
        {
            var bytes = new MemoryStream();
            using (var to = new GZipStream(bytes, System.IO.Compression.CompressionLevel.Fastest)) to.Write(Encoding.UTF8.GetBytes(text));
            return bytes.ToArray();
        }
    }
}
