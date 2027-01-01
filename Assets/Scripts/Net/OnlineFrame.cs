using System;
using System.Collections.Generic;
using System.IO;
using RelicRumble.Arena;
using RelicRumble.Combat;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Net
{
    [Flags]
    public enum FighterFlags : ushort
    {
        Alive = 1, Stealth = 2, Ward = 4, Dashing = 8, Airborne = 16, Drawing = 32, Nocked = 64, Bot = 128
    }

    public struct FighterFrame
    {
        public int Slot, Health, Pose, Relic;
        public Vector3 Position;
        public float Ground, Yaw, Progress, Primary, Ability, Dash, Charge, ActiveSeconds;
        public FighterFlags Flags;
        public bool Has(FighterFlags flag) => (Flags & flag) != 0;
    }

    /// <summary>A projectile, a fire pool, a wraith or a relic. The ID tells guests when one appears and goes.</summary>
    public struct ThingFrame
    {
        public int Id, Kind, Owner;
        public Vector3 Position;
        public float Yaw, Radius, Duration, Elapsed;
    }

    public struct BarrelFrame
    {
        public bool Alive, Ignited;
        public Vector3 Position;
        public float Fuse;
    }

    /// <summary>
    /// Everything that moves or counts down in an online fight, at one moment. The host sends about 30 a second.
    /// Each one is complete, so a lost one doesn't matter.
    /// </summary>
    public sealed class OnlineFrame
    {
        public float Time, TimeScale, RoundTimer, Entrance, Countdown, Title, DeathRadius;
        public byte Round;
        public bool Frozen;
        public uint Crates;
        public uint Walls;
        public readonly List<FighterFrame> Fighters = new();
        public readonly List<ThingFrame> Shots = new(), Zones = new(), Shrines = new();
        public readonly List<BarrelFrame> Barrels = new();
        public readonly List<float> Runes = new(), Traps = new();

        public static OnlineFrame Capture(MatchManager match, byte round)
        {
            var frame = new OnlineFrame {
                Time = UnityEngine.Time.realtimeSinceStartup, TimeScale = UnityEngine.Time.timeScale, Round = round,
                Frozen = match.IsFrozen, RoundTimer = match.RoundTimerRemaining, Entrance = match.EntranceRemaining, Countdown = match.CountdownRemaining,
                Title = match.TitleRemaining, DeathRadius = match.CurrentSuddenDeathRadius, Crates = DestructibleCrate.Standing(),
                Walls = BreakableWall.Capture()
            };
            foreach (var fighter in match.Fighters) if (fighter != null) frame.Fighters.Add(fighter.Capture());
            foreach (var shot in CombatProjectile.AllActive) if (shot != null) frame.Shots.Add(shot.Capture());
            HazardZone.Capture(frame.Zones);
            RelicShrine.Capture(frame.Shrines);
            AlchemistBarrel.Capture(frame.Barrels);
            ArenaRune.Capture(frame.Runes);
            SpikeTrap.Capture(frame.Traps);
            return frame;
        }

        public byte[] Write()
        {
            var stream = new MemoryStream(512);
            var to = new BinaryWriter(stream);
            to.Write((byte)OnlinePacket.Frame);
            to.Write(Time); to.Write(Round); to.Write(Frozen); to.Small(TimeScale, 100);
            to.Meters(RoundTimer); to.Small(Entrance, 25); to.Small(Countdown, 25); to.Small(Title, 25); to.Meters(DeathRadius);
            to.Write(Crates); to.Write(Walls);
            to.Write((byte)Fighters.Count);
            foreach (var f in Fighters)
            {
                to.Write((byte)f.Slot); to.Write((ushort)f.Flags); to.Write((byte)(f.Health & 7)); to.Write((byte)f.Relic);
                to.Point(f.Position); to.Meters(f.Ground); to.Angle(f.Yaw); to.Write((byte)f.Pose); to.Small(f.Progress, 255);
                to.Small(f.Primary, 255); to.Small(f.Ability, 255); to.Small(f.Dash, 255); to.Small(f.Charge, 255); to.Small(f.ActiveSeconds, 10);
            }
            WriteThings(to, Shots, false);
            WriteThings(to, Zones, true);
            WriteThings(to, Shrines, false);
            to.Write((byte)Barrels.Count);
            foreach (var b in Barrels) { to.Write((byte)((b.Alive ? 1 : 0) | (b.Ignited ? 2 : 0))); to.Meters(b.Position.x); to.Meters(b.Position.z); to.Small(b.Fuse, 200); }
            to.Write((byte)Runes.Count);
            foreach (float r in Runes) to.Small(r, 15);
            to.Write((byte)Traps.Count);
            foreach (float t in Traps) to.Small(t, 50);
            return stream.ToArray();
        }

        /// <summary>Reads a frame, or returns null if it is damaged.</summary>
        public static OnlineFrame Read(byte[] bytes)
        {
            try
            {
                using var from = new BinaryReader(new MemoryStream(bytes));
                from.ReadByte();
                var frame = new OnlineFrame {
                    Time = from.ReadSingle(), Round = from.ReadByte(), Frozen = from.ReadBoolean(), TimeScale = from.Small(100),
                    RoundTimer = from.Meters(), Entrance = from.Small(25), Countdown = from.Small(25), Title = from.Small(25), DeathRadius = from.Meters(),
                    Crates = from.ReadUInt32(), Walls = from.ReadUInt32()
                };
                for (int i = from.ReadByte(); i > 0; i--)
                    frame.Fighters.Add(new FighterFrame {
                        Slot = from.ReadByte(), Flags = (FighterFlags)from.ReadUInt16(), Health = from.ReadByte(), Relic = from.ReadByte(),
                        Position = from.Point(), Ground = from.Meters(), Yaw = from.Angle(), Pose = from.ReadByte(), Progress = from.Small(255),
                        Primary = from.Small(255), Ability = from.Small(255), Dash = from.Small(255), Charge = from.Small(255), ActiveSeconds = from.Small(10)
                    });
                ReadThings(from, frame.Shots, false);
                ReadThings(from, frame.Zones, true);
                ReadThings(from, frame.Shrines, false);
                for (int i = from.ReadByte(); i > 0; i--)
                {
                    byte state = from.ReadByte();
                    frame.Barrels.Add(new BarrelFrame {
                        Alive = (state & 1) != 0, Ignited = (state & 2) != 0, Position = new Vector3(from.Meters(), 0, from.Meters()), Fuse = from.Small(200)
                    });
                }
                for (int i = from.ReadByte(); i > 0; i--) frame.Runes.Add(from.Small(15));
                for (int i = from.ReadByte(); i > 0; i--) frame.Traps.Add(from.Small(50));
                return float.IsNaN(frame.Time) || float.IsInfinity(frame.Time) ? null : frame;
            }
            catch (EndOfStreamException) { return null; }
        }

        private static void WriteThings(BinaryWriter to, List<ThingFrame> things, bool timed)
        {
            int count = Mathf.Min(things.Count, 255);
            to.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var t = things[i];
                to.Write((ushort)t.Id); to.Write((byte)t.Kind); to.Write((sbyte)t.Owner); to.Point(t.Position); to.Angle(t.Yaw);
                if (timed) { to.Small(t.Radius, 20); to.Small(t.Duration, 20); to.Small(t.Elapsed, 20); }
            }
        }

        private static void ReadThings(BinaryReader from, List<ThingFrame> things, bool timed)
        {
            for (int i = from.ReadByte(); i > 0; i--)
            {
                var t = new ThingFrame { Id = from.ReadUInt16(), Kind = from.ReadByte(), Owner = from.ReadSByte(), Position = from.Point(), Yaw = from.Angle() };
                if (timed) { t.Radius = from.Small(20); t.Duration = from.Small(20); t.Elapsed = from.Small(20); }
                things.Add(t);
            }
        }
    }

    /// <summary>The first byte of a message that is not JSON.</summary>
    internal enum OnlinePacket : byte { Frame = 1, Effects = 2, Controls = 3 }
}
