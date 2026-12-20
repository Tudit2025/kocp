"""Build Emercom in a small isolated Unity project, then publish only reviewed outputs.

python Tools/MapProps/build_emercom.py
python Tools/MapProps/build_emercom.py --publish-only
"""
from pathlib import Path
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
STAGE = ROOT / "Temp/EmercomValidation"
LOGS = ROOT / "Logs/Emercom"
BASELINE = ROOT / "Temp/EmercomBaseline.json"
RECEIPT = ROOT / "Temp/EmercomBuildReceipt.json"
OUTPUT = Path("Assets/Art/MapProps")
MATERIALS = Path("Assets/Art/PixelMaterials")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def managed(path):
    rel = Path(path).relative_to(OUTPUT)
    return (rel.name.startswith(("SM_em_", "P_em_", "Emercom"))
            or "Emercom" in rel.parts
            or rel.name in ("AssetCatalog.csv", "BuildReport.json", "DetailComparison.csv"))


def snapshot(reset=False):
    if BASELINE.exists() and not reset:
        return json.loads(BASELINE.read_text(encoding="utf-8"))
    saved = {}
    for folder in (OUTPUT, MATERIALS):
        for p in (ROOT / folder).rglob("*"):
            if p.is_file():
                saved[p.relative_to(ROOT).as_posix()] = digest(p)
    BASELINE.parent.mkdir(parents=True, exist_ok=True)
    BASELINE.write_text(json.dumps(saved, indent=2), encoding="utf-8")
    material_rows = [{"Path": p, "SHA256": h} for p, h in saved.items() if p.startswith(MATERIALS.as_posix() + "/")]
    meta_rows = [{"Path": p, "SHA256": h} for p, h in saved.items() if p.startswith(OUTPUT.as_posix() + "/") and p.endswith(".meta")]
    (ROOT / "Temp/EmercomMaterialBaseline.json").write_text(json.dumps(material_rows), encoding="utf-8")
    (ROOT / "Temp/EmercomGuidBaseline.json").write_text(json.dumps(meta_rows), encoding="utf-8")
    return saved


