"""Makes one report of what the fuzz test tried and reached. Used by _verify-and-build.yml.

python3 fuzz.py <folder with shard-N.json files> [expected reports]

It fails when a computer's report is missing. The bugs themselves fail the jobs that found them. How much was covered is only
shown: there is no lowest percentage, because the unit tests have one.
"""
import collections
import json
import os
import pathlib
import re
import sys

AREAS = [
    ("Fighters and abilities", ("Combat/", "Classes/")),
    ("Bots", ("AI/",)),
    ("Arenas, relics and traps", ("Arena/",)),
    ("Match, scoring and tutorial", ("Core/",)),
    ("Online play and phones", ("Net/",)),
    ("Menus and HUD", ("UI/",)),
    ("Settings, rules and controls", ("Config/", "Input/", "Platform/")),
]

folder = pathlib.Path(sys.argv[1])
expected = int(sys.argv[2]) if len(sys.argv) > 2 else 1
shards = sorted((json.loads(path.read_text(encoding="utf-8")) for path in folder.rglob("shard-*.json")), key=lambda s: s["shard"])
if not shards:
    sys.exit("::error title=No fuzz report::The fuzz test stopped before it could write one.")


def percent(part, whole):
    return f"{100 * part / whole:.1f}%" if whole else "-"


def ranges(numbers):
    """1, 2, 3, 7 becomes 1-3, 7."""
    out = []
    for n in sorted(numbers):
        if out and n == out[-1][1] + 1:
            out[-1][1] = n
        else:
            out.append([n, n])
    return ", ".join(str(a) if a == b else f"{a}-{b}" for a, b in out)


def cell(text):
    """Keeps a text from breaking the table it is in."""
    return re.sub(r"[\x00-\x1f\ue000-\uf8ff]", " ", text).replace("|", "\\|").replace("`", "'").replace("<", "&lt;")


# ---- Lines ----

every = {(name, line) for shard in shards for name, lines in shard["lines"].items() for line in lines}
by_target = collections.defaultdict(set)
by_shard = []
for shard in shards:
    mine = set()
    for target, files in shard["ran"].items():
        ran = {(name, line) for name, lines in files.items() for line in lines}
        by_target[target] |= ran
        if target != "start":
            mine |= ran
    by_shard.append(mine)
reached = set().union(*by_shard)
start_only = by_target["start"] - reached

# ---- Targets ----

targets = collections.OrderedDict()
for shard in shards:
    for t in shard["targets"]:
        total = targets.setdefault(t["id"], {"name": t["name"], "cases": 0, "done": 0, "inputs": 0, "checks": 0, "seconds": 0, "bugs": {}})
        for key in ("cases", "done", "inputs", "checks", "seconds"):
            total[key] += t[key]
        for bug in t["bugs"]:
            known = total["bugs"].setdefault(bug["key"], dict(bug, times=0))
            known["times"] += bug["times"]
inputs, checks = (sum(t[key] for t in targets.values()) for key in ("inputs", "checks"))
bugs = [(t["name"], bug) for t in targets.values() for bug in t["bugs"].values()]

# ---- Situations ----

situations = collections.OrderedDict()
for shard in shards:
    for name, s in shard["situations"].items():
        total = situations.setdefault(name, (set(), set()))
        total[0].update(s["all"])
        total[1].update(s["seen"])
came_up, could = sum(len(seen) for _, seen in situations.values()), sum(len(every_one) for every_one, _ in situations.values())

# ---- The report ----

out = []
headline = f"{percent(len(reached), len(every))} of the game's code, {came_up} of {could} situations, {len(bugs)} bug{'' if len(bugs) == 1 else 's'}" if every \
    else f"{came_up} of {could} situations, {len(bugs)} bugs (lines were not counted)"
out.append(f"## Fuzzing reached {headline}\n")
out.append(f"{inputs:,} random inputs and {checks:,} checks on {len(shards)} computer{'' if len(shards) == 1 else 's'}, seed `{shards[0]['seed']}`.\n")

if bugs:
    out.append("### Bugs\n\n| Where | What | Times | Replay with `fuzz_seed` |\n| --- | --- | ---: | --- |")
    for where, bug in sorted(bugs, key=lambda b: -b[1]["times"]):
        out.append(f"| {where} | {cell(bug['text'])} | {bug['times']} | `{bug['replay']}` |")
    out.append("")

