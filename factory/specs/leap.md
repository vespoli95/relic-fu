# Leap

**Status:** approved

> Combine the dash and jump into one dash/jump action
>
> Straight up, make it go half as far as dash, remove existing dash buttons

- One "Leap" button replaces Jump and Dash: you dash and jump at once.
- It goes half as far as the dash did and as high as the jump, with the dash's brief protection.
- Standing still, it goes straight up.
- It recharges in 1.6 seconds, like the dash. Jumping never waited.
- It cancels a bow draw, like the dash.
- Leap uses the Jump button. The old Dash buttons do nothing. Phones get one button.

**Questions:** none.

---

*Agent notes. Ant can skip these.*

- **Lane:** core systems. Gate 2 applies.
- **Details:**
  - **Fighter:** `HandleLeapInput` in `FighterController.cs`. `movement.dashSpeed` goes from 17.5 to 10.9: with braking, a tap covers 3.3 m where the dash covered 6.6 m. Holding the direction it is 5.0 m from takeoff to landing (dash 7.3, running jump 4.2). Never slower than the fighter was already running. Only from the ground or just after leaving it, water included.
  - **Settings:** the `movement.dash...` names stay, so saved files still work. `configVersion` 9 changes a saved 17.5 to 10.9 and the Hyper Chaos preset's 22 to 14, and leaves other speeds alone.
  - **Buttons:** `BindAction.Leap` is saved under the old jump names (`k1Jump`, `k2Jump`, `padJump`), so a remapped jump button is kept. B on a gamepad still leaves the lobby.
  - **Golden Foot:** kicks during the burst as before, but covers less ground. Its height limit is now 2.1 m, because the kicker is in the air.
  - **Bots:** they leap where they dashed, and onto high ground only if they would land on it (`LeapMeters`). Their random hops are gone, since each would use the recharge. On the Weir and the Orrery they only leap where there is floor all the way (`CanLeap`), so they never leap across a gap. Players can.
  - **Online and phones:** one press counter instead of two (the message is one byte shorter, so both players need this build). `Controller.bytes` has one bigger button, and the ability button moved toward the middle.
- **Text:** new or reworded in ten languages: Leap, LEAP, Leave, "Dodge / Walls / Moats", three sliders, the tutorial line, the Golden Foot, and the Moat, Forge, Fjord and Tempest hints. The Jump and Dash texts are gone. The tutorial has 7 steps.
- **Tests:** `FightersLeap`, `ALeapLetsGoOfTheBowAndNeverSlowsAFastFighter`, `SavesFromBeforeTheLeapGetItsSpeedAndKeepTheirButtons`, and the old dash buttons in `InputTests`. The wall, trap, relic, tutorial, phone and online tests use the leap.
- **Balance:** `FighterController.cs` changed, so the duels have to run on the staging track.
- **After building:** the game's code compiles against its own engine libraries. The tests compile except where they need the Unity Editor. Nothing has run in Unity yet.
  - Shown on 2026-12-29: real captures of the phone page; mockups of the HUD, tutorial, lobby hints and controls page; a mockup clip of the leap with the game's Templar and numbers, without the burst effect; and the sounds. He gave the go-ahead ("push this change only") the same day.
