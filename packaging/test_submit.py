"""Exercise submission without a network or publishing credentials."""
import tempfile
import unittest
from pathlib import Path
from submit import FORK, UPSTREAM, submit


class Submission(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        for suffix in ("", ".installer", ".locale.en-US"):
            (self.root / ("rperez93.Aurelia" + suffix + ".yaml")).write_text(
                "# test\nPackageIdentifier: rperez93.Aurelia\nPackageVersion: 1.4.0\n")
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

    def test_duplicates(self):
        self.responses["open"] = [{"html_url": "existing"}]
        self.assertEqual(submit("v1.4.0", self.root, self.mock), "existing")
        self.responses["published"] = [{}]
        self.assertEqual(submit("v1.4.0", self.root, self.mock), "Already published")
        self.assertFalse(self.calls)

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
