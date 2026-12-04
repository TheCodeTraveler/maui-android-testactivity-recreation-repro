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


def read_case(case_name):
    folder = root / case_name
    try:
        instrument = (folder / "instrument.txt").read_text(errors="replace")
        logcat = (folder / "repro.txt").read_text(errors="replace")
    except FileNotFoundError:
        return None, 0, "case did not run (no output files)"
    match = re.search(r"INSTRUMENTATION_RESULT: repro-result=(\{.*\})\s*$", instrument, re.MULTILINE)
    if not match:
        return None, 0, "no repro-result in the instrumentation output (the app did not finish its probe)"
    pass_lines = len(re.findall(r"PASS_STARTED number=", logcat))
    return json.loads(match.group(1)), pass_lines, None


CASES = {
    "control": ("upstream", "1.0", [
        ("triggerApplied", True, "font scale set to the unchanged value"),
        ("passesStarted", 1, "one test pass"),
        ("firstActivityDestroyed", False, "test activity not recreated"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
        ("testWindowIsFirstActivity", True, "TestWindow still returns the first activity, which is alive"),
    ]),
    "bug": ("upstream", "1.15", [
        ("triggerApplied", True, "font scale changed"),
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 2, "BUG: a second test pass started"),
        ("testWindowIsDestroyed", True, "BUG: TestWindow.PlatformWindow is the destroyed activity"),
        ("testWindowIsFirstActivity", True, "BUG: TestWindow still returns the first activity"),
    ]),
    "fix": ("patched", "1.15", [
        ("triggerApplied", True, "font scale changed"),
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 1, "one test pass"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
        ("testWindowIsFirstActivity", False, "TestWindow returns the recreated activity"),
    ]),
}

failed = False
lines = [f"### API {args.api}", "", "| Case | Check | Expected | Observed | Result |", "|---|---|---|---|---|"]
for case_name, (runner, scale, expectations) in CASES.items():
    result, pass_lines, problem = read_case(case_name)
    if problem:
        failed = True
        lines.append(f"| {case_name} | app ran | probe result | {problem} | FAIL |")
        continue
    if result.get("error"):
        failed = True
        lines.append(f"| {case_name} | probe error | none | `{result['error']}` | FAIL |")
        continue
    checks = [
        ("runner", runner, result.get("runner"), "runner variant"),
        ("fontScaleValue", scale, result.get("fontScaleValue"), "font scale set"),
        *[(field, expected, result.get(field), description) for field, expected, description in expectations],
        ("logcat PASS_STARTED lines", result.get("passesStarted"), pass_lines, "logcat agrees with the app's own count"),
    ]
    expected_scale = float(scale)
    checks.append(("applicationFontScale", True, abs(float(result.get("applicationFontScale", 0)) - expected_scale) < 0.01, f"application font scale is {expected_scale}"))
    for field, expected, observed, description in checks:
        ok = expected == observed
        failed = failed or not ok
        lines.append(f"| {case_name} | {description} (`{field}`) | `{expected}` | `{observed}` | {'ok' if ok else 'FAIL'} |")

lines += ["", "Bug shown in the bug case; control and fix cases clean." if not failed else "**Expectations not met.**"]
print("\n".join(lines))
sys.exit(1 if failed else 0)
