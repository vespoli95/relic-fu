"""Prints a fingerprint of everything that decides how strong the characters are. Used by dev-track.yml.

The balance playtest runs unless characters with the same fingerprint have already passed it.
"""
import hashlib
import json
import pathlib

root = pathlib.Path(__file__).resolve().parents[2]
CODE = [
    "Assets/Scripts/Classes/ClassAbilityRunner.cs",
    "Assets/Scripts/Classes/ClassCatalog.cs",
    "Assets/Scripts/Combat/CombatProjectile.cs",
    "Assets/Scripts/Combat/FighterController.cs",
    "Assets/Scripts/Combat/FighterRelic.cs",
    "Assets/Scripts/Combat/HazardZone.cs",
    "Assets/Scripts/Editor/PlaytestBalance.cs",  # The duels and the limits themselves
]
SETTINGS = ["classes", "combat", "movement", "relics"]


def numbers(value):
    """Leaves out names and descriptions, which don't change a fight."""
    if isinstance(value, dict):
        return {key: numbers(item) for key, item in value.items() if not isinstance(item, str)}
    return value


config = json.loads((root / "Assets/StreamingAssets/game_config.json").read_text(encoding="utf-8"))
mark = hashlib.sha256(json.dumps({key: numbers(config[key]) for key in SETTINGS}, sort_keys=True).encode())
for path in CODE:
    mark.update((root / path).read_bytes().replace(b"\r\n", b"\n"))
print(mark.hexdigest()[:20])
