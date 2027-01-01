using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.UI;
using UnityEngine;

namespace RelicRumble.Combat
{
    // What each relic does for the fighter who has it. How relics look and appear is in Arena/Relics.cs.
    public partial class FighterController
    {
        public RelicKind ActiveRelic { get; private set; }

        private static RelicsConfig RelicRules => ConfigManager.Current.relics;
        private static bool _pricking; // A thorn never sets off another thorn.
        private RelicAura _aura;
        private float _relicTimer;
        private readonly List<FighterController> _kicked = new();

        /// <summary>Picks up a relic. It takes the place of the one before, and stays until the round ends.</summary>
        public void TakeRelic(RelicKind kind)
        {
            if (_puppet) return;
            ShowRelic(kind);
            // The angel looks around for a moment before it strikes.
            _relicTimer = kind == RelicKind.Angel ? 1f : 0f;
            if (kind == RelicKind.None) return;
            FloatingTextOverlay.Spawn(transform.position, Words.Pack("{0}: {1}", Words.Upper(Relics.Name(kind)), Relics.Effect(kind)), Relics.Ink(kind), 2.4f);
        }

        private void ShowRelic(RelicKind kind)
        {
            if (kind == ActiveRelic) return;
            ActiveRelic = kind;
            if (_aura != null) Destroy(_aura.gameObject);
            _aura = null;
            PaintOutline(kind == RelicKind.None ? Inks.Outline : Relics.Ink(kind));
            if (kind == RelicKind.None) return;
            // Outside the rings of the class and the team.
            _aura = RelicAura.Create(transform, kind, (TeamIndex >= 0 ? 1.55f : 1.28f) * FighterScale, 3f * FighterScale, this);
            Relics.Tell(kind, SlotIndex);
        }

        /// <summary>The dark line around the fighter's body.</summary>
        private void PaintOutline(Color ink)
        {
            for (int i = 0; i < _instanceMaterials.Count && i < _originalColors.Count; i++)
            {
                var paint = _instanceMaterials[i];
                // Only the outline is drawn from its far side.
                if (paint == null || paint.GetFloat("_Cull") != 1f) continue;
                var color = ink.linear;
                color.a = paint.color.a;
                paint.color = color;
                color.a = _originalColors[i].a;
                _originalColors[i] = color;
            }
        }

        internal float GroundHeight => _groundY;

        private void DropRelic()
        {
            if (ActiveRelic == RelicKind.None) return;
            var kind = ActiveRelic;
            ShowRelic(RelicKind.None);
            RelicShrine.Drop(transform.position, kind);
        }

        /// <summary>For the relics that act by themselves.</summary>
        /// <param name="before">Where the fighter stood before this frame's step.</param>
        private void UseRelic(float dt, Vector3 before)
        {
            if (_relicTimer > 0f) _relicTimer -= dt;
            if (ActiveRelic == RelicKind.GoldenFoot && IsDashing) Kick(before);
            else if (ActiveRelic == RelicKind.Angel && _relicTimer <= 0f) SendAngel();
        }

        private bool CanReach(FighterController rival, float height = 1.8f) =>
            rival != null && rival != this && rival.IsAlive && !rival.IsInvulnerable && !IsProtectedAlly(rival) &&
            Mathf.Abs(rival.transform.position.y - transform.position.y) < height &&
            !ClassAbilityRunner.IsBlocked(transform.position, rival.transform.position, FighterScale);

        // A leap rises 1.95 m, and its kick still reaches someone on the ground.
        private const float LeapReachesDown = 2.1f;

        private void Kick(Vector3 before)
        {
            foreach (var rival in MatchManager.Instance.Fighters)
            {
                if (_kicked.Contains(rival) || !CanReach(rival, LeapReachesDown)) continue;
                // Anywhere along this frame's step, because a leap covers more than half a meter in one.
                Vector3 path = transform.position - before, way = rival.transform.position - before;
                path.y = way.y = 0f;
                if (path.sqrMagnitude > .0001f) way -= path * Mathf.Clamp01(Vector3.Dot(way, path) / path.sqrMagnitude);
                if (way.magnitude > RelicRules.footReach * FighterScale) continue;
                _kicked.Add(rival);
                BreakStealth();
                SoundFX.Play(SfxType.RelicFoot, .9f);
                VisualFactory.SpawnBurst(rival.transform.position + Vector3.up * .5f, Relics.Ink(RelicKind.GoldenFoot), 12, 7f, .3f, .2f);
                rival.ReceiveHit(this, _dashDir, RelicRules.footDamage, Relics.Name(RelicKind.GoldenFoot));
            }
        }

