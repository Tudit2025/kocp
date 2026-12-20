"""Build and review debris in an isolated Unity project; publish only this batch.

python Tools/MapProps/build_debris.py
python Tools/MapProps/build_debris.py --publish-only
"""
from pathlib import Path
import argparse
import hashlib
import json
import os
import subprocess
import sys

import build_emercom as staging

ROOT = Path(__file__).resolve().parents[2]
STAGE = ROOT / "Temp/DebrisValidation"
LOGS = ROOT / "Logs/Debris"
BASELINE = ROOT / "Temp/DebrisBaseline.json"
RECEIPT = ROOT / "Temp/DebrisBuildReceipt.json"
OUTPUT = Path("Assets/Art/MapProps")
MATERIALS = Path("Assets/Art/PixelMaterials")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def managed(path):
    rel = Path(path).relative_to(OUTPUT)
    return (rel.name.startswith(("SM_debris_", "P_debris_", "Debris"))
            or "Decoration" in rel.parts or "Debris" in rel.parts
            or rel.name in ("Decoration.meta", "AssetCatalog.csv", "BuildReport.json", "DetailComparison.csv"))


def snapshot(reset=False):
    if BASELINE.exists() and not reset:
        return json.loads(BASELINE.read_text(encoding="utf-8"))
    saved = {p.relative_to(ROOT).as_posix(): digest(p)
             for folder in (OUTPUT, MATERIALS) for p in (ROOT / folder).rglob("*") if p.is_file()}
    BASELINE.parent.mkdir(parents=True, exist_ok=True)
    BASELINE.write_text(json.dumps(saved, indent=2), encoding="utf-8")
    for name, rows in (
        ("Material", [{"Path": p, "SHA256": h} for p, h in saved.items() if p.startswith(MATERIALS.as_posix() + "/")]),
        ("Guid", [{"Path": p, "SHA256": h} for p, h in saved.items() if p.startswith(OUTPUT.as_posix() + "/") and p.endswith(".meta")]),
    ):
        (ROOT / f"Temp/Debris{name}Baseline.json").write_text(json.dumps(rows), encoding="utf-8")
    return saved


def sources():
    result = [ROOT / "Tools/MapProps/catalog.json", ROOT / "Tools/MapProps/detail-baseline-v1.json",
              Path(__file__), ROOT / "Tools/MapProps/build_emercom.py"]
    for folder in ("Assets/Editor/MapProps", "Assets/Editor/PixelMaterials", "Assets/Editor/SceneManagement"):
        result.extend((ROOT / folder).glob("*.cs"))
    return {p.relative_to(ROOT).as_posix(): digest(p) for p in result}


def validate(project):
    subprocess.run([sys.executable, str(ROOT / "Tools/MapProps/verify_assets.py"), "--project", str(project),
                    "--baseline", str(ROOT / "Temp/DebrisMaterialBaseline.json"),
                    "--guid-baseline", str(ROOT / "Temp/DebrisGuidBaseline.json")], check=True)
    subprocess.run([sys.executable, str(ROOT / "Tools/MapProps/verify_debris.py"), "--project", str(project)], check=True)


def publish():
    base = snapshot()
    receipt = json.loads(RECEIPT.read_text(encoding="utf-8"))
    if receipt.get("status") != "complete":
        raise RuntimeError("No completed build receipt")
    for name, expected in receipt["sources"].items():
        if digest(ROOT / name) != expected:
            raise RuntimeError("Source changed after validation: " + name)
    for name, expected in receipt["outputs"].items():
        if digest(STAGE / name) != expected:
            raise RuntimeError("Generated output changed after validation: " + name)
    staging.verify_unchanged(base, stage_files=True)
    validate(STAGE)
    files = [p for p in (STAGE / OUTPUT).rglob("*") if p.is_file() and managed(p.relative_to(STAGE))]
    files.extend((STAGE / "Assets/Editor/MapProps").glob("ScenePropDebris*.cs.meta"))
    for p in files:
        name = p.relative_to(STAGE).as_posix()
        target = ROOT / name
        if target.exists() and name not in base and digest(target) != digest(p):
            raise RuntimeError("New target differs from generated output: " + name)
    for p in files:
        staging.copy_file(p, ROOT / p.relative_to(STAGE))
    for name, expected in base.items():
        if name.startswith(MATERIALS.as_posix()) or not managed(name):
            if digest(ROOT / name) != expected:
                raise RuntimeError("Protected file changed: " + name)
    validate(ROOT)
    print(f"Published {len(files)} debris files; {len(base)} baseline files checked.", flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--unity", default="C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe")
    parser.add_argument("--publish-only", action="store_true")
    parser.add_argument("--stage-only", action="store_true")
    parser.add_argument("--new-baseline", action="store_true")
    args = parser.parse_args()
    # Reuse the existing isolated staging/copy implementation, with batch-specific paths.
    for key, value in dict(STAGE=STAGE, LOGS=LOGS, BASELINE=BASELINE, RECEIPT=RECEIPT,
                           managed=managed, snapshot=snapshot).items():
        setattr(staging, key, value)
    if args.publish_only:
        publish()
        return
    if args.new_baseline:
        snapshot(reset=True)
    staging.stage()
    if args.stage_only:
        return
    source_hashes = sources()
    RECEIPT.write_text(json.dumps({"status": "building", "sources": source_hashes}), encoding="utf-8")
    result = subprocess.run([args.unity, "-batchmode", "-force-d3d11", "-projectPath", str(STAGE),
                             "-executeMethod", "Kocp.MapProps.Editor.ScenePropLibraryBuilder.BuildDebrisBatch",
                             "-debrisIsolated", "-mapPropSourceRoot", str(ROOT / "Tools/MapProps"),
                             "-logFile", str(LOGS / "Build.log")],
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    print("Unity exit:", result.returncode, flush=True)
    log = (LOGS / "Build.log").read_text(encoding="utf-8-sig", errors="replace")
    if result.returncode or "DEBRIS_OK" not in log:
        print("\n".join(log.splitlines()[-75:]))
        raise SystemExit(result.returncode or 1)
    staging.verify_unchanged(snapshot(), stage_files=True)
    validate(STAGE)
    output_hashes = {p.relative_to(STAGE).as_posix(): digest(p)
                     for p in (STAGE / OUTPUT).rglob("*") if p.is_file() and managed(p.relative_to(STAGE))}
    RECEIPT.write_text(json.dumps({"status": "complete", "sources": source_hashes, "outputs": output_hashes}, indent=2), encoding="utf-8")
    print("Validated. Inspect Temp/DebrisValidation/Assets/Art/MapProps/Preview/Debris before --publish-only.", flush=True)


if __name__ == "__main__":
    main()
