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
        logcat = (folder / "repro.txt").read_text(errors="replace")
    except FileNotFoundError:
        return None, 0, "case did not run (no output files)"
    match = re.search(r"REPRO_RESULT (\{.*\})\s*$", logcat, re.MULTILINE)
    if not match:
        return None, 0, "no REPRO_RESULT line in the app's log (the app did not finish its probe)"
    pass_lines = len(re.findall(r"PASS_STARTED number=", logcat))
    return json.loads(match.group(1)), pass_lines, None


def control_checks():
    return [
        ("passesStarted", 1, "one test pass"),
        ("firstActivityDestroyed", False, "test activity not recreated"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
        ("testWindowIsFirstActivity", True, "TestWindow still returns the first activity, which is alive"),
    ]


def bug_checks(second_pass_text):
    return [
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 2, second_pass_text),
        ("testWindowIsDestroyed", True, "BUG: TestWindow.PlatformWindow is the destroyed activity"),
        ("testWindowIsFirstActivity", True, "BUG: TestWindow still returns the first activity"),
    ]


def fix_checks():
    return [
        ("firstActivityDestroyed", True, "test activity recreated"),
        ("passesStarted", 1, "one test pass"),
        ("testWindowIsDestroyed", False, "TestWindow.PlatformWindow is alive"),
        ("testWindowIsFirstActivity", False, "TestWindow returns the recreated activity"),
    ]


CASES = {
    "control": ("upstream", "1.0", control_checks()),
    "bug": ("upstream", "1.15", bug_checks("BUG: a second test pass started")),
    "fix": ("patched", "1.15", fix_checks()),
    "control-main": ("main", "1.0", control_checks()),
    "bug-main": ("main", "1.15", bug_checks("BUG: a second test run started (the real runner throws 'already started' here)")),
    "fix-main": ("main-patched", "1.15", fix_checks()),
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
    observed_scale = float(result.get("applicationFontScale", 0))
    for field, expected, observed, description in checks:
        ok = expected == observed
        failed = failed or not ok
        lines.append(f"| {case_name} | {description} (`{field}`) | `{expected}` | `{observed}` | {'ok' if ok else 'FAIL'} |")
    scale_ok = abs(observed_scale - expected_scale) < 0.01
    failed = failed or not scale_ok
    lines.append(f"| {case_name} | application font scale after the change (`applicationFontScale`) | `{expected_scale}` | `{observed_scale}` | {'ok' if scale_ok else 'FAIL'} |")

lines += ["", "Bug shown in the bug cases; control and fix cases clean." if not failed else "**Expectations not met.**"]
print("\n".join(lines))
sys.exit(1 if failed else 0)
