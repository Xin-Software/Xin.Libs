"""Exercise the public lint commands with independent, temporary consumers."""

from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = Path(__file__).resolve().parent


class ProfileTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def command(self, script, *args):
        return subprocess.run(
            [sys.executable, HERE / script, *args], cwd=self.root, text=True,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
        )

    def test_shared_library_uses_portable_checks(self):
        from sync import managed
        self.assertFalse(managed(HERE.parent))

    def prepare_consumer(self, root, name):
        (root / "lint/rules").mkdir(parents=True)
        (root / f"{name}.slnx").touch()
        (root / "scripts").mkdir()
        local = ["scripts/lint_policy.py", "lint/rules/ExecutionBoundary.cs",
                 "lint/rules/SuppressionExceptions.cs"]
        for file in local:
            (root / file).write_text("local policy")
        for file in ("Directory.Build.props", "Directory.Packages.props"):
            (root / file).write_text(
                "<Project>\n  <!-- BEGIN Xin.Libs/lint -->\n"
                "  <!-- END Xin.Libs/lint -->\n</Project>\n"
            )
        editor = root / ".editorconfig"
        editor.write_text("[*.cs]\n# BEGIN Xin.Libs/lint\n# END Xin.Libs/lint\nlocal = yes\n")
        result = self.command("sync.py", "--write", root)
        self.assertEqual(result.returncode, 0, result.stdout)
        return local

    def test_preflight_keeps_rejected_references_in_dependency_cycles(self):
        root = self.root
        self.prepare_consumer(root, "Sample")
        subprocess.run(["git", "init", "-q"], cwd=root, check=True)
        shutil.copytree(HERE, root / "libs/Xin.Libs/lint",
                        ignore=shutil.ignore_patterns("bin", "obj", "__pycache__"))
        (root / ".gitignore").write_text("libs/\n")
        (root / "scripts/lint_policy.py").write_text(
            'PRODUCT = "Sample"\n'
            'def reference_issue(path, tag, name):\n'
            '    if name == "../tests/B.csproj":\n'
            '        return "Forbidden test reference"\n'
            'def architecture(module, dependency):\n'
            '    return f"{module} references {dependency}"\n'
        )
        (root / "src").mkdir()
        (root / "tests").mkdir()
        project = Path("src/A.csproj")
        (root / project).write_text(
            '<Project>\n'
            '  <ProjectReference Include="..\\tests\\B.csproj" />\n'
            '  <ProjectReference Include="..\\src\\C.csproj" />\n'
            '  <NoWarn>CS1591</NoWarn>\n'
            '</Project>'
        )
        (root / "tests/B.csproj").write_text(
            '<Project><ProjectReference Include="../src/A.csproj" /></Project>'
        )
        result = self.command("run.py", root / "Sample.slnx")
        self.assertEqual(result.returncode, 1, result.stdout)
        errors = [line for line in result.stdout.splitlines() if ": error " in line]
        self.assertEqual(errors, [
            f"{project}:2:1: error ARCH001: Forbidden test reference",
            f"{project}:3:1: error ARCH001: A references C",
            f"{project}:4:1: error QUALITY001: Remove the local NoWarn override. Use the shared profile.",
            f"{project}:1:1: error ARCH002: Remove dependency cycle A -> B -> A.",
        ])

    def test_sync_preserves_local_settings_and_detects_drift(self):
        for name in ("Sample", "Example"):
            root = self.root / name
            local = self.prepare_consumer(root, name)
            editor = root / ".editorconfig"
            self.assertIn(name.upper() + "002", editor.read_text())
            self.assertTrue(editor.read_text().endswith("local = yes\n"))
            self.assertEqual(self.command("sync.py", root).returncode, 0)
            (root / "scripts/lint.py").write_text('print("Full repository lint")')
            result = self.command("run.py", root / f"lint/{name}.Lint.csproj")
            self.assertEqual(result.returncode, 1, result.stdout)
            self.assertIn("Profile drift", result.stdout)
            self.assertNotIn("Full repository lint", result.stdout)
            self.assertEqual(self.command("sync.py", "--write", root).returncode, 0)
            for managed in ("scripts/lint.py", f"lint/{name}.Lint.csproj"):
                (root / managed).unlink()
                result = self.command("sync.py", root)
                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn(managed, result.stdout)
                self.assertEqual(self.command("sync.py", "--write", root).returncode, 0)
                self.assertTrue((root / managed).is_file())
            for file in local:
                self.assertEqual((root / file).read_text(), "local policy")
            (root / "SonarLint.xml").write_text("changed")
            result = self.command("sync.py", root)
            self.assertEqual(result.returncode, 1)
            self.assertIn("SonarLint.xml", result.stdout)
            self.assertEqual((root / "SonarLint.xml").read_text(), "changed")

    def test_advisory_alone_passes_on_dotnet_10(self):
        # A pinned runner and a target can each be nested in a different consumer.
        runner = self.root / "host/libs/Xin.Libs/lint"
        shutil.copytree(HERE, runner, ignore=shutil.ignore_patterns("bin", "obj", "__pycache__"))
        for file in ("Directory.Build.props", "Directory.Packages.props", "Directory.Build.targets"):
            (self.root / "host" / file).write_text("<Project><InvalidImport /></Project>")
        (self.root / "scripts").mkdir()
        (self.root / "scripts/lint_policy.py").touch()
        self.root = self.root / "nested"
        self.root.mkdir()
        subprocess.run(["git", "init", "-q", "--separate-git-dir", self.root.parent / "gitdir",
                        self.root], check=True)
        (self.root / "global.json").write_text(
            '{"sdk":{"version":"10.0.100","rollForward":"latestFeature"}}'
        )
        project = self.root / "Probe.csproj"
        project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                           '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
        (self.root / "Probe.cs").write_text(
            "namespace Probe;\n\ninternal class Example\n{\n"
            "    internal int Many(\n"
            "        int a,\n        int b,\n        int c,\n        int d,\n"
            "        int e,\n        int f,\n        int g,\n        int h) => a + b + c + d + e + f + g + h;\n"
            "}\n"
        )
        result = self.command(runner / "run.py", project)
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assertIn("warning S107", result.stdout)

    def test_portable_diagnostics(self):
        (self.root / ".editorconfig").write_text(
            "root = true\n[*.cs]\ndotnet_diagnostic.IDE0010.severity = none\n"
        )
        project = self.root / "Probe.csproj"
        project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                           '<RunAnalyzers>false</RunAnalyzers>'
                           '<RunAnalyzersDuringBuild>false</RunAnalyzersDuringBuild>'
                           '<TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
        (self.root / "Probe.cs").write_text(
            "namespace Probe;\n\ninternal class Example\n{\n"
            "// " + "x" * 100 + "\n"
            "#if !DEBUG\n#pragma warning disable CS1591\n#endif\n"
            "    internal dynamic Value => 1;\n"
            "    internal bool Check(bool value) => value == true;\n"
            "    internal void Run() { Check(true); Check(false); }\n"
            "    internal void Many(int a, int b, int c, int d, int e, int f, int g, int h) {}\n"
            "}\n"
        )
        result = self.command("run.py", project)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("overrides shared diagnostic IDE0010", result.stdout, result.stdout)
        for diagnostic in ("error XIN001", "error XIN002", "error QUALITY003",
                           "error S1125", "error SA1107", "warning S107"):
            self.assertIn(diagnostic, result.stdout, result.stdout)
        self.assertNotIn("SA1633", result.stdout)
        self.assertFalse((self.root / "bin").exists())


if __name__ == "__main__":
    unittest.main()
