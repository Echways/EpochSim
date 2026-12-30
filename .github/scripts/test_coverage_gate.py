import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).with_name("coverage_gate.py")


class CoverageGateTests(unittest.TestCase):
    def run_gate(self, directory: Path, *args: str) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(SCRIPT), str(directory), *args],
            env={k: v for k, v in os.environ.items() if k not in ("GITHUB_STEP_SUMMARY", "GITHUB_OUTPUT")},
            capture_output=True,
            text=True,
            check=False,
        )

    def test_deduplicates_lines_and_uses_max_branch_coverage(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            (directory / "a.cobertura.xml").write_text(
                """<coverage><sources><source>/src</source></sources><packages><package name="Assembly">
                  <classes><class name="C" filename="C.cs">
                    <methods><method><lines><line number="4" hits="1"/></lines></method></methods>
                    <lines>
                    <line number="1" hits="0" branch="True"
                          condition-coverage="0% (0/2)" />
                    <line number="2" hits="1" branch="True"
                          condition-coverage="50% (1/2)" />
                    <line number="3" hits="0" />
                  </lines></class></classes>
                </package></packages></coverage>""",
                encoding="utf-8",
            )
            (directory / "b.cobertura.xml").write_text(
                """<coverage><packages><package name="Assembly">
                  <classes><class name="C" filename="/src/C.cs"><lines>
                    <line number="1" hits="1" branch="True"
                          condition-coverage="50% (1/2)" />
                    <line number="2" hits="1" branch="True"
                          condition-coverage="100% (2/2)" />
                  </lines></class></classes>
                </package></packages></coverage>""",
                encoding="utf-8",
            )

            result = self.run_gate(directory, "--min-line", "66.7", "--min-branch", "75")

        self.assertEqual(result.returncode, 1)
        self.assertIn("lines (2/3)", result.stdout)
        self.assertIn("branches (3/4)", result.stdout)
        self.assertIn("| `Assembly` | 66.7% <sub>2/3</sub> | 75.0% <sub>3/4</sub> |", result.stdout)

    def test_passes_at_threshold_and_preserves_report_totals(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            directory = Path(temp)
            (directory / "report.cobertura.xml").write_text(
                """<coverage><packages><package name="Assembly">
                  <classes><class><lines>
                    <line number="1" hits="1" branch="True"
                          condition-coverage="50% (1/2)" />
                    <line number="2" hits="1" branch="True"
                          condition-coverage="100% (2/2)" />
                  </lines></class></classes>
                </package></packages></coverage>""",
                encoding="utf-8",
            )

            result = self.run_gate(directory, "--min-line", "100", "--min-branch", "75")

        self.assertEqual(result.returncode, 0)
        self.assertIn("passed", result.stdout)
        self.assertIn("lines (2/2)", result.stdout)
        self.assertIn("branches (3/4)", result.stdout)


if __name__ == "__main__":
    unittest.main()
