import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).with_name("audit_packages.py")
PARAMETERS = "--vulnerable --include-transitive"


class AuditPackagesTests(unittest.TestCase):
    def run_audit(self, report=None, write=True):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "report.json"
            if write:
                path.write_text(json.dumps(report) if not isinstance(report, str) else report)
            env = os.environ.copy()
            env.pop("GITHUB_STEP_SUMMARY", None)
            return subprocess.run(
                [sys.executable, str(SCRIPT), "--vulnerable", str(path),
                 "--fail-on", "moderate"],
                capture_output=True, text=True, env=env,
            ).returncode

    def test_invalid_inputs_exit_2(self):
        for report in (None, "", "{", {"version": 1, "parameters": "wrong", "projects": [{"path": "Test.csproj"}]},
                       {"version": 1, "parameters": PARAMETERS, "projects": []}):
            with self.subTest(report=report):
                self.assertEqual(self.run_audit(report, write=report is not None), 2)

    def test_valid_empty_report_exits_0(self):
        report = {"version": 1, "parameters": PARAMETERS, "projects": [
            {"path": "Test.csproj", "frameworks": []}
        ]}
        self.assertEqual(self.run_audit(report), 0)

    def test_moderate_transitive_advisory_exits_1(self):
        report = {"version": 1, "parameters": PARAMETERS, "projects": [{
            "path": "Test.csproj", "frameworks": [{
                "transitivePackages": [{"id": "Pkg", "resolvedVersion": "1.0",
                                        "vulnerabilities": [{"severity": "moderate"}]}]
            }]
        }]}
        self.assertEqual(self.run_audit(report), 1)


if __name__ == "__main__":
    unittest.main()
