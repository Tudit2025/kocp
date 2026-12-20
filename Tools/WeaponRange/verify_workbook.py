"""Check the published matrix and Excel-compatible re-save; requires openpyxl."""
from pathlib import Path
import re
import struct
import sys
from openpyxl import load_workbook

root = Path(__file__).resolve().parents[2]
path = Path(sys.argv[1]) if len(sys.argv) > 1 else root / "output/WeaponRangeV2/WeaponParameters/Weapons.xlsx"
book = load_workbook(path)
assert book.sheetnames == ["武器参数"]
sheet = book.active
assert sheet.max_column == 77 and sheet.freeze_panes == "C3"
assert sheet["A1"].value == sheet["B1"].value == "string"
assert "[id]" in sheet["A2"].value and "[displayName]" in sheet["B2"].value
rows = {sheet.cell(r, 1).value: r for r in range(3, sheet.max_row + 1)}
assert len(rows) == sheet.max_row - 2
catalog = (root / "Assets/Game/Weapons/WeaponCatalog.asset").read_text(encoding="utf-8")
guids = re.findall(r"guid: ([0-9a-f]+)", catalog.split("  weapons:")[1].split("  traceMaterial:")[0])
assets = {}
for meta in (root / "Assets/Game/Weapons/Definitions").glob("*.asset.meta"):
    guid = re.search(r"guid: (\w+)", meta.read_text()).group(1)
    asset = meta.with_suffix("").read_text(encoding="utf-8")
    assets[guid] = re.search(r"^  id: (.+)$", asset, re.M).group(1).strip()
assert set(rows) == {assets[g] for g in guids}, "Table must cover the actual catalog"
for r in rows.values():
    for c in range(3, 30):
        assert sheet.cell(r, c).data_type != "f"
        assert sheet.cell(r, c).value is not None
    assert "Assets/" in sheet.cell(r, 33).value, "Missing actual visual prefab reference"
    assert "Assets/" in sheet.cell(r, 34).value, "Missing actual mesh references"

checked = 0
for legacy in (root / "output/WeaponRange/WeaponParameters").glob("*.xlsx"):
    old = load_workbook(legacy, data_only=True).active
    values = {row[0]: row[2] for row in old.iter_rows(min_row=2, values_only=True)}
    if values["id"] not in rows:
        continue
    r = rows[values["id"]]
    for c in range(3, 30):
        field = re.search(r"\[([^]]+)\]", sheet.cell(2, c).value).group(1)
        actual, expected = sheet.cell(r, c).value, values[field]
        if sheet.cell(1, c).value == "float":
            assert struct.pack("f", float(actual)) == struct.pack("f", float(expected)), (legacy.name, field)
        elif sheet.cell(1, c).value == "bool":
            assert str(actual).lower() == str(expected).lower(), (legacy.name, field)
        else:
            assert actual == expected, (legacy.name, field)
    checked += 1

roundtrip = root / "Logs/WeaponRangeV2RoundTrip.xlsx"
book.save(roundtrip)
again = load_workbook(roundtrip)
assert list(again.active.values) == list(sheet.values)
print(f"PASS: {len(rows)} weapons, 27 tuning + 48 reference columns; {checked} legacy workbooks preserved; Excel re-save: {roundtrip}")
