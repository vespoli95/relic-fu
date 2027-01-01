#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using RelicRumble.Combat;
using RelicRumble.Core;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>Random input for one fuzz case. The same seed always gives the same input.</summary>
    internal sealed class FuzzInput
    {
        private readonly System.Random _random;

        public FuzzInput(int seed) => _random = new System.Random(seed);

        // ---- Numbers ----

        public int Int(int below) => _random.Next(below);
        /// <summary>Both ends count.</summary>
        public int Int(int from, int to) => from + (int)(_random.NextDouble() * ((double)to - from + 1));
        public float Float(float from, float to) => from + (float)_random.NextDouble() * (to - from);
        public bool Chance(float share) => _random.NextDouble() < share;
        public T Pick<T>(IReadOnlyList<T> from) => from[_random.Next(from.Count)];
        public Vector2 Direction()
        {
            float angle = Float(0, Mathf.PI * 2);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static readonly int[] EdgeInts = { 0, 1, -1, 7, 8, 9, 127, 128, 255, 256, 65535, 65536, 999999, -999999, int.MaxValue, int.MinValue };

        /// <summary>A number nobody expected, often just past an edge.</summary>
        public int WildInt() => Chance(.7f) ? Pick(EdgeInts) : Int(-1000, 1000);

        private static readonly float[] EdgeFloats =
            { 0, -0f, 1, -1, 1e-30f, 1e9f, -1e9f, float.MaxValue, float.MinValue, float.Epsilon, float.NaN, float.PositiveInfinity, float.NegativeInfinity };

        public float WildFloat() => Chance(.7f) ? Pick(EdgeFloats) : Float(-1000, 1000);

        // ---- Text ----

        // Quotes and brackets break parsers, and the last few are the game's own marks for packed texts.
        private const string Letters = "abcXYZ0123456789 _-.!'\n\r\t{}[]\"\\&?#+=%<>/;:,\uE000\uE001\uE002\uE003\uE004éüßЖя日本한국🗡\u200B\u0000";

        /// <summary>It can hold half a character, as when a text is cut in the wrong place.</summary>
        public string Garbage(int longest)
        {
            int length = Int(0, longest);
            var text = new StringBuilder(length);
            for (int i = 0; i < length; i++) text.Append(Letters[Int(Letters.Length)]);
            return text.ToString();
        }

        /// <summary>Cuts, repeats, swaps and overwrites characters.</summary>
        public string Mutate(string text)
        {
            if (Chance(.05f)) return "";
            if (Chance(.05f)) return Garbage(200);
            var result = new StringBuilder(text);
            for (int edit = Int(1, 8); edit > 0 && result.Length > 0; edit--)
            {
                int at = Int(result.Length), length = Math.Min(Int(1, 12), result.Length - at);
                switch (Int(5))
                {
                    case 0: result.Remove(at, length); break;
                    case 1: result.Insert(at, result.ToString(at, length)); break;
                    case 2: result.Insert(at, Garbage(6)); break;
                    case 3: result[at] = Letters[Int(Letters.Length)]; break;
                    default: if (Chance(.2f)) result.Length = at; break;
                }
            }
            return result.ToString();
        }

        private static readonly Regex JsonValue = new("(?<=\"[A-Za-z0-9_]+\"\\s*:\\s*)(\"(?:[^\"\\\\]|\\\\.)*\"|-?[0-9][0-9.eE+-]*|true|false|null)");
        private static readonly string[] EdgeValues =
        {
            "0", "1", "-1", "0.5", "-0.0001", "255", "256", "999999999", "-999999999", "2147483647", "-2147483648", "99999999999999999999",
            "1e38", "-1e38", "1e-38", "1e999", "-1e999", "NaN", "Infinity", "-Infinity", "\"\"", "\"12\"", "null", "true", "false", "[]", "{}", "[1,2,3]"
        };

        /// <summary>Puts unexpected values behind the real names, so the text still parses and the values get through.</summary>
        public string MutateJson(string json, int most = 6)
        {
            var found = JsonValue.Matches(json);
            if (found.Count == 0) return json;
            var at = new SortedSet<int>();
            for (int i = Int(1, most); i > 0; i--) at.Add(Int(found.Count));
            var result = new StringBuilder();
            int from = 0;
            foreach (int i in at)
            {
                var old = found[i];
                result.Append(json, from, old.Index - from).Append(JsonEdge());
                from = old.Index + old.Length;
            }
            return result.Append(json, from, json.Length - from).ToString();
        }

        private string JsonEdge() => Chance(.7f) ? Pick(EdgeValues) : Chance(.5f) ? Int(-50, 50).ToString() : Quote(Garbage(24));

        public static string Quote(string text)
        {
            var result = new StringBuilder("\"");
            foreach (char c in text)
                if (c == '"' || c == '\\') result.Append('\\').Append(c);
                else if (c < ' ') result.Append("\\u").Append(((int)c).ToString("x4"));
                else result.Append(c);
            return result.Append('"').ToString();
        }

        // ---- Bytes ----

        public byte[] Bytes(int longest)
        {
            var bytes = new byte[Int(1, longest)];
            _random.NextBytes(bytes);
            return bytes;
        }

        /// <summary>Flips bits, overwrites bytes, and cuts off or adds to the end.</summary>
        public byte[] Mutate(byte[] bytes)
        {
            var result = new List<byte>(bytes);
            for (int edit = Int(1, 6); edit > 0 && result.Count > 1; edit--)
            {
                int at = Int(1, result.Count - 1); // The first byte only says what kind of message it is.
                switch (Int(5))
                {
                    case 0: result[at] ^= (byte)(1 << Int(8)); break;
                    case 1: result[at] = (byte)(Chance(.5f) ? 255 : 0); break;
                    case 2: result[at] = (byte)Int(256); break;
                    case 3: result.RemoveRange(at, result.Count - at); break;
                    default: result.AddRange(Bytes(20)); break;
                }
            }
            return result.ToArray();
        }
    }

    /// <summary>
    /// Plays one fighter at random. Every second or so it picks a new habit, because pure noise in every frame just shivers on the
    /// spot and never gets anywhere near a wall, a trap or a rival.
    /// </summary>
    internal sealed class FuzzFighter : IInputSource
    {
        private enum Habit { Shiver, Run, Hunt, Mash, Stand, Leap }

        /// <summary>How many frames of input all of them have made up.</summary>
        public static int Frames;

        private readonly FuzzInput _fuzz;
        private Habit _habit;
        private Vector2 _way;
        private float _until;
        private bool _held;

        public FuzzFighter(int seed) => _fuzz = new FuzzInput(seed);

        public FighterInputFrame PollInput(FighterController self)
        {
            Frames++;
            if (Time.time >= _until)
            {
                _until = Time.time + _fuzz.Float(.2f, 1.8f);
                _habit = (Habit)_fuzz.Int(6);
                _way = _fuzz.Direction();
            }
            Vector3 here = self.transform.position;
            Vector2 move = _habit switch { Habit.Shiver => _fuzz.Direction(), Habit.Stand => Vector2.zero, _ => _way };
            Vector2 aim = _fuzz.Chance(.8f) ? _way : _fuzz.Direction();
            Vector3 cursor = new(_fuzz.Float(-30, 30), 0, _fuzz.Float(-20, 20));
            if (_habit == Habit.Hunt && Nearest(self) is { } rival)
            {
                Vector3 to = rival.transform.position - here;
                move = aim = new Vector2(to.x, to.z).normalized;
                cursor = rival.transform.position;
            }
            if (_fuzz.Chance(.03f)) move *= 5; // Longer than any stick goes
            if (_fuzz.Chance(.05f)) aim = Vector2.zero;
            bool before = _held;
            if (_fuzz.Chance(_habit == Habit.Mash ? .5f : .12f)) _held = !_held;
            return new FighterInputFrame
            {
                Move = move, Aim = aim, HasCursorWorldPos = _fuzz.Chance(.6f), CursorWorldPos = cursor,
                ThrowHeld = _held, ThrowPressed = _held && !before, ThrowReleased = !_held && before,
                LeapPressed = _fuzz.Chance(_habit == Habit.Leap ? .4f : .04f),
                AbilityPressed = _fuzz.Chance(_habit == Habit.Mash ? .4f : .06f)
            };
        }

        private static FighterController Nearest(FighterController self)
        {
            FighterController best = null;
            foreach (var other in MatchManager.Instance.Fighters)
                if (other != null && other != self && other.IsAlive && (best == null ||
                    (other.transform.position - self.transform.position).sqrMagnitude < (best.transform.position - self.transform.position).sqrMagnitude)) best = other;
            return best;
        }
    }
}
#endif
