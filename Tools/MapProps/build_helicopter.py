"""Build static helicopter in isolation; publish only after visual review.

python Tools/MapProps/build_helicopter.py
python Tools/MapProps/build_helicopter.py --publish-only
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[2]
STAGE = ROOT / "Temp/HelicopterValidation"
STATE = ROOT / "Temp/HelicopterReceipt.json"
OUTPUT = Path("Assets/Art/MapProps")
REPORTS = {"BuildReport.json", "AssetCatalog.csv", "DetailComparison.csv"}
SURFACES = Path("Assets/Art/MapSurfaces")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def managed(path):
    return (path.name in REPORTS or path.name.startswith(("SM_uh60_", "P_uh60_"))
            or path.as_posix().endswith(("MapSurfaces/Library.json", "MapProps/Prefabs/Urban.meta")))


def protected_files():
    for folder in (OUTPUT, Path("Assets/Art/PixelMaterials"), Path("Assets/Art/MapSurfaces")):
        yield from (p for p in (ROOT / folder).rglob("*") if p.is_file())


def sources():
    paths = list((ROOT / "Assets/Editor/MapProps").glob("*.cs"))
    paths += [ROOT / "Tools/MapProps/catalog.json", Path(__file__).resolve()]
    paths += [ROOT / "Tools/PixelMaterials/materials.json"]
    return {p.relative_to(ROOT).as_posix(): digest(p) for p in paths}


def main():
    parser = argparse.ArgumentParser(__doc__)
    parser.add_argument("--publish-only", action="store_true")
    parser.add_argument("--unity", default="C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe")
    args = parser.parse_args()
    if args.publish_only:
        state = json.loads(STATE.read_text())
        assert state["status"] == "complete" and state["sources"] == sources(), "Rebuild changed sources before publish"
        for name, expected in state["baseline"].items():
            assert digest(ROOT / name) == expected, "Concurrent edit: " + name
            if not managed(Path(name)):
                assert digest(STAGE / name) == expected, "Build changed protected asset: " + name
        for name, expected in state["outputs"].items():
            assert digest(STAGE / name) == expected, "Stage output changed: " + name
            target = ROOT / name
            assert name in state["baseline"] or not target.exists(), "New output appeared: " + name
        for name in state["outputs"]:
            target = ROOT / name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(STAGE / name, target)
        print("Published helicopter mesh, prefab and merged catalogs; protected hashes unchanged.")
        return

    STAGE.mkdir(parents=True, exist_ok=True)
    state = {"status": "building", "baseline": {p.relative_to(ROOT).as_posix(): digest(p) for p in protected_files()}, "sources": sources()}
    STATE.write_text(json.dumps(state, indent=2))
    relative = ["Assets/Art/MapProps", "Assets/Art/PixelMaterials", "Assets/Art/MapSurfaces", "Assets/Editor/SceneManagement", "ProjectSettings/ProjectVersion.txt"]
    relative += [p.relative_to(ROOT).as_posix() for p in (ROOT / "Assets/Editor/MapProps").glob("*.cs") if p.stem != "ScenePropDynamicGrassBuilder"]
    relative += ["Assets/Editor/PixelMaterials/" + name + ".cs" for name in ("PixelMaterialMetricUV", "PixelMaterialLibraryBuilder")]
    relative += ["Assets/Editor/Appearance/CharacterRenderingBuilder.cs", "Assets/Code/Appearance/Runtime/CharacterOutlineFeature.cs", "Assets/Code/Appearance/Runtime/CharacterOutline.cs"]
    relative += ["Assets/Editor/Appearance/CharacterSurfaceBuilder.cs"]
    relative += ["Assets/Code/Appearance/Runtime/" + name + ".cs" for name in ("AppearanceSurfaceLibrary", "AppearanceSurfaceProfile", "AppearanceCatalog", "AppearanceBodyProfile")]
    def ps(value):
        return "'" + str(value).replace("'", "''") + "'"
    command = ". " + ps(ROOT / "Tools/Unity/StageProject.ps1") + "\nSync-UnityProjectStage -WorkspaceRoot " + ps(ROOT) + " -StageRoot " + ps(STAGE) + " -SkipPackageResolution -RelativePaths @(" + ",".join(ps(p) for p in relative) + ")"
    subprocess.run(["powershell", "-NoProfile", "-Command", command], check=True)
    (STAGE / "Packages").mkdir(exist_ok=True)
    manifest = {"dependencies": {"com.unity.render-pipelines.universal": "17.3.0", **{"com.unity.modules." + name: "1.0.0" for name in ("physics", "jsonserialize", "imageconversion", "imgui")}}}
    (STAGE / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2))
    log = ROOT / "Logs/Helicopter/Build.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    result = subprocess.run([args.unity, "-batchmode", "-force-d3d11", "-projectPath", str(STAGE), "-executeMethod", "Kocp.MapProps.Editor.ScenePropLibraryBuilder.BuildHelicopterBatch", "-helicopterIsolated", "-mapPropSourceRoot", str(ROOT / "Tools/MapProps"), "-logFile", str(log)], creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    assert result.returncode == 0 and "HELICOPTER_OK" in log.read_text(encoding="utf-8-sig", errors="replace"), "Unity build failed: " + str(log)
    subprocess.run(["python", str(ROOT / "Tools/MapProps/verify_assets.py"), "--project", str(STAGE)], check=True)
    state["outputs"] = {p.relative_to(STAGE).as_posix(): digest(p) for p in (STAGE / OUTPUT).rglob("*") if p.is_file() and managed(p)}
    state["outputs"].update({p.relative_to(STAGE).as_posix(): digest(p) for p in (STAGE / SURFACES).rglob("*") if p.is_file() and (p.relative_to(STAGE).as_posix() not in state["baseline"] or managed(p))})
    state["status"] = "complete"
    STATE.write_text(json.dumps(state, indent=2))
    print("Build verified. Review Temp/HelicopterValidation/output/HelicopterReview before --publish-only.")


if __name__ == "__main__":
    main()
