"""Package the world folder as an .apworld (zip with runedice/ as its root folder).

The manifest inside the archive gets the container version fields that Archipelago's
loader expects, exactly like the launcher's "Build APWorlds" component does.
"""

import json
import os
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(ROOT, "runedice")
TARGET = os.path.join(ROOT, "runedice.apworld")

# worlds/Files.py container_version
CONTAINER_VERSION = 7

SKIP_DIRS = {"__pycache__"}
SKIP_SUFFIXES = (".pyc", ".pyo")


def build_manifest() -> bytes:
    with open(os.path.join(SOURCE, "archipelago.json"), encoding="utf-8") as f:
        manifest = json.load(f)
    manifest["version"] = CONTAINER_VERSION
    manifest["compatible_version"] = CONTAINER_VERSION
    return json.dumps(manifest, indent=4).encode("utf-8")


def main() -> None:
    if os.path.exists(TARGET):
        os.remove(TARGET)
    count = 0
    with zipfile.ZipFile(TARGET, "w", zipfile.ZIP_DEFLATED) as archive:
        for current, dirs, files in os.walk(SOURCE):
            dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
            for file in files:
                if file.endswith(SKIP_SUFFIXES):
                    continue
                path = os.path.join(current, file)
                arcname = os.path.join("runedice", os.path.relpath(path, SOURCE)).replace(os.sep, "/")
                if arcname == "runedice/archipelago.json":
                    archive.writestr(arcname, build_manifest())
                else:
                    archive.write(path, arcname)
                count += 1
    print(f"Wrote {TARGET} ({count} files)")


if __name__ == "__main__":
    main()