if every:
    out.append("### How much of the game it ran\n\n| Area | Lines run | Covered | Least covered files |\n| --- | ---: | ---: | --- |")
    files = collections.defaultdict(lambda: [0, 0])
    for name, line in every:
        files[name][0] += 1
        files[name][1] += (name, line) in reached
    listed = set()
    for area, folders in AREAS + [("Everything else", ("",))]:
        mine = {name: size for name, size in files.items() if name.startswith(folders) and name not in listed}
        listed |= set(mine)
        if not mine:
            continue
        size, ran = sum(s for s, _ in mine.values()), sum(r for _, r in mine.values())
        least = sorted((r / s, name, s - r) for name, (s, r) in mine.items() if r < s * .9)[:3]
        out.append(f"| {area} | {ran} of {size} | {percent(ran, size)} | {', '.join(f'{name.split(chr(47))[-1]} {share:.0%}' for share, name, _ in least) or '-'} |")
    out.append("")
    if start_only:
        out.append(f"Another {len(start_only)} lines ({percent(len(start_only), len(every))}) only run while the game starts, before any random input. They are not counted.\n")
    out.append("Unity doesn't count what runs on network threads, so the phone web server looks less covered than it is. The unit tests have the same gap.\n")
    if len(by_shard) > 1:
        # When another computer with other random input hardly finds new lines, more of the same won't either.
        so_far, steps = set(), []
        for shard, mine in zip(shards, by_shard):
            steps.append(f"computer {shard['shard']} {'+' if so_far else ''}{len(mine - so_far)}")
            so_far |= mine
        last = len(by_shard[-1] - set().union(*by_shard[:-1]))
        out.append(f"**Would running it longer help?** New lines found: {', '.join(steps)}. " + (
            "Hardly: the last one found almost nothing new, so more of the same input won't reach much more.\n" if last < len(every) * .005 else "Yes: the last one still found new lines.\n"))

out.append("### What it tried\n\n| Target | Inputs | Checks | Lines run | Only here | Time | Bugs |\n| --- | ---: | ---: | ---: | ---: | ---: | ---: |")
for key, t in targets.items():
    ran = by_target[key]
    others = set().union(*(lines for other, lines in by_target.items() if other not in (key, "start")))
    cut = f" ({t['done']} of {t['cases']} cases, out of time)" if t["done"] < t["cases"] else ""
    out.append(f"| {t['name']}{cut} | {t['inputs']:,} | {t['checks']:,} | {len(ran)} | {len(ran - others)} | {t['seconds']:.0f}s | {len(t['bugs'])} |")
out.append("")

out.append("### Situations that came up\n\n| Situation | Came up | Never came up |\n| --- | ---: | --- |")
for name, (every_one, seen) in situations.items():
    never = sorted(every_one - seen)
    out.append(f"| {name} | {len(seen)} of {len(every_one)} | {cell('; '.join(never[:8]))}{f' and {len(never) - 8} more' if len(never) > 8 else ''}{'' if never else '-'} |")
out.append("")

if every:
    out.append("<details><summary>Every file, and the lines fuzzing never ran</summary>\n\n| File | Covered | Lines never run |\n| --- | ---: | --- |")
    for name, (size, ran) in sorted(files.items(), key=lambda f: f[1][1] / f[1][0]):
        missed = ranges(line for file, line in every - reached if file == name) if ran < size else "-"
        out.append(f"| {name} | {percent(ran, size)} | {missed if len(missed) < 300 else missed[:300].rsplit(',', 1)[0] + ', ...'} |")
    out.append("\n</details>\n")

report = "\n".join(out)
(folder / "fuzz-report.md").write_text(report, encoding="utf-8")
print(report)
summary = os.environ.get("GITHUB_STEP_SUMMARY")
if summary:
    with open(summary, "a", encoding="utf-8") as to:
        to.write(report)
if len(shards) < expected:
    sys.exit(f"::error title=Missing fuzz reports::Expected {expected}, found {len(shards)}. Coverage is too low because of it.")
print(f"::notice title=Fuzzing::Reached {headline}. {inputs:,} inputs, {checks:,} checks")
