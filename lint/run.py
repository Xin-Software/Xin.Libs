#!/usr/bin/env python3
"""Run the shared analyzers against an SDK-style C# solution or project."""

import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

from sync import PROFILE, advisory_rules, managed
from width import line_width


def check_inputs(temp, config):
    reports = list(temp.glob("*.inputs"))
    if not reports:
        print("No C# lint compilation detected.", file=sys.stderr)
        return False
    required = set(re.findall(r"^dotnet_diagnostic\.(\w+)\.severity = (?:warning|error)$",
                              config, re.MULTILINE))
    files = {Path(line) for report in reports
             for line in report.read_text(encoding="utf-8-sig").splitlines()}
    valid = True
    for path in sorted(files):
        if path.suffix == ".cs" and not path.is_relative_to(temp):
            for issue in line_width(path):
                print(issue, file=sys.stderr)
                valid = False
        if path.name != ".editorconfig":
            continue
        for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
            setting = re.fullmatch(r"\s*dotnet_diagnostic\.(\w+)\.severity\s*=\s*(\w+)\s*", line, re.I)
            if setting and setting[1].upper() in required and setting[2].lower() not in {"warning", "error"}:
                print(f"{path}:{number} overrides shared diagnostic {setting[1]}", file=sys.stderr)
                valid = False
    return valid


def run(target, temp):
    for file in ("portable.targets", "SonarLint.xml", "stylecop.json"):
        shutil.copy(PROFILE / file, temp)
    config = (PROFILE / "roslyn.globalconfig").read_text()
    config += (PROFILE / "advisory.globalconfig").read_text().removeprefix("is_global = true")
    config += "\n" + (PROFILE / "csharp.ini").read_text()
    (temp / "profile.globalconfig").write_text(config)

    # Resolve Roslyn against the consumer's SDK. Keep analyzer packages out of its lock files.
    tools = subprocess.run(
        ["dotnet", "build", PROFILE / "Xin.Lint.csproj", "-o", temp / "tools",
         "-p:ImportDirectoryBuildProps=false", "-p:ImportDirectoryBuildTargets=false",
         "-p:ImportDirectoryPackagesProps=false",
         "--artifacts-path", temp / "analyzer-build", "-v:q"],
        cwd=target.parent,
    )
    if tools.returncode:
        return tools.returncode
    build = subprocess.run(
        ["dotnet", "build", target, "--artifacts-path", temp / "build",
         f"-p:CustomAfterMicrosoftCommonTargets={temp / 'portable.targets'}",
         "-p:RunAnalyzers=true", "-p:RunAnalyzersDuringBuild=true",
         "-p:EnforceCodeStyleInBuild=true", "-p:GenerateDocumentationFile=true",
         "-p:TreatWarningsAsErrors=true", "-p:WarningsNotAsErrors=" + "%3B".join(advisory_rules()),
         "-clp:NoSummary", "--tl:off"],
        cwd=target.parent,
    )
    valid = check_inputs(temp, config)
    if build.returncode or not valid:
        return 1
    return subprocess.run(
        ["dotnet", "format", "whitespace", target, "--no-restore", "--verify-no-changes"],
        cwd=target.parent,
        env={**os.environ, "ArtifactsPath": str(temp / "build"), "UseArtifactsOutput": "true",
             "CustomAfterMicrosoftCommonTargets": str(temp / "portable.targets")},
    ).returncode


def lint(target):
    for root in target.parents:
        if not managed(root):
            if (root / ".git").exists():
                break
            continue
        entry = root / "scripts/lint.py"
        if not entry.is_file() or entry.read_text() != (PROFILE / "standalone/entry.py").read_text():
            print(f"Profile drift in {entry}. Check the pinned lint version.", file=sys.stderr)
            return 1
        return subprocess.run([sys.executable, "scripts/lint.py"], cwd=root).returncode
    with tempfile.TemporaryDirectory() as directory:
        return run(target, Path(directory))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("targets", type=Path, nargs="+")
    args = parser.parse_args()
    failed = []
    for target in args.targets:
        if target.suffix not in {".sln", ".slnx", ".csproj"} or not target.is_file():
            parser.error(f"Expected an existing solution or project file, got {target}")
        print(f"Checking {target}", flush=True)
        if lint(target.resolve()):
            failed.append(str(target))
    if failed:
        print("Lint failed for " + ", ".join(failed), file=sys.stderr)
    return int(bool(failed))


if __name__ == "__main__":
    raise SystemExit(main())
