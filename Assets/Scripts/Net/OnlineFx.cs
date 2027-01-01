using System.Collections.Generic;
using System.IO;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.UI;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>
    /// Sparks, sounds, callouts and camera shakes for online guests. The host's game makes them as usual and keeps a
    /// copy of each call. A guest's own game stays silent and plays the host's calls instead, so both see the same fight.
    /// Every method returns true if the effect should also happen here.
    /// </summary>
    public static class OnlineFx
    {
        public enum Mode { Normal, Record, Mute }
        public static Mode Now { get; private set; }

        private enum Kind : byte { Burst, Ring, Sound, Voice, Clip, Text, Shake, Tether, Nova, Angel }
        private static readonly string[] Voices = { "Attack", "Ability", "Hurt", "Death", "Victory" };
        private static readonly string[] Clips = { "0", "1", "2", "3", "4", "5", "6", "7", "Slam", "Slash", "Volley" };
        private const int MaxBytes = 12000, MaxText = 120;

        private static readonly MemoryStream Buffer = new();
        private static readonly BinaryWriter Out = new(Buffer);
        private static bool _replaying;

        public static void Set(Mode mode)
        {
            if (Now == mode) return;
            Now = mode;
            Buffer.SetLength(0);
        }

        /// <summary>The effects since the last call, or null if there were none.</summary>
        public static byte[] Take()
        {
            if (Buffer.Length == 0) return null;
            var bytes = Buffer.ToArray();
            Buffer.SetLength(0);
            return bytes;
        }

        private static bool Start(Kind kind)
        {
            if (Now == Mode.Normal || _replaying) return false;
            // A guest that falls far behind can miss sparks, but never hits or scores.
            if (Now == Mode.Mute || Buffer.Length > MaxBytes) return false;
            Out.Write((byte)kind);
            return true;
        }

        private static bool Here => Now != Mode.Mute || _replaying;

        public static bool Burst(Vector3 at, Color color, int count, float speed, float lifetime, float scale)
        {
            if (Start(Kind.Burst))
            {
                Out.Point(at); Out.Paint(color); Out.Small(count, 1); Out.Small(speed, 10); Out.Small(lifetime, 100); Out.Small(scale, 100);
            }
            return Here;
        }

        public static bool Ring(Vector3 at, Color color, float from, float to, float duration)
        {
            if (Start(Kind.Ring)) { Out.Point(at); Out.Paint(color); Out.Meters(from); Out.Meters(to); Out.Small(duration, 100); }
            return Here;
        }

        public static bool Sound(SfxType type, float volume, float jitter)
        {
            if (Start(Kind.Sound)) { Out.Write((byte)type); Out.Small(volume, 100); Out.Meters(jitter); }
            return Here;
        }

        public static bool Voice(ClassId id, string action, float x)
        {
            int index = System.Array.IndexOf(Voices, action);
            if (index >= 0 && Start(Kind.Voice)) { Out.Write((byte)id); Out.Write((byte)index); Out.Meters(x); }
            return Here;
        }

        public static bool Clip(string name, Transform owner, Vector3 at, Vector3 direction, Vector3 scale)
        {
            int index = System.Array.IndexOf(Clips, name);
            if (index >= 0 && Start(Kind.Clip))
            {
                var fighter = owner != null ? owner.GetComponent<FighterController>() : null;
                Out.Write((byte)index);
                Out.Write((sbyte)(fighter != null ? fighter.SlotIndex : -1));
                Out.Point(at); Out.Point(direction.normalized); Out.Point(scale);
            }
            return Here;
        }

        public static bool Text(Vector3 at, string text, Color color, float duration)
        {
            if (!string.IsNullOrEmpty(text) && Start(Kind.Text))
            {
                Out.Point(at); Out.Write(text.Length > MaxText ? text.Substring(0, MaxText) : text); Out.Paint(color); Out.Small(duration, 50);
            }
            return Here;
        }

        public static bool Shake(float strength, float duration)
        {
            if (Start(Kind.Shake)) { Out.Small(strength, 100); Out.Small(duration, 100); }
            return Here;
        }

        public static bool Tether(Vector3 from, Vector3 to, float scale)
        {
            if (Start(Kind.Tether)) { Out.Point(from); Out.Point(to); Out.Meters(scale); }
            return Here;
        }

        public static bool Nova(Vector3 at, float radius)
        {
            if (Start(Kind.Nova)) { Out.Point(at); Out.Meters(radius); }
            return Here;
        }

        /// <summary>The flight of a fighter's angel. Unlike the others, it is only for guests: the host's game shows it by itself.</summary>
        public static void Angel(int slot, Vector3 at)
        {
            if (Start(Kind.Angel)) { Out.Write((byte)slot); Out.Point(at); }
        }

        /// <summary>Plays effects recorded by the host.</summary>
        public static void Replay(byte[] bytes, List<FighterController> fighters)
        {
            _replaying = true;
            try
            {
                using var from = new BinaryReader(new MemoryStream(bytes));
                while (from.BaseStream.Position < from.BaseStream.Length) ReplayOne(from, fighters);
            }
            // A cut-off or damaged packet only loses sparks.
            catch (System.Exception e) when (e is IOException || e is System.FormatException || e is System.ArgumentException) { }
            finally { _replaying = false; }
        }

        private static void ReplayOne(BinaryReader from, List<FighterController> fighters)
        {
            switch ((Kind)from.ReadByte())
            {
                case Kind.Burst:
                    VisualFactory.SpawnBurst(from.Point(), from.Paint(), Mathf.Min(40, from.ReadByte()), from.Small(10), from.Small(100), from.Small(100));
                    break;
                case Kind.Ring:
                    VisualFactory.SpawnRingPulse(from.Point(), from.Paint(), from.Meters(), from.Meters(), from.Small(100));
                    break;
                case Kind.Sound:
                    SoundFX.Play((SfxType)from.ReadByte(), from.Small(100), from.Meters());
                    break;
                case Kind.Voice:
                    SoundFX.Voice((ClassId)from.ReadByte(), Voices[Mathf.Min(from.ReadByte(), Voices.Length - 1)], from.Meters());
                    break;
                case Kind.Clip:
                {
                    string name = Clips[Mathf.Min(from.ReadByte(), Clips.Length - 1)];
                    int slot = from.ReadSByte();
                    var owner = fighters.Find(f => f != null && f.SlotIndex == slot);
                    CombatClip.Play(name, owner != null ? owner.transform : null, from.Point(), from.Point(), from.Point());
                    break;
                }
                case Kind.Text:
                {
                    var at = from.Point();
                    string text = from.ReadString();
                    FloatingTextOverlay.Spawn(at, text, from.Paint(), from.Small(50));
                    break;
                }
                case Kind.Shake:
                {
                    float strength = from.Small(100), duration = from.Small(100);
                    CameraRig.Instance?.AddShake(strength, duration);
                    break;
                }
                case Kind.Tether: AbilityVisuals.SpawnSoulBlinkTether(from.Point(), from.Point(), from.Meters()); break;
                case Kind.Nova: AbilityVisuals.SpawnCinderNovaBurst(from.Point(), from.Meters()); break;
                case Kind.Angel:
                {
                    int slot = from.ReadByte();
                    var at = from.Point();
                    var owner = fighters.Find(f => f != null && f.SlotIndex == slot);
                    if (owner != null) owner.StrikeWithAngel(at);
                    break;
                }
                default: throw new EndOfStreamException();
            }
        }
    }

    /// <summary>Packs numbers for online messages: centimeters, 0-255 fractions and 8-bit colors.</summary>
    internal static class OnlinePacking
    {
        public static void Meters(this BinaryWriter to, float value) => to.Write((short)Mathf.Clamp(Mathf.RoundToInt(value * 100), short.MinValue, short.MaxValue));
        public static float Meters(this BinaryReader from) => from.ReadInt16() * .01f;
        public static void Small(this BinaryWriter to, float value, float steps) => to.Write((byte)Mathf.Clamp(Mathf.RoundToInt(value * steps), 0, 255));
        public static float Small(this BinaryReader from, float steps) => from.ReadByte() / steps;
        public static void Angle(this BinaryWriter to, float degrees) => to.Write((ushort)(Mathf.Repeat(degrees, 360) * (65535f / 360)));
        public static float Angle(this BinaryReader from) => from.ReadUInt16() * (360 / 65535f);
        public static void Point(this BinaryWriter to, Vector3 p) { to.Meters(p.x); to.Meters(p.y); to.Meters(p.z); }
        public static Vector3 Point(this BinaryReader from) => new(from.Meters(), from.Meters(), from.Meters());
        public static void Paint(this BinaryWriter to, Color c) { to.Small(c.r, 255); to.Small(c.g, 255); to.Small(c.b, 255); to.Small(c.a, 255); }
        public static Color Paint(this BinaryReader from) => new(from.Small(255), from.Small(255), from.Small(255), from.Small(255));
    }
}