        private void SendAngel()
        {
            FighterController nearest = null;
            float best = RelicRules.angelRange;
            foreach (var rival in MatchManager.Instance.Fighters)
            {
                if (rival == null || rival.IsStealthed) continue;
                float distance = Vector3.Distance(rival.transform.position, transform.position);
                if (distance > best || !CanReach(rival)) continue;
                best = distance;
                nearest = rival;
            }
            if (nearest == null) return;
            _relicTimer = RelicRules.angelSeconds;
            Vector3 at = nearest.transform.position;
            Net.OnlineFx.Angel(SlotIndex, at);
            StrikeWithAngel(at);
            SoundFX.Play(SfxType.RelicAngel, .85f);
            VisualFactory.SpawnBurst(at + Vector3.up * .9f, Relics.Ink(RelicKind.Angel), 12, 6f, .35f, .2f);
            nearest.ReceiveHit(this, at - transform.position, RelicRules.angelDamage, Relics.Name(RelicKind.Angel));
        }

        internal void StrikeWithAngel(Vector3 at) => AngelFlight.Create(this, at);

        /// <summary>How hard this fighter's hits push. A push slides on until it wears off, so the distance grows with its square.</summary>
        internal float HitPush => ConfigManager.Current.movement.knockbackForce * .75f *
            (ActiveRelic == RelicKind.SilverArm ? Mathf.Sqrt(RelicRules.armDistance) : 1f);

        /// <summary>After this fighter hit someone.</summary>
        private void OnHitLanded(FighterController rival)
        {
            if (!IsAlive) return;
            if (ActiveRelic == RelicKind.SilverArm)
            {
                SoundFX.Play(SfxType.RelicArm, .8f);
                VisualFactory.SpawnBurst(rival.transform.position + Vector3.up * .8f, Relics.Ink(RelicKind.SilverArm), 10, 9f, .3f, .2f);
            }
            if (ActiveRelic != RelicKind.BloodPhial || _relicTimer > 0f || CurrentHealth >= MaxHealth) return;
            _relicTimer = RelicRules.phialSeconds;
            Heal();
            SoundFX.Play(SfxType.RelicPhial, .75f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * .9f, Relics.Ink(RelicKind.BloodPhial), 8, 4f, .35f, .18f);
            FloatingTextOverlay.Spawn(transform.position, "+1 HEART", Relics.Ink(RelicKind.BloodPhial), .85f);
        }

        /// <summary>After someone hit this fighter, who is still standing.</summary>
        private void PrickBack(FighterController attacker)
        {
            if (ActiveRelic != RelicKind.Thorn || attacker == null || attacker == this || _pricking || attacker.IsInvulnerable) return;
            _pricking = true;
            SoundFX.Play(SfxType.RelicThorn, .8f);
            VisualFactory.SpawnBurst(attacker.transform.position + Vector3.up * .8f, Relics.Ink(RelicKind.Thorn), 10, 6f, .3f, .18f);
            attacker.ReceiveHit(this, attacker.transform.position - transform.position, RelicRules.thornDamage, Relics.Name(RelicKind.Thorn));
            _pricking = false;
        }

        private void BreakSkull()
        {
            ShowRelic(RelicKind.None);
            SoundFX.Play(SfxType.RelicSkull, 1f, 0f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up, Relics.Ink(RelicKind.GoldenSkull), 24, 9f, .5f, .26f);
            VisualFactory.SpawnRingPulse(transform.position, Relics.Ink(RelicKind.GoldenSkull), .4f, 3.2f, .45f);
            FloatingTextOverlay.Spawn(transform.position, "SAVED!", Relics.Ink(RelicKind.GoldenSkull), 1.6f);
        }
    }
}
