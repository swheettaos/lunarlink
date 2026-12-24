#!/bin/bash
# Publish the modules that changed to the module channel: the rolling prerelease "modules", which the in-game updater
# reads (F9's UPDATES tab, /update). Runs in CI after ./build.sh (.github/workflows/build.yml), or by hand. Needs gh,
# signed in with write access.
#
# A module changed when its source fingerprint (manifest.json, written by build.sh) differs from the one published,
# or when the core it's built against changed (modules use the core's internals). Its DLL is uploaded first, then
# modules.json, which lists every module with its fingerprint, SHA-256, size, build time, commit and that commit's
# subject, and the core fingerprint they all need:
#   {"coreHash": "...", "game": "1.1.2", "modules": {"LunarLink.Api": {"version", "sourceHash", "sha256", "size", "built", "commit", "note", "url"}}}
# "game" (only when tools/needs-game names a version) is the oldest Moon Sweepers they run on.
# Each module's version is the one build.sh gave it (manifest.json's moduleVersions; CI passes it the channel's list).
# FORCE="LunarLink.Api LunarLink.Perf" (or "all") publishes those again although their source didn't change (CI: run
# the build workflow by hand with "force"), say to give a module built before versions its number.
# A download caught between the two fails its SHA-256 check and is simply offered again.
set -e
cd "$(dirname "$0")/.."
REPO="${GITHUB_REPOSITORY:-swheettaos/lunarlink}"; TAG=modules
OUT=src/LunarLink/bin/Release/net6.0
[ -f "$OUT/manifest.json" ] || { echo "build first: ./build.sh"; exit 1; }
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT

if ! gh release view "$TAG" -R "$REPO" >/dev/null 2>&1; then
    gh release create "$TAG" -R "$REPO" --prerelease --target main --title "Module builds" --notes "LunarLink's modules as \
built from main: the in-game updater (F9, UPDATES) offers the ones that changed and reloads them in place. Each needs \
the core named in modules.json; a module built for a newer core waits for the next LunarLink release. Not for \
installing by hand: use the latest release."
fi
gh release download "$TAG" -R "$REPO" -p modules.json -D "$WORK" 2>/dev/null || echo '{"coreHash": null, "modules": {}}' > "$WORK/modules.json"

# which modules to upload, and the new modules.json
NEEDS=$(grep -v '^#' tools/needs-game | tr -d '[:space:]')   # the oldest game these builds run on
python3 - "$OUT/manifest.json" "$WORK/modules.json" "$WORK" "$REPO" "$TAG" "$NEEDS" <<'EOF'
import hashlib, json, os, subprocess, sys, time
manifest, published, work, repo, tag, needs = sys.argv[1:]
force = os.environ.get("FORCE", "").split()
m = json.load(open(manifest)); old = json.load(open(published))
core_changed = old.get("coreHash") != m["coreHash"]
feed = {"coreHash": m["coreHash"], "modules": {}}
if needs: feed["game"] = needs              # the updater won't install these on an older game
upload = []
for name, src in m["modules"].items():
    prev = old.get("modules", {}).get(name)
    version = m.get("moduleVersions", {}).get(name)
    # unchanged, unless forced or its version moved on (a new release renumbers every module: its DLL carries the number)
    if prev and prev.get("sourceHash") == src and not core_changed and "all" not in force and name not in force and (prev.get("version") == version or not version):
        feed["modules"][name] = dict(prev, version=prev.get("version") or version); continue
    dll = f"src/{name}/bin/Release/net6.0/{name}.dll"
    data = open(dll, "rb").read()
    git = lambda *a: subprocess.run(["git", *a], capture_output=True, text=True).stdout.strip()
    commit = git("log", "-1", "--format=%H", "--", f"src/{name}", "Directory.Build.props") or git("rev-parse", "HEAD")
    feed["modules"][name] = {"version": version, "sourceHash": src, "sha256": hashlib.sha256(data).hexdigest(), "size": len(data),
        "built": time.strftime("%Y-%m-%d %H:%M:%S", time.gmtime()) + " UTC", "commit": commit[:12],
        "note": git("log", "-1", "--format=%s", commit),
        "url": f"https://github.com/{repo}/releases/download/{tag}/{name}.dll"}
    upload.append(dll)
json.dump(feed, open(os.path.join(work, "modules.new.json"), "w"), indent=1)
open(os.path.join(work, "upload.txt"), "w").write("\n".join(upload))
print(("core changed: every module is rebuilt for it\n" if core_changed and old.get("coreHash") else "") +
      (f"publishing {', '.join(os.path.basename(u)[:-4] for u in upload)}" if upload else "no module changed"))
EOF
if [ -s "$WORK/upload.txt" ]; then xargs -a "$WORK/upload.txt" gh release upload "$TAG" -R "$REPO" --clobber
elif cmp -s <(python3 -c 'import json,sys; print(json.dumps(json.load(open(sys.argv[1])), sort_keys=True))' "$WORK/modules.json") \
            <(python3 -c 'import json,sys; print(json.dumps(json.load(open(sys.argv[1])), sort_keys=True))' "$WORK/modules.new.json"); then exit 0; fi
cp "$WORK/modules.new.json" "$WORK/modules.json"
gh release upload "$TAG" -R "$REPO" --clobber "$WORK/modules.json"
echo "published to https://github.com/$REPO/releases/tag/$TAG"
