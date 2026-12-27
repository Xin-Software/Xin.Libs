#!/usr/bin/env python3
"""Check or refresh standalone copies of the Xin C# profile."""

import argparse
import re
from pathlib import Path

PROFILE = Path(__file__).resolve().parent


def advisory_rules():
    text = (PROFILE / "advisory.globalconfig").read_text()
    return re.findall(r"^dotnet_diagnostic\.(\w+)\.severity\s*=\s*warning$", text, re.MULTILINE)


def section(path, content, *, editor=False):
    start, end = ("# ", "") if editor else ("  <!-- ", " -->")
    begin = f"{start}BEGIN Xin.Libs/lint{end}\n"
    finish = f"{start}END Xin.Libs/lint{end}\n"
    text = path.read_text()
    if text.count(begin) != 1 or text.count(finish) != 1 or text.index(begin) > text.index(finish):
        raise ValueError(f"Missing or ambiguous profile markers in {path}")
    return text.split(begin)[0] + begin + content + finish + text.split(finish)[1]


def managed(root):
    editor = root / ".editorconfig"
    return (root / "scripts/lint_policy.py").is_file() or (
        editor.is_file() and "# BEGIN Xin.Libs/lint" in editor.read_text(encoding="utf-8-sig")
    )


def snapshot(root):
    solutions = list(root.glob("*.slnx"))
    if len(solutions) != 1 or not managed(root):
        raise ValueError(f"Expected one solution and a repository lint policy at {root}")
    name = solutions[0].stem
    if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", name):
        raise ValueError(f"Invalid lint product name: {name}")
    editor = (PROFILE / "csharp.ini").read_text().replace("XIN002", name.upper() + "002")
    build = (PROFILE / "standalone/build.xml.in").read_text().replace("@Name@", name)
    build = build.replace("@Advisory@", ";".join(advisory_rules()))
    versions = (PROFILE / "versions.props").read_text()
    versions = versions.removeprefix("<Project>\n").removesuffix("</Project>\n")
    files = {
        ".editorconfig": section(root / ".editorconfig", editor, editor=True),
        "Directory.Build.props": section(root / "Directory.Build.props", build),
        "Directory.Packages.props": section(root / "Directory.Packages.props", versions),
    }
    for file in ("SonarLint.xml", "stylecop.json", "advisory.globalconfig", "roslyn.globalconfig"):
        target = "lint/" + file if file.endswith(".globalconfig") else file
        files[target] = (PROFILE / file).read_text()
    files["scripts/lint.py"] = (PROFILE / "standalone/entry.py").read_text()
    files[f"lint/{name}.Lint.csproj"] = (PROFILE / "standalone/analyzer.csproj.in").read_text()
    for file in ("DynamicType.cs", "SwitchDefaults.cs", "SuppressionPolicy.cs"):
        source = (PROFILE / "rules" / file).read_text()
        files["lint/rules/" + file] = source.replace("Xin", name).replace("XIN", name.upper())
    return files


def differences(root):
    for relative, expected in snapshot(root).items():
        path = root / relative
        if not path.is_file() or path.read_text() != expected:
            yield path, expected


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("roots", nargs="+", type=Path)
    parser.add_argument("--write", action="store_true", help="Update files instead of checking")
    args = parser.parse_args()
    changed = False
    for root in args.roots:
        for path, expected in differences(root):
            print(path)
            changed = True
            if args.write:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(expected)
    return int(changed and not args.write)


if __name__ == "__main__":
    raise SystemExit(main())
