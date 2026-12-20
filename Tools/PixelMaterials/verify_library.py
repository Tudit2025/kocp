"""Check the delivered Unity assets without requiring the Editor."""
import argparse
import json
import pathlib
import re
import struct
import importlib.util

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
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--with-previews", action="store_true", help="Require freshly generated gallery images")
    args = parser.parse_args()
    config = json.loads((ROOT / "Tools/PixelMaterials/materials.json").read_text(encoding="utf-8"))
    report = json.loads((LIBRARY / "BuildReport.json").read_text(encoding="utf-8"))
    entries = config["materials"]
    surfaces = ROOT / "Assets/Art/PixelMaterials/CharacterSurfaces/CharacterSurfaceLibrary.asset"
    if surfaces.exists():
        spec = importlib.util.spec_from_file_location("character_surfaces", ROOT / "Tools/CharacterSurfaces/verify.py")
        module = importlib.util.module_from_spec(spec); spec.loader.exec_module(module); module.verify()
    require(report["materialCount"] == len(entries), "Material count differs from configuration")
    require(report["albedoPixelsPerMetre"] == 10 and report["normalPixelsPerMetre"] == 20, "Incorrect pixel density")
    textures = list((LIBRARY / "Textures").glob("*.png"))
    texture_guids = {}
    for texture in textures:
        is_normal = texture.stem.endswith("_Normal")
        require(png_size(texture) == ((64, 64) if is_normal else (32, 32)), "Wrong texture dimensions: " + texture.name)
        metadata = texture.with_suffix(".png.meta").read_text(encoding="utf-8-sig")
        require("filterMode: 0" in metadata, "Point filtering missing: " + texture.name)
        require(all(f"wrap{axis}: 0" in metadata for axis in "UVW"), "Repeat wrapping missing: " + texture.name)
        require("aniso: 0" in metadata, "Anisotropic filtering differs from standard: " + texture.name)
        require("enableMipMap: 1" in metadata, "Mipmaps missing: " + texture.name)
        require("sRGBTexture: " + ("0" if is_normal else "1") in metadata, "Wrong color space: " + texture.name)
        require("textureType: " + ("1" if is_normal else "0") in metadata, "Wrong importer type: " + texture.name)
        if is_normal:
            require("convertToNormalMap: 0" in metadata, "Normals must not be derived from albedo: " + texture.name)
        default_platform = re.search(r"buildTarget: DefaultTexturePlatform\n(.*?)(?=\n  - |\n  spriteSheet:)", metadata, re.S)
        require(default_platform and "textureCompression: 0" in default_platform[1], "Default texture compression must be disabled: " + texture.name)
        texture_guids[re.search(r"^guid: (\w+)", metadata, re.M)[1]] = texture
    for entry in entries:
        material = LIBRARY / "Materials" / entry["group"] / ("M_" + entry["id"] + ".mat")
        require(material.exists(), "Missing variant: " + entry["id"])
        if surfaces.exists() and entry["group"] == "Character":
            continue  # Separately validated character profile density and neutral atlas contract.
        text = material.read_text(encoding="utf-8-sig")
        for slot in ("_BaseMap", "_BumpMap"):
            match = re.search(re.escape(slot) + r":\s+m_Texture: \{fileID: 2800000, guid: (\w+)", text)
            require(match is not None and match[1] in texture_guids, "Broken texture reference: " + material.name + "/" + slot)
        require("m_Scale: {x: 0.3125, y: 0.3125}" in text, "Missing metre-based tiling: " + material.name)
        if entry["family"] in {"Cloth", "Denim", "Tactical", "Webbing", "Leather", "Rubber", "Sportswear"}:
            for key, field in (("_Smoothness", "smoothness"), ("_BumpScale", "normalStrength"), ("_Metallic", "metallic")):
                value = re.search(r"- " + key + r": ([\d.eE+-]+)", text)
                require(value and abs(float(value[1]) - entry[field]) < 1e-6, "Clothing material differs from configuration: " + material.name + "/" + key)
        if entry["alpha"] < 1:
            require("_SURFACE_TYPE_TRANSPARENT" in text and "m_CustomRenderQueue: 3000" in text, "Glass setup invalid")
        if entry["emission"] > 0:
            require("_EMISSION" in text, "Emission keyword missing")
    require(not list(LIBRARY.rglob("*.unity")), "Material previews must be generated in memory")
    for name in ("MaterialGallery.png", "MaterialCloseup.png") if args.with_previews else ():
        size = png_size(LIBRARY / "Preview" / name)
        require(min(size) >= 1000, "Preview resolution too small")
    for asset in LIBRARY.rglob("*"):
        if asset.is_file() and asset.suffix != ".meta":
            require(pathlib.Path(str(asset) + ".meta").exists(), "Missing Unity GUID: " + str(asset))
    print(f"PASS: {len(entries)} legacy IDs, {len(textures)} world/legacy textures at 10/20 px/m, references/importers/glass/emission; character surfaces use their own validated profile density; preview checks {'enabled' if args.with_previews else 'not requested'}.")


if __name__ == "__main__":
    main()
