#!/usr/bin/env python3
"""Register the Open loops module with the local OpenMRS 3 shell.

Reads the shell's live importmap.json and routes.registry.json (from the running frontend container), adds or replaces
the entry for @careloop-africa/esm-open-loops-app from apps/o3-open-loops/dist, and writes both files next to this
script. docker-compose.yml mounts them, and the dist folder, into the frontend container; `docker compose up -d
openmrs-frontend` then serves the module. Idempotent: run it again after every module build or OpenMRS image change.
"""
import json
import pathlib
import sys
import urllib.request

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent.parent
MODULE = "@careloop-africa/esm-open-loops-app"
FOLDER = "careloop-africa-esm-open-loops-app"
SPA = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:8090/openmrs/spa"


def live(name: str) -> dict:
    with urllib.request.urlopen(f"{SPA}/{name}", timeout=10) as r:
        return json.load(r)


dist = ROOT / "apps" / "o3-open-loops" / "dist"
routes = json.loads((dist / "routes.json").read_text())
version = json.loads((ROOT / "apps" / "o3-open-loops" / "package.json").read_text())["version"]
if not (dist / f"{FOLDER}.js").exists():
    sys.exit(f"build the module first: {dist / (FOLDER + '.js')} is missing")

importmap = live("importmap.json")
importmap["imports"][MODULE] = f"./{FOLDER}/{FOLDER}.js"
registry = live("routes.registry.json")
registry["routes"][MODULE] = {**routes, "version": version}

(HERE / "importmap.json").write_text(json.dumps(importmap, separators=(",", ":")))
(HERE / "routes.registry.json").write_text(json.dumps(registry, separators=(",", ":")))
print(f"registered {MODULE} {version}: {len(importmap['imports'])} modules in the import map, "
      f"{len(routes.get('pages', []))} page and {len(routes.get('extensions', []))} extensions")
