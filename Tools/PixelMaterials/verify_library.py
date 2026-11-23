"""Check the delivered Unity assets without requiring the Editor."""
import json
import pathlib
import re
import struct

ROOT = pathlib.Path(__file__).resolve().parents[2]
LIBRARY = ROOT / "Assets/Art/PixelMaterials"


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def png_size(path):
    data = path.read_bytes()
    require(data[:8] == b"\x89PNG\r\n\x1a\n", "Invalid PNG: " + str(path))
    return struct.unpack(">II", data[16:24])


def main():
    config = json.loads((ROOT / "Tools/PixelMaterials/materials.json").read_text(encoding="utf-8"))
    report = json.loads((LIBRARY / "BuildReport.json").read_text(encoding="utf-8"))
    entries = config["materials"]
    require(report["materialCount"] == len(entries), "Material count differs from configuration")
    require(report["albedoPixelsPerMetre"] == 10 and report["normalPixelsPerMetre"] == 20, "Incorrect pixel density")
    textures = list((LIBRARY / "Textures").glob("*.png"))
    texture_guids = {}
    for texture in textures:
        is_normal = texture.stem.endswith("_Normal")
        require(png_size(texture) == ((64, 64) if is_normal else (32, 32)), "Wrong texture dimensions: " + texture.name)
        metadata = texture.with_suffix(".png.meta").read_text(encoding="utf-8-sig")
        require("filterMode: 0" in metadata, "Point filtering missing: " + texture.name)
        require("enableMipMap: 1" in metadata, "Mipmaps missing: " + texture.name)
        require("sRGBTexture: " + ("0" if is_normal else "1") in metadata, "Wrong color space: " + texture.name)
        require("textureType: " + ("1" if is_normal else "0") in metadata, "Wrong importer type: " + texture.name)
        texture_guids[re.search(r"^guid: (\w+)", metadata, re.M)[1]] = texture
    for entry in entries:
        material = LIBRARY / "Materials" / entry["group"] / ("M_" + entry["id"] + ".mat")
        require(material.exists(), "Missing variant: " + entry["id"])
        text = material.read_text(encoding="utf-8-sig")
        for slot in ("_BaseMap", "_BumpMap"):
            match = re.search(re.escape(slot) + r":\s+m_Texture: \{fileID: 2800000, guid: (\w+)", text)
            require(match is not None and match[1] in texture_guids, "Broken texture reference: " + material.name + "/" + slot)
        require("m_Scale: {x: 0.3125, y: 0.3125}" in text, "Missing metre-based tiling: " + material.name)
        if entry["alpha"] < 1:
            require("_SURFACE_TYPE_TRANSPARENT" in text and "m_CustomRenderQueue: 3000" in text, "Glass setup invalid")
        if entry["emission"] > 0:
            require("_EMISSION" in text, "Emission keyword missing")
    scene = LIBRARY / "Preview/PixelMaterialGallery.unity"
    require(scene.exists(), "Missing material gallery")
    for name in ("MaterialGallery.png", "MaterialCloseup.png"):
        size = png_size(LIBRARY / "Preview" / name)
        require(min(size) >= 1000, "Preview resolution too small")
    for asset in LIBRARY.rglob("*"):
        if asset.is_file() and asset.suffix != ".meta":
            require(pathlib.Path(str(asset) + ".meta").exists(), "Missing Unity GUID: " + str(asset))
    print(f"PASS: {len(entries)} variants, {len(textures)} textures, density 10/20 px/m, references/importers/glass/emission/gallery.")


if __name__ == "__main__":
    main()
