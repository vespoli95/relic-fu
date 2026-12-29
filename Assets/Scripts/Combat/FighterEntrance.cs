using UnityEngine;

namespace RelicRumble.Combat
{
    // Walking in over the drawbridge, before the first round. See Entrance.
    public partial class FighterController
    {
        private bool _entering;

        /// <summary>Stands or walks here, whatever is in the way. True when a foot comes down.</summary>
        /// <param name="heading">Zero once it has arrived. It then turns to where it faces when the round starts.</param>
        internal bool WalkIn(Vector3 at, Vector3 heading, float speed, float dt)
        {
            _entering = true;
            _cc.enabled = false;
            _posY = _groundY = 0;
            transform.position = new Vector3(at.x, 0, at.z);
            var turned = Quaternion.LookRotation(heading == Vector3.zero ? _facing : heading);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, turned, 600 * dt);
            if (speed <= 0)
            {
                ShowBody("Idle", Mathf.Repeat(Time.time * .25f + SlotIndex * .13f, 1), dt);
                return false;
            }
            float cycles = _walkAnimPhase * _rig.Motion.Stride / (2 * Mathf.PI);
            _walkAnimPhase += dt * (9.5f + speed * .5f);
            float now = _walkAnimPhase * _rig.Motion.Stride / (2 * Mathf.PI);
            ShowBody("Run", Mathf.Repeat(now, 1), dt);
            return Mathf.Floor(cycles * 2) != Mathf.Floor(now * 2);
        }

        /// <summary>Ends the walk exactly where the round starts for it.</summary>
        internal void StandReady(Vector3 spawn)
        {
            _entering = false;
            transform.position = spawn;
            transform.rotation = Quaternion.LookRotation(_facing);
            _cc.enabled = true;
        }
    }
}
