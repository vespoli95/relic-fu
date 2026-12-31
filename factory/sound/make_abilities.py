"""Mixes the ability sounds, the knockout, the round-win fanfare and three fighters' voices from CC0 recordings.

    python factory/sound/make_abilities.py      (needs numpy, scipy, ffmpeg and the internet)

Nothing here is synthesized: every layer is a recording, which is cut, filtered, slowed down or reversed.
It writes Assets/Resources/Media/abilities.ogg and AbilityClips.json. Sources and licences are in sources.md.
"""
import json
import subprocess
import urllib.parse
import urllib.request
from pathlib import Path
import numpy as np
from scipy import signal

HERE = Path(__file__).resolve().parent
MEDIA = HERE.parents[1] / "Assets/Resources/Media"
CACHE = HERE / ".cache"
SR = 44100
REPOS = {  # Exact versions, so the same recordings come back.
    "vcsl": "sgossner/VCSL/7f9e4b50cf48d03092cbcb8091c77bc67cd81409/",
    "vsco": "sgossner/VSCO-2-CE/52ceb8232052f43e60090dbdccc6eff7d0252ac2/",
    "pack": "Robj1925/free-sfx-library/813cc8a0956de622a273504a2d173e1462894e3b/sounds/lavender-cc0-sounds/",
}
STRUCK = "Idiophones/Struck Idiophones/"
FALL = "75-cc0-breaking-falling-hit-sfx/bfh1_"
SWISH = "Micro Pack - Organic Wooshes/"
MONKEY = "MMRetroArcadeSoundsPack1_0_5/Vocal/wav/"
WARFORK = "warfork-cc0/sounds/players/"


def decode(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def rec(repo, path):
    """One recording, from its first sound to its last."""
    file = CACHE / f"{repo}_{path.replace('/', '_')}"
    if not file.exists():
        CACHE.mkdir(exist_ok=True)
        url = "https://raw.githubusercontent.com/" + REPOS[repo] + urllib.parse.quote(path)
        file.write_bytes(urllib.request.urlopen(url, timeout=60).read())
    x = decode(file)
    loud = np.nonzero(np.abs(x) > np.abs(x).max() * .012)[0]
    x = x[loud[0]:loud[-1] + 1]
    return x / np.abs(x).max()


def bank(name, take=0):
    """A take from the recordings that the game already has."""
    cue = [c for c in json.loads((MEDIA / "Clips.json").read_text())["cues"] if c["name"] == name][take]
    x = decode(MEDIA / "combat.mp3")[int(cue["ms"] * SR / 1000):int((cue["ms"] + cue["length"]) * SR / 1000)]
    return x / np.abs(x).max()


def shape(x, rate=1., length=None, back=False, low=None, high=None, attack=.002, tail=.08, start=0.):
    x = x[int(start * SR):]
    if rate != 1:
        x = np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)
    if length:
        x = x[:int(length * SR)]
    if back:
        x = x[::-1]
    if low:
        x = signal.sosfilt(signal.butter(2, low, "low", fs=SR, output="sos"), x)
    if high:
        x = signal.sosfilt(signal.butter(2, high, "high", fs=SR, output="sos"), x)
    x = x.copy()
    a, t = min(len(x), int(attack * SR) + 1), min(len(x), int(tail * SR) + 1)
    x[:a] *= np.linspace(0, 1, a)
    x[-t:] *= np.linspace(1, 0, t) ** 1.5
    return x / max(1e-9, np.abs(x).max())


def mix(*layers, length, tail=.12):
    """Each layer is (seconds from the start, loudness, sound)."""
    out = np.zeros(int(length * SR))
    for at, gain, x in layers:
        i = int(at * SR)
        n = min(len(x), len(out) - i)
        out[i:i + n] += x[:n] * gain
    n = int(tail * SR)
    out[-n:] *= np.linspace(1, 0, n) ** 1.5
    return out


def level(x, rms):
    """The loudness of the game's other recordings, measured where the sound is not silent."""
    x = signal.sosfilt(signal.butter(2, 35, "high", fs=SR, output="sos"), x)
    on = np.abs(x) > np.abs(x).max() * .05
    first, last = np.nonzero(on)[0][[0, -1]]
    x = x * rms / np.sqrt((x[first:last] ** 2).mean())
    return np.tanh(x / .86) * .86 if np.abs(x).max() > .86 else x


