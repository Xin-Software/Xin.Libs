# Shared C# lint profile

Use Python 3.10 or later and the target repository's .NET 10 or 11 SDK.
Run the shared checks on trusted projects. Builds can execute repository scripts.

```sh
python3 lint/run.py ../Example/Example.slnx
python3 lint/test_profile.py
```

## Portable checks

The runner builds analyzers with the target SDK and uses temporary build outputs.
It checks XML documentation, selected SDK, StyleCop and Sonar rules, dynamic typing,
warning suppressions, generated-code markers, line length and whitespace.
It permits partial switch statements when all named cases are present.
S104, S107, S134 and S138 report measurements. Other warnings fail the lint build.
The runner reports explicit EditorConfig entries that lower a selected diagnostic below warning.
Portable checks skip architecture, exact package pins and application tests.

## Repositories with a pinned profile

The consumer pins this repository at `libs/Xin.Libs`. Its `scripts/lint.py` runs the
pinned pipeline and checks generated files for drift. The pipeline checks all tracked
and non-ignored C# projects, compiler inputs, dependency cycles, local overrides,
package pins and version consistency. It runs the consumer's quality and application tests.

Run these commands from the consuming repository.

```sh
git submodule update --init libs/Xin.Libs
python3 scripts/lint.py
```

To upgrade, check out the desired Xin.Libs commit in the submodule and refresh the build files.

```sh
python3 libs/Xin.Libs/lint/sync.py --write .
python3 scripts/lint.py
```

Commit the submodule pointer and generated changes together. Without `--write`,
the sync command lists stale files and exits unsuccessfully on drift.

The sync command uses the single root solution name for diagnostic IDs and MSBuild properties.
It updates marked sections in `.editorconfig`, `Directory.Build.props` and `Directory.Packages.props`.
It generates the entry script, analyzer project, global configs, Sonar and StyleCop settings,
and the DynamicType, SwitchDefaults and SuppressionPolicy analyzers.

Consumers own their dependency rules in `scripts/lint_policy.py` and their C# execution
rules and suppression exceptions in `lint/rules/`. Keep their diagnostics outside managed sections.
The portable analyzer permits no suppression exceptions.
