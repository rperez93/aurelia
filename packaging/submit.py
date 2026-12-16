"""Submit just one validated Aurelia manifest directory. No local Git checkout of winget-pkgs."""
import json
import os
from pathlib import Path
import re
import sys
import time
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

UPSTREAM = "microsoft/winget-pkgs"
OWNER = "rperez93"
FORK = OWNER + "/winget-pkgs"
PACKAGE = OWNER + ".Aurelia"


def api(path, payload=None, missing=False):
    headers = {"Authorization": "Bearer " + os.environ["WINGET_TOKEN"],
               "Accept": "application/vnd.github+json", "User-Agent": "Aurelia-WinGet"}
    data = None if payload is None else json.dumps(payload).encode()
    try:
        with urlopen(Request("https://api.github.com/" + path, data, headers), timeout=45) as response:
            return json.load(response)
    except HTTPError as exc:
        if missing and exc.code == 404:
            return None
        raise RuntimeError(f"GitHub HTTP {exc.code} for {path}") from None


def read_manifests(tag, root):
    if not re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+", tag):
        raise ValueError("Expected stable vX.Y.Z")
    version = tag[1:]
    folder = f"manifests/r/{OWNER}/Aurelia/{version}"
    files = {}
    for suffix in ("", ".installer", ".locale.en-US"):
        name = PACKAGE + suffix + ".yaml"
        body = (root / name).read_text(encoding="utf-8")
        if f"\nPackageIdentifier: {PACKAGE}\nPackageVersion: {version}\n" not in body:
            raise ValueError("Unexpected manifest identity")
        files[f"{folder}/{name}"] = body
    return version, folder, files


def submit(tag, root, request=api):
    version, folder, files = read_manifests(tag, root)
    branch = f"aurelia-{version}"
    upstream = "repos/" + UPSTREAM
    fork = "repos/" + FORK
    if request("user")["login"].lower() != OWNER:
        raise RuntimeError("Use the rperez93 publishing account")
    if request(f"{upstream}/contents/{folder}", missing=True) is not None:
        return "Already published"
    query = urlencode(dict(state="open", head=OWNER + ":" + branch))
    existing = request(f"{upstream}/pulls?{query}")
    if existing:
        return existing[0]["html_url"]
    info = request(fork, missing=True)
    if info is None:
        request(upstream + "/forks", {"default_branch_only": True})
        for _ in range(30):
            time.sleep(4)
            info = request(fork, missing=True)
            if info and info.get("size"):
                break
    if not info or info.get("parent", {}).get("full_name") != UPSTREAM:
        raise RuntimeError("Expected a fork of microsoft/winget-pkgs")
    base = request(upstream)["default_branch"]
    parent = request(upstream + "/commits/" + base)
    title = f"New version: {PACKAGE} version {version}"
    ref = request(f"{fork}/git/ref/heads/{branch}", missing=True)
    if ref is None:
        entries = [dict(path=k, mode="100644", type="blob", content=v) for k, v in files.items()]
        tree = request(fork + "/git/trees", dict(base_tree=parent["commit"]["tree"]["sha"], tree=entries))
        commit = request(fork + "/git/commits", dict(message=title, tree=tree["sha"], parents=[parent["sha"]]))
        request(fork + "/git/refs", dict(ref="refs/heads/" + branch, sha=commit["sha"]))
    else:
        # Resume a failed run only if this branch has exactly our expected changes.
        diff = request(f"{upstream}/compare/{base}...{OWNER}:{branch}")
        if {f["filename"] for f in diff["files"]} != set(files):
            raise RuntimeError("Unexpected existing branch changes")
        import base64
        for name, body in files.items():
            content = request(f"{fork}/contents/{name}?ref={branch}")["content"]
            if base64.b64decode(content).decode() != body:
                raise RuntimeError("Existing branch differs from validated manifests")
    pr = request(upstream + "/pulls", dict(title=title, head=OWNER + ":" + branch, base=base,
        body=f"Release [Aurelia {tag}](https://github.com/rperez93/aurelia/releases/tag/{tag}). "
             "Per-user x64 installer. Manifest validated with WinGet."))
    return pr["html_url"]


if __name__ == "__main__":
    if sys.argv[1:] == ["--check"]:
        version, folder, files = read_manifests(os.environ["TAG"], Path("validated"))
        print(f"Verified {len(files)} files for {folder}")
        sys.exit(0)
    if not os.getenv("WINGET_TOKEN"):
        raise SystemExit("Set the WINGET_TOKEN Actions secret and rerun this job.")
    print(submit(os.environ["TAG"], Path("validated")))
