"""Verify the exported library, prefab references and unchanged supplied materials."""
from pathlib import Path
import argparse
import csv
import hashlib
import json
import re


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--guid-baseline", type=Path)
    parser.add_argument("--with-previews", action="store_true", help="Require freshly generated review images in addition to production assets")
    args = parser.parse_args()
    root = args.project.resolve()
    out = root / "Assets/Art/MapProps"
    catalog = json.loads((Path(__file__).parent / "catalog.json").read_text(encoding="utf-8"))
    report = json.loads((out / "BuildReport.json").read_text(encoding="utf-8"))
    expected = {(item["id"], variant) for item in catalog["items"] for variant in item["variants"]}
    actual = {(e["id"], e["variant"]) for e in report["entries"]}
    detail_baseline = json.loads((Path(__file__).parent / "detail-baseline-v1.json").read_text(encoding="utf-8-sig"))
    old_counts = {(e["id"], e["variant"]): e["triangles"] for e in detail_baseline["entries"]}
    assert expected == actual, ("Catalog coverage mismatch", expected - actual, actual - expected)
    assert len(actual) == len(report["entries"]) == report["prefabs"]
    assert report["sourceRows"] == len(catalog["items"])
    assert old_counts.keys() <= actual, "Historical assets missing from catalog"
    items = {item["id"]: item for item in catalog["items"]}
    assert len(items) == len(catalog["items"]), "Duplicate catalog IDs"
    surface_root = root / "Assets/Art/MapSurfaces"
    surface_mats = list((surface_root / "Materials").glob("*.mat"))
    # The report describes the palette selected for this prop build. Other modules
    # (for example path walls) may add shared surfaces without rebaking these props.
    assert 0 <= report["newMaterials"] <= len(surface_mats), "Reported map palette is unavailable"
    if report["newMaterials"]:
        assert report.get("surfaceProfile") == "MapSurfaces/Stylized-v1"
    else:
        assert report.get("surfaceProfile", "PixelMaterials") == "PixelMaterials"
    if surface_mats:
        surfaces = json.loads((surface_root / "Library.json").read_text(encoding="utf-8"))
        assert {s["id"] for s in surfaces["surfaces"]} == {p.stem.removeprefix("M_") for p in surface_mats}
        assert len(surfaces["surfaces"]) == len(surface_mats)
    assert not list(out.rglob("*.mat")) and not list(out.rglob("*.shader"))
    material_root = root / "Assets/Art/PixelMaterials/Materials"
    palette = json.loads((root / "Assets/Art/PixelMaterials/BuildReport.json").read_text(encoding="utf-8"))
    palette_ids = set(palette["materialIds"])
    assert len(palette_ids) == len(palette["materialIds"]) == palette["materialCount"]
    mats = [p for p in material_root.rglob("*.mat") if p.stem.removeprefix("M_") in palette_ids]
    assert len(mats) == report["materialLibraryCount"] == len(palette_ids)
    assert {p.stem.removeprefix("M_") for p in mats} == palette_ids, "Canonical palette coverage differs"

    def guid(path):
        return re.search(r"^guid: ([0-9a-f]{32})$", Path(str(path) + ".meta").read_text(), re.M).group(1)

    allowed = {guid(p): p for p in mats + surface_mats}
    surface_guids = {guid(p) for p in surface_mats}
    used_surface_guids = set()
    material_ids = {p.stem.removeprefix("M_") for p in mats}
    all_guids = {}
    for path in out.rglob("*.meta"):
        asset = Path(str(path)[:-5])
        value = guid(asset)
        assert value not in all_guids, ("Duplicate GUID", asset, all_guids.get(value))
        all_guids[value] = asset
    assert len(list((out / "Prefabs").rglob("*.prefab"))) == len(actual)
    tri_sum = 0
    for entry in report["entries"]:
        prefab, mesh = root / entry["prefab"], root / entry["mesh"]
        assert prefab.is_file() and mesh.is_file()
        text = prefab.read_text(encoding="utf-8")
        mesh_text = mesh.read_text(encoding="utf-8")
        subassets = set(re.findall(r"^--- !u!43 &(-?\d+)", mesh_text, re.M))
        assert subassets, ("No mesh subassets", mesh)
        mesh_blocks = {m.group(1): m.group(2) for m in re.finditer(r"^--- !u!43 &(-?\d+)\n(.*?)(?=^---|\Z)", mesh_text, re.M | re.S)}
        actual_triangles = 0
        for component in re.finditer(r"^--- !u!33 &-?\d+\n(.*?)(?=^---|\Z)", text, re.M | re.S):
            mesh_id = re.search(r"m_Mesh: \{fileID: (-?\d+)", component.group(1)).group(1)
            block = mesh_blocks[mesh_id]
            buffer = re.search(r"m_IndexBuffer: ([0-9a-f]+)", block).group(1)
            index_format = int(re.search(r"m_IndexFormat: (\d+)", block).group(1))
            actual_triangles += len(buffer) // (8 if index_format == 1 else 4) // 3
        assert actual_triangles == entry["triangles"], ("Saved mesh count differs from report", prefab, actual_triangles, entry["triangles"])
        previous = old_counts.get((entry["id"], entry["variant"]), 0)
        assert entry["previousTriangles"] == previous
        if previous:
            assert actual_triangles >= previous * 2, ("Detail below 2x", prefab, previous, actual_triangles)
            assert abs(entry["triangleMultiplier"] - actual_triangles / previous) < .0001
        else:
            item = items[entry["id"]]
            assert 0 < item["minTriangles"] <= actual_triangles <= item["maxTriangles"], ("New asset outside its triangle budget", prefab, actual_triangles)
            assert entry["triangleMultiplier"] == 0, "New assets must not claim historical detail multipliers"
        for file_id, mesh_guid in re.findall(r"m_Mesh: \{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: \d+\}", text):
            assert mesh_guid == guid(mesh) and file_id in subassets, ("Broken mesh reference", prefab, file_id)
        material_guids = re.findall(r"- \{fileID: 2100000, guid: ([0-9a-f]{32}), type: 2\}", text)
        used_surface_guids.update(set(material_guids) & surface_guids)
        assert material_guids and set(material_guids) <= allowed.keys(), ("Unapproved material", prefab)
        assert {allowed[g].stem.removeprefix("M_") for g in material_guids} == set(entry["materials"])
        assert set(entry["materials"]) <= material_ids
        assert "m_Script:" not in text, ("Unexpected gameplay component", prefab)
        assert "m_Mesh: {fileID: 0}" not in text
        assert entry["triangles"] > 0 and entry["renderers"] > 0
        assert entry["maxUvEdgeError"] < 0.001
        assert "m_LocalScale: {x: 1, y: 1, z: 1}" in text
        tri_sum += entry["triangles"]
    assert len(used_surface_guids) <= report["newMaterials"], "Prefab surface bindings disagree with the build's palette report"
    with (out / "AssetCatalog.csv").open(encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f))
    assert len(rows) == len(actual)
    for preview in report["previewScenes"] if args.with_previews else []:
        path = root / preview
        assert path.suffix == '.png', 'Resource reviews must not recreate stored scenes'
        assert path.is_file()
        if str(preview).startswith("Assets/"):
            assert Path(str(path) + ".meta").is_file()
        image = path.with_suffix(".png")
        assert image.read_bytes().startswith(b"\x89PNG\r\n\x1a\n") and image.stat().st_size > 20000
    checked = 0
    if args.baseline:
        baseline = json.loads(args.baseline.read_text(encoding="utf-8-sig"))
        for entry in baseline:
            path = root / entry["Path"].replace("\\", "/")
            assert hashlib.sha256(path.read_bytes()).hexdigest().upper() == entry["SHA256"].upper(), ("Supplied library modified", path)
            checked += 1
    if args.guid_baseline:
        previous_meta = json.loads(args.guid_baseline.read_text(encoding="utf-8-sig"))
        for entry in previous_meta:
            path = root / entry["Path"].replace("\\", "/")
            assert hashlib.sha256(path.read_bytes()).hexdigest().upper() == entry["SHA256"].upper(), ("Existing asset metadata changed", path)
        print(f"Existing asset metadata preserved: {len(previous_meta)} checks passed.")
    assert report["detailLevel"] == 2
    assert tri_sum == report["totalTriangles"]
    assert report["previousTotalTriangles"] == detail_baseline["totalTriangles"]
    original = [e for e in report["entries"] if e["previousTriangles"] > 0]
    added = [e for e in report["entries"] if e["previousTriangles"] == 0]
    assert report["baselinePrefabs"] == len(original) == len(old_counts)
    assert report["addedPrefabs"] == len(added)
    assert report["baselineTriangles"] == sum(e["triangles"] for e in original)
    assert report["addedTriangles"] == sum(e["triangles"] for e in added)
    assert abs(report["triangleMultiplier"] - report["baselineTriangles"] / detail_baseline["totalTriangles"]) < .0001
    used = set().union(*(set(e["materials"]) for e in report["entries"]))
    print(f"PASS: {len(catalog['items'])} rows, {len(actual)} prefabs, {len(used)} palette IDs, {len(surface_mats)} shared PBR map surfaces; preview checks {'enabled' if args.with_previews else 'not requested'}.")
    print(f"Visual triangles: {tri_sum:,}; maximum per prefab: {max(e['triangles'] for e in report['entries']):,}; UV edge error: {report['maxUvEdgeError']:.8f} m.")
    print(f"Historical detail increase: {report['triangleMultiplier']:.3f}x; all {len(original)} original prefabs >= 2x baseline; {len(added)} new prefabs meet their declared budgets.")
    if checked:
        print(f"Unchanged material/texture/shader files and material metadata: {checked} SHA-256 checks passed.")


if __name__ == "__main__":
    main()
