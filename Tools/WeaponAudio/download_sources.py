"""Restore missing pinned CC0 source WAVs; retain and verify existing originals."""
from pathlib import Path
import hashlib,json,urllib.request

here=Path(__file__).resolve().parent
manifest=json.loads((here/'Sources/manifest.json').read_text())
folder=here/'Sources/Originals';folder.mkdir(parents=True,exist_ok=True)
for item in manifest['files']:
    path=folder/item['filename']
    data=path.read_bytes() if path.exists() else urllib.request.urlopen(item['url'],timeout=60).read()
    if hashlib.sha256(data).hexdigest()!=item['sha256']:
        raise SystemExit('Original differs from the pinned source: '+str(path))
    if not path.exists():path.write_bytes(data)
    print(item['filename'],len(data),'verified')
