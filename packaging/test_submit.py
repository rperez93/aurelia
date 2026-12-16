"""Exercise submission without a network or publishing credentials."""
import base64
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from submit import FORK, UPSTREAM, submit, api


class Submission(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        for suffix in ("", ".installer", ".locale.en-US"):
            (self.root / ("rperez93.Aurelia" + suffix + ".yaml")).write_text(
                "# test\nPackageIdentifier: rperez93.Aurelia\nPackageVersion: 1.4.0\n")
        installer = self.root / "rperez93.Aurelia.installer.yaml"
        installer.write_text(installer.read_text() + "  InstallerUrl: https://example.org/setup.exe\n  InstallerSha256: DIGEST\n")
        self.asset = {"content": base64.b64encode(installer.read_bytes()).decode()}
        self.calls = []
        self.responses = {
            "user": {"login": "rperez93"},
            "repos/" + UPSTREAM: {"default_branch": "master"},
            "repos/" + FORK: {"parent": {"full_name": UPSTREAM}},
            "commits/master": {"commit": {"tree": {"sha": "base"}}, "sha": "previous"},
            "git/trees": {"sha": "tree"},
            "git/commits": {"sha": "commit"},
            "git/refs": {}, "pulls": {"html_url": "pr"}}

    def mock(self, path, payload=None, missing=False):
        if payload:
            self.calls.append((path, payload))
        if "pulls?" in path:
            return self.responses.get("open", [])
        if "/contents/" in path:
            if path.startswith("repos/" + FORK) and path.endswith("?ref=abc"):
                return self.asset
            return self.responses.get("published")
        if missing and "/git/ref/" in path:
            return None
        for endpoint in sorted(self.responses, key=len, reverse=True):
            if path.endswith(endpoint):
                return self.responses[endpoint]
        self.fail(path)

    def test_submission(self):
        self.assertEqual(submit("v1.4.0", self.root, self.mock), "pr")
        self.assertEqual(len(self.calls), 4)
        self.assertEqual(self.calls[0][1]["base_tree"], "base")
        entries = self.calls[0][1]["tree"]
        self.assertEqual(len(entries), 3)
        for entry in entries:
            self.assertTrue(entry["path"].startswith("manifests/r/rperez93/Aurelia/1.4.0/"))
        self.assertEqual(self.calls[-1][0], "repos/microsoft/winget-pkgs/pulls")
        self.assertEqual(self.calls[-1][1]["head"], "rperez93:aurelia-1.4.0")

    @patch("submit.time.sleep")
    def test_first_fork(self, sleep):
        self.responses["repos/" + FORK] = None
        self.responses["forks"] = {}

        def create_fork(path, payload=None, missing=False):
            response = self.mock(path, payload, missing)
            if path.endswith("/forks"):
                self.responses["repos/" + FORK] = {"size": 1, "parent": {"full_name": UPSTREAM}}
            return response

        self.assertEqual(submit("v1.4.0", self.root, create_fork), "pr")
        self.assertEqual(self.calls[0], ("repos/" + UPSTREAM + "/forks", {"default_branch_only": True}))
        self.assertEqual(len(self.calls), 5)

    def test_resume_conflict(self):
        def conflict(path, payload=None, missing=False):
            if "/git/ref/" in path:
                return {"ref": "existing"}
            if "/compare/" in path:
                return {"files": [{"filename": "unrelated-change"}]}
            return self.mock(path, payload, missing)
        with self.assertRaises(RuntimeError):
            submit("v1.4.0", self.root, conflict)
        self.assertFalse(self.calls)

    def test_duplicates(self):
        del self.responses["user"]
        self.responses["open"] = [{"html_url": "existing", "head": {"repo": {"full_name": FORK}, "sha": "abc"}}]
        self.assertEqual(submit("v1.4.0", self.root, self.mock), "existing")
        self.responses["published"] = self.asset
        self.assertEqual(submit("v1.4.0", self.root, self.mock), "Already published")
        self.assertFalse(self.calls)

    def test_different_release(self):
        self.responses["published"] = {"content": base64.b64encode(
            base64.b64decode(self.asset["content"]).replace(b"DIGEST", b"OTHER")).decode()}
        with self.assertRaisesRegex(RuntimeError, "InstallerSha256"):
            submit("v1.4.0", self.root, self.mock)
        self.assertFalse(self.calls)

    @patch.dict("os.environ", {"WINGET_TOKEN": ""})
    def test_no_anonymous_submission(self):
        with self.assertRaisesRegex(SystemExit, "WINGET_TOKEN"):
            api("user")
        with self.assertRaisesRegex(SystemExit, "WINGET_TOKEN"):
            api("repos/" + UPSTREAM + "/forks", {})

    def test_reject(self):
        for tag in ["v1.4.0-beta", "v1.4.0/../test", "v1.5.0"]:
            with self.assertRaises(ValueError):
                submit(tag, self.root, self.mock)
        self.responses["repos/" + FORK] = {}
        with self.assertRaises(RuntimeError):
            submit("v1.4.0", self.root, self.mock)
        self.assertFalse(self.calls)


if __name__ == "__main__":
    unittest.main()
