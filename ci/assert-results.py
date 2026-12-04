"""Asserts every leg of one API level and prints a markdown table. Exits non-zero unless the bug leg shows the bug and the control and fix legs are clean."""
import argparse
import json
import pathlib
import re
import sys

parser = argparse.ArgumentParser()
parser.add_argument("--api", required=True)
parser.add_argument("--dir", required=True)
args = parser.parse_args()
root = pathlib.Path(args.dir)


def read_leg(leg):
    folder = root / leg
    try:
        instrument = (folder / "instrument.txt").read_text(errors="replace")
        logcat = (folder / "repro.txt").read_text(errors="replace")
    except FileNotFoundError:
        return None, 0, "leg did not run (no output files)"
    match = re.search(r"INSTRUMENTATION_RESULT: repro-result=(\{.*\})\s*$", instrument, re.MULTILINE)
    if not match:
        return None, 0, "no repro-result in the instrumentation output (the app did not finish its probe)"
    pass_lines = len(re.findall(r"PASS_STARTED number=", logcat))
    return json.loads(match.group(1)), pass_lines, None


# leg -> (runner, trigger, expectations) ; each expectation is (field, expected, description)
LEGS = {
    "control": ("upstream", "font-scale-1.0", [
        ("triggerApplied", True, "font scale set to the unchanged value"),
        ("passesStarted", 1, "one test pass"),
        ("firstActivityDestroyed", False, "test activity not recreated"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
    ]),
    "bug": ("upstream", "font-scale-1.15", [
        ("triggerApplied", True, "font scale changed"),
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 2, "BUG: a second test pass started"),
        ("testWindowIsDestroyed", True, "BUG: TestWindow.PlatformWindow is the destroyed activity"),
        ("testWindowIsFirstActivity", True, "BUG: TestWindow still returns the first activity"),
    ]),
    "fix": ("patched", "font-scale-1.15", [
        ("triggerApplied", True, "font scale changed"),
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 1, "one test pass"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
        ("testWindowIsFirstActivity", False, "TestWindow returns the recreated activity"),
    ]),
}

failed = False
lines = [f"### API {args.api}", "", "| Leg | Check | Expected | Observed | Result |", "|---|---|---|---|---|"]
for leg, (runner, trigger, expectations) in LEGS.items():
    result, pass_lines, problem = read_leg(leg)
    if problem:
        failed = True
        lines.append(f"| {leg} | app ran | probe result | {problem} | FAIL |")
        continue
    if result.get("error"):
        failed = True
        lines.append(f"| {leg} | probe error | none | `{result['error']}` | FAIL |")
        continue
    checks = [
        ("runner", runner, result.get("runner"), "runner variant"),
        ("trigger", trigger, f"font-scale-{result.get('fontScaleValue')}", "trigger"),
        *[(field, expected, result.get(field), description) for field, expected, description in expectations],
        ("logcat PASS_STARTED lines", result.get("passesStarted"), pass_lines, "logcat agrees with the app's own count"),
    ]
    expected_scale = float(trigger.rsplit("-", 1)[1])
    checks.append(("applicationFontScale", True, abs(float(result.get("applicationFontScale", 0)) - expected_scale) < 0.01, f"application font scale is {expected_scale}"))
    for field, expected, observed, description in checks:
        ok = expected == observed
        failed = failed or not ok
        lines.append(f"| {leg} | {description} (`{field}`) | `{expected}` | `{observed}` | {'ok' if ok else 'FAIL'} |")

lines += ["", "Green only when the bug leg shows the bug and the control and fix legs are clean." if not failed else "**Expectations not met.**"]
print("\n".join(lines))
sys.exit(1 if failed else 0)
