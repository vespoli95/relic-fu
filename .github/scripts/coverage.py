"""Checks that the unit tests run enough of the game's code and merges shard JUnit XML reports. Used by _verify-and-build.yml.

python3 coverage.py <report folder> <lowest percentage> [expected reports]
"""
import collections
import os
import pathlib
import sys
import xml.etree.ElementTree as ET

folder, goal = pathlib.Path(sys.argv[1]), float(sys.argv[2])
expected = int(sys.argv[3]) if len(sys.argv) > 3 else 1

failure_lines = []
for log_path in sorted(folder.rglob("unit-tests-shard-*.txt")):
    text = log_path.read_text(encoding="utf-8", errors="replace").splitlines()
    if any(line.startswith("FAIL ") for line in text):
        failure_lines.append(f"--- {log_path.name} ---")
        failure_lines.extend(text)
if failure_lines:
    print("::group::Failed unit tests")
    for line in failure_lines:
        print(line)
    print("::endgroup::")

junit_summary = None
junit_files = sorted(folder.rglob("junit-shard-*.xml"))
if junit_files:
    merged = ET.Element("testsuites", {"name": "RelicRumble.UnitTests"})
    total_tests = 0
    total_failures = 0
    total_time = 0.0
    failed_cases = []
    timings = []
    for path in junit_files:
        root = ET.parse(path).getroot()
        suites = list(root.findall("testsuite")) if root.tag == "testsuites" else [root]
        for suite in suites:
            merged.append(suite)
            for tc in suite.findall("testcase"):
                total_tests += 1
                duration = float(tc.get("time", "0") or 0)
                total_time += duration
                cls = tc.get("classname", "")
                name = tc.get("name", "")
                label = f"{cls}.{name}" if cls else name
                timings.append((duration, label))
                failure = tc.find("failure")
                if failure is not None:
                    total_failures += 1
                    failed_cases.append((label, failure.get("message", "Failed")))
    merged.set("tests", str(total_tests))
    merged.set("failures", str(total_failures))
    merged.set("time", f"{total_time:.3f}")
    folder.mkdir(parents=True, exist_ok=True)
    ET.ElementTree(merged).write(folder / "junit-merged.xml", encoding="utf-8", xml_declaration=True)
    timings.sort(reverse=True)
    junit_summary = (total_tests - total_failures, total_failures, total_time, len(junit_files), failed_cases, timings[:10])

summary = os.environ.get("GITHUB_STEP_SUMMARY")
if summary and junit_summary:
    passed, failed, elapsed, shard_count, failed_cases, slowest = junit_summary
    with open(summary, "a", encoding="utf-8") as out:
        out.write(f"## Unit test results\n\n{passed} passed, {failed} failed in {elapsed:.1f}s (across {shard_count} shard{'s' if shard_count != 1 else ''}).\n\n")
        if failed_cases:
            out.write("### Failed tests\n\n")
            for label, message in failed_cases:
                out.write(f"- `{label}`: {message}\n")
            out.write("\n")
        if slowest:
            out.write("<details><summary>Top 10 slowest tests</summary>\n\n| Test | Time |\n| --- | ---: |\n")
            for duration, label in slowest:
                out.write(f"| `{label}` | {duration:.1f}s |\n")
            out.write("\n</details>\n\n")

reports = sorted(folder.rglob("Cobertura.xml"))
if not reports:
    sys.exit("::error title=No coverage report::The unit tests stopped before Unity could write one.")
if len(reports) < expected:
    sys.exit(f"::error title=Missing coverage reports::Expected {expected} coverage reports, found {len(reports)}.")

# One file can hold several classes, a line can be listed under more than one of them, and shards run separately.
files = collections.defaultdict(dict)
for report in reports:
    for part in ET.parse(report).iter("class"):
        lines = files[part.get("filename").replace("\\", "/").split("Assets/Scripts/")[-1]]
        for line in part.iter("line"):
            number = int(line.get("number"))
            lines[number] = max(lines.get(number, 0), int(line.get("hits")))


def ranges(numbers):
    """1, 2, 3, 7 becomes 1-3, 7."""
    out = []
    for n in sorted(numbers):
        if out and n == out[-1][1] + 1:
            out[-1][1] = n
        else:
            out.append([n, n])
    return ", ".join(str(a) if a == b else f"{a}-{b}" for a, b in out)


rows, ran, total = [], 0, 0
for name, lines in files.items():
    missed = [n for n, hits in lines.items() if hits == 0]
    rows.append((len(missed), name, len(lines), missed))
    ran += len(lines) - len(missed)
    total += len(lines)
if total == 0:
    sys.exit("::error title=Empty coverage report::It lists none of the game's code.")
rows.sort(reverse=True)
percent = 100 * ran / total

print("::group::Lines that no unit test runs")
for count, name, size, missed in rows:
    if count:
        print(f"{100 * (size - count) / size:5.1f}%  {name}: {ranges(missed)}")
print("::endgroup::")

if summary:
    shard_note = f" (merged from {len(reports)} shards)" if len(reports) > 1 else ""
    with open(summary, "a", encoding="utf-8") as out:
        out.write(f"## Unit tests run {percent:.1f}% of the game's code\n\n{ran} of {total} lines{shard_note}. At least {goal:g}% is required.\n\n")
        out.write("| File | Covered | Lines missed |\n| --- | ---: | ---: |\n")
        for count, name, size, _ in rows:
            out.write(f"| {name} | {100 * (size - count) / size:.1f}% | {count} |\n")

result = f"{percent:.1f}% of {total} lines"
# Compare before rounding, so 89.96% doesn't pass as 90.0%.
if percent < goal:
    sys.exit(f"::error title=Unit test coverage is too low::{result}, but {goal:g}% is required. The lines without a test are listed above.")
print(f"::notice title=Unit test coverage::{result}")
