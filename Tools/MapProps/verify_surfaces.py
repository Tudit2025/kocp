"""Check shared map PBR sources, import settings, material references and coverage."""
import argparse
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def verify(project):
    surface_root = project / "Assets/Art/MapSurfaces"
    manifest = json.loads((surface_root / "Library.json").read_text(encoding="utf-8"))
    report = json.loads((project / "Assets/Art/MapProps/BuildReport.json").read_text(encoding="utf-8"))
    source_manifest = json.loads((ROOT / "Tools/PixelMaterials/sources.json").read_text(encoding="utf-8"))
    hashes = {Path(f["path"]).name: f["sha256"] for s in source_manifest["sources"] for f in s["files"]}
    used = {m for entry in report["entries"] for m in entry["materials"]}
    surfaces = manifest["surfaces"]
    ids = {s["id"] for s in surfaces}
    assert len(ids) == len(surfaces) and used <= ids, "Missing or duplicate surface definitions"
    assert manifest["version"] == 1
    assert manifest["style"] == "Stylized palette with restrained PBR detail"
    guids = {}
    for folder in (surface_root, project / "Assets/Art/PixelMaterials"):
        for path in folder.rglob("*.meta"):
            match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
            assert match, path
            guid = match.group(1)
            assert guid not in guids, ("Duplicate GUID", path, guids.get(guid))
            guids[guid] = Path(str(path)[:-5])
    source_count = 0
    for texture in (surface_root / "Textures").iterdir():
        if texture.suffix == ".meta":
            continue
        assert texture.name in hashes, ("Unregistered texture source", texture)
        assert hashlib.sha256(texture.read_bytes()).hexdigest() == hashes[texture.name], ("Source bytes changed", texture)
        meta = Path(str(texture) + ".meta").read_text(encoding="utf-8")
        for field, expected in (("enableMipMap", 1), ("filterMode", 2), ("aniso", 8), ("maxTextureSize", 1024), ("isReadable", 0)):
            assert re.search(rf"\b{field}: {expected}\b", meta), (texture, field)
        normal = texture.stem.endswith("_normal")
        assert re.search(rf"\bsRGBTexture: {0 if normal else 1}\b", meta)
        assert re.search(rf"\btextureType: {1 if normal else 0}\b", meta)
        source_count += 1
    for surface in surfaces:
        path = (project / surface["material"]).resolve()
        assert path.is_relative_to((surface_root / "Materials").resolve()) and path.is_file()
        text = path.read_text(encoding="utf-8")
        assert "m_EnableInstancingVariants: 1" in text, path
        assert "m_Name: M_" + surface["id"] in text, path
        if "guid: b4c9ff07755144d2a8fbc2a13f03c582" in text:
            detail = re.search(r"- _SourceColor: ([0-9.]+)", text)
            assert detail and float(detail.group(1)) <= .5, ("Photographic values overpower the palette", path)
        for guid in re.findall(r"m_Texture: \{fileID: -?\d+, guid: ([0-9a-f]{32})", text):
            if guid.startswith("0000000000000000"):
                continue
            assert guid in guids and guids[guid].is_file(), ("Broken texture reference", path, guid)
        assert surface["tileMetres"] > 0
        if surface.get("source"):
            assert surface["albedoPixelsPerMetre"] >= 400, surface
            assert surface["normalPixelsPerMetre"] >= 400, surface
    expected_shader = "b4c9ff07755144d2a8fbc2a13f03c582"
    for entry in report["entries"]:
        text = (project / entry["prefab"]).read_text(encoding="utf-8")
        for guid in re.findall(r"- \{fileID: 2100000, guid: ([0-9a-f]{32}), type: 2\}", text):
            assert guid in guids and guids[guid].is_relative_to(surface_root), ("Legacy surface binding", entry["prefab"], guid)
    assert expected_shader in guids
    print(f"PASS PBR: {len(surfaces)} shared surfaces, {source_count} byte-identical source textures, {len(report['entries'])} prefab bindings.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, default=ROOT)
    args = parser.parse_args()
    verify(args.project.resolve())


if __name__ == "__main__":
    main()
