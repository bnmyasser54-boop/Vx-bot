#!/usr/bin/env python3
"""Generate manifest.json + delta package for VxBot automatic updates.

Walks the Build/ folder, hashes every shipped file, compares against the
previous release's manifest (fetched from the GitHub API) and creates a
delta ZIP containing only the changed files. The updater inside the bot
downloads this small package instead of the full portable ZIP.

Usage:
    python scripts/generate_manifest.py --repo OWNER/REPO [--version X.Y.Z]

Environment:
    GITHUB_TOKEN  Optional token used to fetch the previous manifest.
"""

import argparse
import hashlib
import json
import os
import re
import sys
import urllib.request
import zipfile

BUILD_DIR = "Build"
MANIFEST_NAME = "manifest.json"
DELTA_PREFIX = "VxBot-Delta-"
# Runtime user data must never be shipped or updated.
EXCLUDE_DIRS = {"User"}


def sha256_of(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def collect_files(build_dir):
    files = []
    for root, dirs, names in os.walk(build_dir):
        dirs[:] = [d for d in dirs if d not in EXCLUDE_DIRS]
        for name in names:
            full = os.path.join(root, name)
            rel = os.path.relpath(full, build_dir).replace(os.sep, "/")
            files.append(
                {
                    "path": rel,
                    "sha256": sha256_of(full),
                    "size": os.path.getsize(full),
                }
            )
    return sorted(files, key=lambda f: f["path"])


def get_version_from_csproj():
    csproj = os.path.join("Application", "OasisBot", "OasisBot.csproj")
    with open(csproj, "r", encoding="utf-8") as f:
        content = f.read()
    match = re.search(r"<InformationalVersion>(.*?)</InformationalVersion>", content)
    if not match:
        match = re.search(r"<AssemblyVersion>(.*?)</AssemblyVersion>", content)
    return match.group(1).strip() if match else "0.0.0"


def fetch_previous_manifest(repo, token):
    """Download manifest.json from the latest existing release, if any."""
    url = f"https://api.github.com/repos/{repo}/releases?per_page=1"
    req = urllib.request.Request(
        url,
        headers={
            "User-Agent": "VxBot-CI",
            "Accept": "application/vnd.github+json",
        },
    )
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
            releases = json.loads(resp.read().decode("utf-8"))
        if not releases:
            return None
        for asset in releases[0].get("assets", []):
            if asset.get("name") == MANIFEST_NAME:
                with urllib.request.urlopen(
                    asset["browser_download_url"], timeout=60
                ) as resp:
                    return json.loads(resp.read().decode("utf-8"))
    except Exception as exc:  # noqa: BLE001 - CI must not fail because of this
        print(f"Warning: could not fetch previous manifest: {exc}", file=sys.stderr)
    return None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo", required=True, help="GitHub repo as OWNER/REPO")
    parser.add_argument("--version", default=None, help="Release version (default: from csproj)")
    args = parser.parse_args()

    version = args.version or get_version_from_csproj()
    files = collect_files(BUILD_DIR)

    prev = fetch_previous_manifest(args.repo, os.environ.get("GITHUB_TOKEN"))
    prev_map = {f["path"]: f["sha256"] for f in prev["files"]} if prev else {}
    new_map = {f["path"]: f["sha256"] for f in files}

    changed = [f for f in files if prev_map.get(f["path"]) != f["sha256"]]
    deleted = sorted(p for p in prev_map if p not in new_map)

    manifest = {"version": version, "files": files, "deleted": deleted}
    with open(MANIFEST_NAME, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    delta_name = f"{DELTA_PREFIX}{version}.zip"
    with zipfile.ZipFile(delta_name, "w", zipfile.ZIP_DEFLATED) as z:
        for f in changed:
            z.write(os.path.join(BUILD_DIR, f["path"]), f["path"])

    total = sum(f["size"] for f in files)
    delta_size = os.path.getsize(delta_name)
    print(f"Version : {version}")
    print(f"Files   : {len(files)} ({total} bytes total)")
    print(f"Changed : {len(changed)} files, delta ZIP: {delta_size} bytes")
    print(f"Deleted : {len(deleted)} files")
    print(f"Wrote   : {MANIFEST_NAME}, {delta_name}")


if __name__ == "__main__":
    main()