def copy_file(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.exists() or digest(source) != digest(target):
        shutil.copy2(source, target)


def copy_tree(relative):
    source = ROOT / relative
    for p in source.rglob("*"):
        if p.is_file():
            copy_file(p, STAGE / p.relative_to(ROOT))
    meta = Path(str(source) + ".meta")
    if meta.exists():
        copy_file(meta, STAGE / meta.relative_to(ROOT))


def stage():
    # No junctions, recursive deletion or edits to the active project's pipeline/scenes.
    if not STAGE.resolve().is_relative_to((ROOT / "Temp").resolve()):
        raise RuntimeError("Stage escapes workspace Temp")
    snapshot()
    for relative in (OUTPUT, MATERIALS, Path("Assets/Editor/SceneManagement")):
        copy_tree(relative)
    if (ROOT / "Assets/Art/MapSurfaces").exists():
        copy_tree(Path("Assets/Art/MapSurfaces"))
    for p in (ROOT / "Assets/Editor/MapProps").iterdir():
        if p.is_file() and not p.name.startswith("ScenePropDynamicGrassBuilder"):
            copy_file(p, STAGE / p.relative_to(ROOT))
    for script in ("PixelMaterialMetricUV", "PixelMaterialLibraryBuilder"):
        for suffix in ("", ".meta"):
            p = ROOT / ("Assets/Editor/PixelMaterials/" + script + ".cs" + suffix)
            copy_file(p, STAGE / p.relative_to(ROOT))
    for script in ("Assets/Editor/Appearance/CharacterRenderingBuilder.cs", "Assets/Code/Appearance/Runtime/CharacterOutlineFeature.cs", "Assets/Code/Appearance/Runtime/CharacterOutline.cs"):
        for suffix in ("", ".meta"):
            p = ROOT / (script + suffix)
            copy_file(p, STAGE / p.relative_to(ROOT))
    copy_file(ROOT / "ProjectSettings/ProjectVersion.txt", STAGE / "ProjectSettings/ProjectVersion.txt")
    manifest = {"dependencies": {
        "com.unity.render-pipelines.universal": "17.3.0",
        "com.unity.modules.physics": "1.0.0",
        "com.unity.modules.jsonserialize": "1.0.0",
        "com.unity.modules.imageconversion": "1.0.0",
        "com.unity.modules.imgui": "1.0.0",
    }}
    (STAGE / "Packages").mkdir(parents=True, exist_ok=True)
    (STAGE / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    LOGS.mkdir(parents=True, exist_ok=True)
    print(f"Staged {STAGE}", flush=True)


def verify_unchanged(base, stage_files=False):
    for name, expected in base.items():
        if digest(ROOT / name) != expected:
            raise RuntimeError("Main-project file changed since baseline; do not overwrite: " + name)
        if stage_files and (name.startswith(MATERIALS.as_posix()) or not managed(name)):
            if digest(STAGE / name) != expected:
                raise RuntimeError("Build modified a protected file: " + name)


def publish():
    base = snapshot()
    receipt = json.loads(RECEIPT.read_text(encoding="utf-8"))
    if receipt.get("status") != "complete":
        raise RuntimeError("No completed build receipt; refusing to publish.")
    for name, expected in receipt["sources"].items():
        if digest(ROOT / name) != expected:
            raise RuntimeError("Source changed after the validated build: " + name)
    for name, expected in receipt["outputs"].items():
        if digest(STAGE / name) != expected:
            raise RuntimeError("Generated output changed after the validated build: " + name)
    if not (LOGS / "Build.log").exists() or "EMERCOM_OK" not in (LOGS / "Build.log").read_text(encoding="utf-8-sig", errors="replace"):
        raise RuntimeError("No successful Unity build; refusing to publish.")
    verify_unchanged(base, stage_files=True)
    subprocess.run([sys.executable, str(ROOT / "Tools/MapProps/verify_assets.py"), "--project", str(STAGE),
                    "--baseline", str(ROOT / "Temp/EmercomMaterialBaseline.json"),
                    "--guid-baseline", str(ROOT / "Temp/EmercomGuidBaseline.json")], check=True)
    files = [p for p in (STAGE / OUTPUT).rglob("*") if p.is_file() and managed(p.relative_to(STAGE))]
    files += [p for p in (STAGE / "Assets/Editor/MapProps").glob("ScenePropEmercom*.cs.meta")]
    # New targets may have been authored while Unity was running. Check them all before copying.
    for p in files:
        name = p.relative_to(STAGE).as_posix()
        target = ROOT / name
        if target.exists() and name not in base and digest(target) != digest(p):
            raise RuntimeError("New target differs from generated output: " + name)
    for p in files:
        copy_file(p, ROOT / p.relative_to(STAGE))
    for name, expected in base.items():
        if name.startswith(MATERIALS.as_posix()) or not managed(name):
            assert digest(ROOT / name) == expected, name
    print(f"Published {len(files)} files; protected source files unchanged.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--unity", default="C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe")
    parser.add_argument("--publish-only", action="store_true")
    parser.add_argument("--stage-only", action="store_true")
    parser.add_argument("--new-baseline", action="store_true", help="Start a new build baseline after a previous delivery")
    args = parser.parse_args()
    if args.publish_only:
        publish()
        return
    if args.new_baseline:
        snapshot(reset=True)
    stage()
    if args.stage_only:
        return
    source_files = list((ROOT / "Assets/Editor/MapProps").glob("*.cs")) + [ROOT / "Tools/MapProps/catalog.json"]
    sources = {p.relative_to(ROOT).as_posix(): digest(p) for p in source_files}
    RECEIPT.write_text(json.dumps({"status": "building", "sources": sources}), encoding="utf-8")
    result = subprocess.run([args.unity, "-batchmode", "-force-d3d11", "-projectPath", str(STAGE),
                             "-executeMethod", "Kocp.MapProps.Editor.ScenePropLibraryBuilder.BuildEmercomBatch",
                             "-emercomIsolated", "-mapPropSourceRoot", str(ROOT / "Tools/MapProps"),
                             "-logFile", str(LOGS / "Build.log")],
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    print("Unity exit:", result.returncode)
    if result.returncode:
        print("\n".join((LOGS / "Build.log").read_text(encoding="utf-8-sig", errors="replace").splitlines()[-65:]))
        raise SystemExit(result.returncode)
    if "EMERCOM_OK" not in (LOGS / "Build.log").read_text(encoding="utf-8-sig", errors="replace"):
        raise RuntimeError("Unity exited without a completed Emercom build.")
    outputs = {p.relative_to(STAGE).as_posix(): digest(p)
               for p in (STAGE / OUTPUT).rglob("*") if p.is_file() and managed(p.relative_to(STAGE))}
    RECEIPT.write_text(json.dumps({"status": "complete", "sources": sources, "outputs": outputs}, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
