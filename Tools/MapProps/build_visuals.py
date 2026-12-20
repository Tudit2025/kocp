"""Isolated visual authoring and repeatable in-engine comparisons for MapProps."""
from pathlib import Path
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
STAGE = ROOT / "Temp/MapPropsVisualValidation"
LOGS = ROOT / "Logs/MapPropsVisual"
BASELINE = ROOT / "Temp/MapPropsVisualBaseline.json"
RECEIPT = ROOT / "Temp/MapPropsVisualReceipt.json"
ART = Path("Assets/Art/MapProps")
SURFACES = Path("Assets/Art/MapSurfaces")
PIXEL = Path("Assets/Art/PixelMaterials")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def copy_file(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.exists() or digest(source) != digest(target):
        shutil.copy2(source, target)


def snapshot():
    if BASELINE.exists():
        return json.loads(BASELINE.read_text(encoding="utf-8"))
    saved = {p.relative_to(ROOT).as_posix(): digest(p) for folder in (ART, PIXEL, SURFACES)
             for p in (ROOT / folder).rglob("*") if p.is_file()}
    BASELINE.parent.mkdir(parents=True, exist_ok=True)
    BASELINE.write_text(json.dumps(saved, indent=2), encoding="utf-8")
    return saved


def sources():
    paths = list((ROOT / "Assets/Editor/MapProps").glob("*.cs"))
    paths += list((ROOT / "Assets/Editor/PixelMaterials").glob("*.cs"))
    paths += list((ROOT / SURFACES / "Shaders").glob("*"))
    paths += [Path(__file__), ROOT / "Tools/MapProps/catalog.json", ROOT / "Tools/MapProps/detail-baseline-v1.json",
              ROOT / "Tools/PixelMaterials/materials.json", ROOT / "Tools/PixelMaterials/sources.json"]
    return {p.relative_to(ROOT).as_posix(): digest(p) for p in paths if p.is_file()}


def stage():
    snapshot()
    relative = [ART.as_posix(), PIXEL.as_posix(), SURFACES.as_posix(), "Assets/Editor/SceneManagement", "ProjectSettings/ProjectVersion.txt"]
    relative += [p.relative_to(ROOT).as_posix() for p in (ROOT / "Assets/Editor/MapProps").glob("*.cs")
                 if p.name != "ScenePropDynamicGrassBuilder.cs"]
    relative += ["Assets/Editor/PixelMaterials/PixelMaterialMetricUV.cs", "Assets/Editor/PixelMaterials/PixelMaterialLibraryBuilder.cs",
                 "Assets/Editor/Appearance/CharacterRenderingBuilder.cs", "Assets/Code/Appearance/Runtime/CharacterOutlineFeature.cs",
                 "Assets/Code/Appearance/Runtime/CharacterOutline.cs"]
    def quote(value):
        return "'" + str(value).replace("'", "''") + "'"
    script = ROOT / "Temp/MapPropsVisualStage.ps1"
    script.write_text("$ErrorActionPreference = 'Stop'\n. " + quote(ROOT / "Tools/Unity/StageProject.ps1")
                      + "\nSync-UnityProjectStage -WorkspaceRoot " + quote(ROOT) + " -StageRoot " + quote(STAGE)
                      + " -SkipPackageResolution -RelativePaths @(\n" + ",\n".join(quote(p) for p in relative) + "\n)\n", encoding="utf-8-sig")
    subprocess.run(["powershell", "-NoProfile", "-File", str(script)], check=True)
    (STAGE / "Packages").mkdir(parents=True, exist_ok=True)
    manifest = {"dependencies": {"com.unity.render-pipelines.universal": "17.3.0", "com.unity.modules.physics": "1.0.0",
                "com.unity.modules.jsonserialize": "1.0.0", "com.unity.modules.imageconversion": "1.0.0", "com.unity.modules.imgui": "1.0.0"}}
    (STAGE / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print("Staged", STAGE, flush=True)


def validate(project):
    for tool in ("Tools/MapProps/verify_assets.py", "Tools/MapProps/verify_debris.py", "Tools/MapProps/verify_surfaces.py"):
        subprocess.run([sys.executable, str(ROOT / tool), "--project", str(project)], check=True)
    # The pixel verifier is rooted at its own source tree. verify_baseline separately
    # proves that every staged PixelMaterials file equals this protected library.
    subprocess.run([sys.executable, str(ROOT / "Tools/PixelMaterials/verify_library.py")], check=True)


def outputs():
    paths = list((STAGE / ART / "Meshes").glob("*.asset*"))
    paths += list((STAGE / ART / "Prefabs").rglob("*"))
    for name in ("BuildReport.json", "AssetCatalog.csv", "DetailComparison.csv", "EmercomReport.json", "DebrisReport.json", "DebrisScatterCatalog.json"):
        paths += [STAGE / ART / name, STAGE / ART / (name + ".meta")]
    paths += list((STAGE / SURFACES).rglob("*")) + [STAGE / (SURFACES.as_posix() + ".meta")]
    return sorted({p.relative_to(STAGE).as_posix() for p in paths if p.is_file()})


def verify_baseline():
    for name, expected in snapshot().items():
        if not (ROOT / name).is_file() or digest(ROOT / name) != expected:
            raise RuntimeError("Concurrent edit; refusing to overwrite: " + name)
        if name.startswith(PIXEL.as_posix() + "/") and digest(STAGE / name) != expected:
            raise RuntimeError("Protected material library changed in stage: " + name)
        if name.startswith(ART.as_posix() + "/") and name.endswith(".meta") and digest(STAGE / name) != expected:
            raise RuntimeError("Existing map metadata changed: " + name)
    for path in (ROOT / ART / "Meshes").glob("*.asset"):
        def identities(file):
            return {m.group(1): re.search(r"^  m_Name: (.+)$", m.group(2), re.M).group(1)
                    for m in re.finditer(r"^--- !u!43 &(-?\d+)\n(.*?)(?=^---|\Z)", file.read_text(encoding="utf-8"), re.M | re.S)}
        before, after = identities(path), identities(STAGE / path.relative_to(ROOT))
        if any(after.get(key) != name for key, name in before.items()):
            raise RuntimeError("Mesh subasset identity changed: " + str(path))


def publish():
    receipt = json.loads(RECEIPT.read_text(encoding="utf-8"))
    if receipt.get("status") != "validated":
        raise RuntimeError("No validated visual build")
    for name, expected in receipt["sources"].items():
        if digest(ROOT / name) != expected:
            raise RuntimeError("Recipe changed after validation: " + name)
    for name, expected in receipt["outputs"].items():
        if digest(STAGE / name) != expected:
            raise RuntimeError("Candidate changed after validation: " + name)
    verify_baseline()
    validate(STAGE)
    base = snapshot()
    for name, expected in receipt["outputs"].items():
        if ((ROOT / name).exists() and name not in base and digest(ROOT / name) != expected
                and receipt["sources"].get(name) != digest(ROOT / name)):
            raise RuntimeError("New target changed while building: " + name)
    for name in receipt["outputs"]:
        copy_file(STAGE / name, ROOT / name)
    validate(ROOT)
    receipt["status"] = "published"
    RECEIPT.write_text(json.dumps(receipt, indent=2), encoding="utf-8")
    print("Published", len(receipt["outputs"]), "declared files; existing identities and PixelMaterials preserved.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--unity", default="C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe")
    parser.add_argument("--phase", choices=("before", "build"), default="before")
    parser.add_argument("--no-stage", action="store_true")
    parser.add_argument("--publish-only", action="store_true")
    args = parser.parse_args()
    if args.publish_only:
        publish()
        return
    if not args.no_stage:
        stage()
    method = "CaptureVisualBeforeBatch" if args.phase == "before" else "BuildVisualBatch"
    LOGS.mkdir(parents=True, exist_ok=True)
    log = LOGS / (args.phase + ".log")
    source_hashes = sources()
    if args.phase == "build":
        RECEIPT.write_text(json.dumps({"status": "building", "sources": source_hashes}), encoding="utf-8")
    result = subprocess.run([args.unity, "-batchmode", "-force-d3d11", "-projectPath", str(STAGE),
                             "-executeMethod", "Kocp.MapProps.Editor.ScenePropLibraryBuilder." + method,
                             "-mapVisualIsolated", "-mapPropSourceRoot", str(ROOT / "Tools/MapProps"),
                             "-logFile", str(log)],
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    print("Unity exit:", result.returncode, flush=True)
    if result.returncode:
        print("\n".join(log.read_text(encoding="utf-8-sig", errors="replace").splitlines()[-65:]))
        raise SystemExit(result.returncode)
    token = "MAP_VISUAL_BEFORE_OK" if args.phase == "before" else "MAP_VISUAL_BUILD_OK"
    if token not in log.read_text(encoding="utf-8-sig", errors="replace"):
        raise RuntimeError("Unity exited without completing the visual pass")
    for path in (STAGE / "output/MapPropsVisual" / args.phase).glob("*"):
        if path.is_file():
            copy_file(path, ROOT / "output/MapPropsVisual" / args.phase / path.name)
    if args.phase == "build":
        verify_baseline()
        validate(STAGE)
        RECEIPT.write_text(json.dumps({"status": "validated", "sources": source_hashes,
                          "outputs": {name: digest(STAGE / name) for name in outputs()}}, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