def sounds():
    anvil = rec("vcsl", STRUCK + "Anvil/Anvil_Hit1_v3_rr1_Mid.wav")
    drum = rec("vcsl", "Membranophones/Struck Membranophones/Bass Drum 1/BDrumNew_hit_v7_rr1_Sum.wav")
    skin = rec("vcsl", "Membranophones/Struck Membranophones/Frame Drum/HDrumL_HitMuted_v3_rr1_Sum.wav")
    glass = [rec("vcsl", f"Idiophones/Friction Idiophones/Wine Glasses/Sustains/Fast/glass{n}_Fast_1_{e}.wav") for n, e in (("2_F#4", "Main"), ("4_D5", "Main"))]
    chime = {n: rec("vcsl", STRUCK + f"Hand Chimes/sus_{n}_r01_main.wav") for n in ("D4", "F#4", "A4", "D5")}
    bell = rec("vcsl", STRUCK + "Tubular Bells 1/chimes_D4_ff_rr2.wav")
    tree = rec("vcsl", STRUCK + "Bell Tree/Stroke/BellTree_Stroke_3_Mid.wav")
    swell = rec("vcsl", STRUCK + "Suspended Cymbal 1/susCymb1_cresc_1.5s.wav")
    bowed = rec("vcsl", STRUCK + "Suspended Cymbal 1/susCymb1_bow_7.wav")
    brake = rec("vsco", "Percussion/BrakeDrum1_Hammer_v3_Sum.wav")
    swish = {n: rec("pack", SWISH + n + ".wav") for n in ("Swish 1", "Swish 3", "Swish 5", "Gentle Swish")}
    stone, rubble = rec("pack", FALL + "rock_breaking_01.ogg"), rec("pack", FALL + "rock_falling_03.ogg")
    shards, clink = rec("pack", FALL + "glass_breaking_02.ogg"), rec("pack", FALL + "glass_hit_01.ogg")
    thud = rec("pack", FALL + "wood_hit_01.ogg")
    horn = lambda note: rec("vsco", f"Brass/F Horn/stac/MOHorn_stac_{note}_v2_rr1.wav")
    brass = lambda note, kind="stac": rec("vsco", f"Brass/Trumpet/{kind}/Sum_SHTrumpet_{kind}_{note}_v3_rr1.wav")
    sharp = 2 ** (1 / 12)

    yield "volley", .13, mix(*[(.045 * i, 1 - .1 * i, shape(bank("bow", i % 2), rate=r, tail=.05)) for i, r in enumerate((1, .93, 1.07, .97, 1.12))],
                             (.05, .4, shape(swish["Swish 3"], length=.4)), length=.62)
    yield "blink", .115, mix((0, 1, shape(skin, rate=.7, length=.4)), (0, .5, shape(swish["Gentle Swish"], length=.45, back=True)), (.01, .7, shape(glass[0], rate=.5, length=.8, attack=.03, tail=.65, start=.3)),
                             (.03, .4, shape(glass[1], rate=.5, length=.7, attack=.05, tail=.6, start=.3)), (.02, .25, shape(bowed, rate=.6, length=.7, tail=.5)), length=.95)
    yield "soul", .11, mix((0, .8, shape(glass[1], rate=.67, length=.36, attack=.012, tail=.28, start=.3)), (0, .55, shape(swish["Swish 1"], length=.3)), (0, .5, shape(skin, rate=1.2, length=.1)), length=.4)
    yield "nova", .14, mix((0, .8, shape(bank("fire"), rate=.8, tail=.4)), (.05, 1, shape(bank("blast"), rate=.78, tail=.35)), (.05, .9, shape(drum, rate=.85, length=.8, tail=.4)), length=.95)
    yield "smoke", .12, mix((0, .7, shape(skin, rate=.8, length=.25)), (.01, .8, shape(swish["Swish 5"], length=.45, low=3500)), (.04, .7, shape(bank("cloth", 1))),
                            (.02, .45, shape(swell, rate=.7, start=1.1, length=.5, low=2600, tail=.4)), length=.7)
    yield "fault", .14, mix((0, .75, shape(anvil, rate=.75, length=.7, tail=.5)), (0, 1, shape(drum, length=.8, tail=.4)), (.04, .9, shape(stone, rate=.85)), (.18, .5, shape(rubble, rate=.9)), length=1.1)
    yield "hex", .115, mix((0, .5, shape(swell, rate=1.3, start=.75, length=.16, high=700, tail=.04)), (0, .5, shape(tree, rate=1.1, length=.8, tail=.5)), (.12, .8, shape(shards, high=900)),
                           (.12, .45, shape(glass[1], rate=1.5, length=.6, tail=.5, start=.3)), length=.95)
    yield "ice", .115, mix((0, .9, shape(clink, rate=1.15, high=600)), (0, .5, shape(swish["Swish 1"], rate=1.2, length=.3, high=500)), (0, .3, shape(glass[1], rate=2, length=.3, tail=.25, start=.3)), length=.42)
    yield "holy", .115, mix(*[(.05 * i, g, shape(chime[n], length=1, tail=.8)) for i, (n, g) in enumerate((("D4", .7), ("F#4", .6), ("A4", .6), ("D5", .7)))],
                            (0, .5, shape(bell, length=1.1, tail=.9)), (0, .3, shape(swish["Gentle Swish"], length=.5)), length=1.2, tail=.4)
    yield "kill", .15, mix((0, 1, shape(drum, rate=.9, length=.7, tail=.5)), (0, .8, shape(thud, rate=.8)), (.005, .35, shape(brake, rate=.7, length=.5, tail=.4)), length=.75)
    yield "win", .125, mix((0, .8, shape(brass("D4"), length=.16)), (.15, .8, shape(brass("D4"), length=.16)), (.30, .8, shape(brass("F4"), rate=sharp, length=.18)), (.46, .95, shape(brass("A4", "sus"), length=.85, tail=.45)),
                           (.46, .6, shape(brass("D4", "sus"), length=.85, tail=.45)), (0, .5, shape(horn("D2"), length=.3)), (.46, .6, shape(horn("D2"), length=.5, tail=.3)), (.46, .5, shape(horn("A2"), length=.5, tail=.3)),
                           (0, .35, shape(drum, length=.3)), (.46, .6, shape(drum, length=.8, tail=.5)), length=1.4, tail=.35)

    # Voices. The other five fighters keep theirs.
    people = {
        "witch": dict(Attack=["F jump_1", "F jump_2"], Ability=["F dash_1", "F dash_2"], Hurt=["F pain25", "F pain50", "F pain75"], Death=["F death", "F falldeath", "F fall_2"], Victory=["M Laugh3", "M Laugh2"]),
        "priest": dict(Attack=["W jump_1", "W jump_2"], Ability=["W dash_1", "W dash_2"], Hurt=["W pain25", "W pain50", "W pain75"], Death=["W death", "W falldeath", "W pain100"], Victory=["M Attack2", "M Attack5"]),
        "warlord": dict(Attack=["M Attack7", "M Hit11"], Ability=["M Attack3", "M Attack4"], Hurt=["M Hit24", "M Hit21", "M Hit1"], Death=["M Death7", "M Death9", "M Death2"], Victory=["M Laugh1"]),
    }
    for who, lines in people.items():
        for action, takes in lines.items():
            for take in takes:
                kind, name = take.split()
                x = rec("pack", MONKEY + name + ".wav") if kind == "M" else rec("pack", WARFORK + ("female/" if kind == "F" else "male/") + name + ".ogg")
                yield who + action, .133, shape(x, length=1.55, attack=.004, tail=.05 if len(x) < 1.5 * SR else .3)


if __name__ == "__main__":
    out, cues, at = [np.zeros(int(.04 * SR))], [], .04
    for name, rms, x in sounds():
        x = level(x, rms)
        cues.append(dict(name=name, ms=round(at * 1000), length=round(len(x) / SR * 1000)))
        gap = int(.06 * SR)
        out += [x, np.zeros(gap)]
        at += (len(x) + gap) / SR
    x = np.concatenate(out)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "1", "-i", "-", "-c:a", "libvorbis", "-q:a", "6", "-map_metadata", "-1", str(MEDIA / "abilities.ogg")],
                   input=x.astype("<f4").tobytes(), check=True)
    (MEDIA / "AbilityClips.json").write_text(json.dumps(dict(cues=cues), indent=2) + "\n")
    print(len(cues), "sounds,", round(at, 1), "seconds")
