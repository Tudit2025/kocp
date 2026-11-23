"""Download unmodified CC0 material inputs. Powered by Poly Haven.

Only standard-library networking/hashing is used; texture conversion runs in Unity.
"""
import concurrent.futures
import hashlib
import json
import pathlib
import time
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent
SOURCE_IDS = [
    "grass_ground", "brown_mud", "gravel", "sand_01", "asphalt_01",
    "brushed_concrete", "brick_wall_001", "wood_planks", "bark_brown_01",
    "rock_01", "brown_leather", "denim_fabric",
]


def request(url):
    for attempt in range(3):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "KOCP-MaterialPrototype/1.0"})
            with urllib.request.urlopen(req, timeout=90) as response:
                return response.read()
        except Exception:
            if attempt == 2:
                raise
            time.sleep(2 * (attempt + 1))


def fetch(asset_id):
    metadata = json.loads(request("https://api.polyhaven.com/files/" + asset_id))
    result = {"id": asset_id, "page": "https://polyhaven.com/a/" + asset_id,
              "license": "CC0-1.0", "files": []}
    for channel, fmt, suffix in [("Diffuse", "jpg", "color"), ("nor_gl", "png", "normal")]:
        item = metadata[channel]["1k"][fmt]
        destination = ROOT / ".cache" / (asset_id + "_" + suffix + "." + fmt)
        if destination.exists():
            data = destination.read_bytes()
        else:
            data = b""
        if hashlib.md5(data).hexdigest() != item["md5"]:
            data = request(item["url"])
            if hashlib.md5(data).hexdigest() != item["md5"]:
                raise ValueError("Checksum mismatch: " + item["url"])
            destination.write_bytes(data)
        result["files"].append({"channel": channel, "path": str(destination.relative_to(ROOT)).replace("\\", "/"),
                                "url": item["url"], "sha256": hashlib.sha256(data).hexdigest()})
    print("Verified " + asset_id, flush=True)
    return result


def main():
    (ROOT / ".cache").mkdir(exist_ok=True)
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as executor:
        sources = list(executor.map(fetch, SOURCE_IDS))
    manifest = {"provider": "Poly Haven", "credit": "Powered by Poly Haven",
                "licenseUrl": "https://polyhaven.com/license", "sources": sources}
    (ROOT / "sources.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print("Saved sources.json; all downloads verified.")


if __name__ == "__main__":
    main()
