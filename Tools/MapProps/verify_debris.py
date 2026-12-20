"""Validate the delivered decorative prefab contract and scatter authoring metadata."""
import argparse
import json
from pathlib import Path
import re


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--with-previews", action="store_true", help="Require freshly generated review images")
    args = parser.parse_args()
    root = args.project.resolve()
    output = root / "Assets/Art/MapProps"
    report = json.loads((output / "DebrisReport.json").read_text(encoding="utf-8"))
    scatter = json.loads((output / "DebrisScatterCatalog.json").read_text(encoding="utf-8"))
    assert len(report["entries"]) == report["prefabs"] == 24
    assert len(scatter["assets"]) == 24 and len(scatter["presets"]) == 6
    entries = {e["id"] + "/" + e["variant"]: e for e in report["entries"]}
    assert set(entries) == {a["key"] for a in scatter["assets"]}
    assert report["totalTriangles"] == sum(e["triangles"] for e in entries.values())
    for asset in scatter["assets"]:
        entry = entries[asset["key"]]
        assert asset["prefab"] == entry["prefab"]
        assert not asset["blocksNavigation"] and not asset["needsCollider"]
        assert asset["scaleRange"] == {"x": 1.0, "y": 1.0}
        assert asset["footprintRadius"] > 0 and asset["surfaceOffset"] > 0
        assert asset["surfaces"] == ["Ground", "HorizontalPropSurface"]
        assert entry["colliders"] == 0 and 1 <= entry["renderers"] <= 3
        assert 0 < entry["size"]["y"] < .15
        assert max(entry["size"]["x"], entry["size"]["z"]) < .65
        text = (root / entry["prefab"]).read_text(encoding="utf-8")
        component_types = set(re.findall(r"^--- !u!(\d+)", text, re.M))
        assert component_types <= {"1", "4", "23", "33"}, (asset["key"], component_types)
        assert all(x == "2" for x in re.findall(r"m_Layer: (\d+)", text))
        if entry["id"] == "debris_residue":
            assert "m_CastShadows: 1" not in text
        for side in ("Front", "Rear") if args.with_previews else ():
            image = output / "Preview/Debris/Detail" / (entry["id"] + "_" + entry["variant"] + "_" + side + ".png")
            assert image.is_file() and image.read_bytes().startswith(b"\x89PNG\r\n\x1a\n")
    for preset in scatter["presets"]:
        assert preset["assets"] and set(preset["assets"]) <= entries.keys()
        assert preset["count"] > 0 and preset["radius"] > 0
    for image in ("Gallery", "TopDown", "Scatter", "PropSurface") if args.with_previews else ():
        path = output / "Preview/Debris" / (image + ".png")
        assert path.is_file() and path.stat().st_size > 20000
    assert not list(output.rglob("*.unity")), "Previews must stay transient"
    print(f"PASS debris: 24 prefabs, 6 presets; {report['totalTriangles']} triangles; no physics/scripts/new materials; preview checks {'enabled' if args.with_previews else 'not requested'}.")


if __name__ == "__main__":
    main()
