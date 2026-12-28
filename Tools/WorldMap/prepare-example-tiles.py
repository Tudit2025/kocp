"""Bake the four authored MSFR tiles using the sibling package's relief kernel."""
import copy
import json
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / 'Assets/Maps/MSFR/ExampleTiles'
TILES = [('WideWalkSide', '宽步道侧坪'), ('Forest', '森林地块'),
         ('SparseLawn', '疏树草坪'), ('MixedClearing', '草土混合空地')]


def main():
    kernel = ROOT.parent / 'msfr/preview/msfr1-relief.js'
    database = ET.parse(ROOT / 'Assets/Maps/MSFR/kocp.mdb').getroot()
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for tile_id, name in TILES:
        source = ET.parse(ROOT / f'Docs/msfr/{name}.msfr1').getroot()
        assert float(source.get('width')) == float(source.get('height')) == 200
        assert float(source.get('scale', '1')) == 1
        db = copy.deepcopy(database)
        known = {a.get('id') for a in db.findall('asset')}
        assert all(e.get('type') in known for e in source if e.tag in ('point', 'polyline', 'pairpoly'))
        terrain = next(t for t in db.findall('terrain') if t.get('id') == source.get('terrain'))
        assert not terrain.get('heightmap'), 'Non-flat base needs explicit heightmap sampling.'
        relief = source.find("meta/p[@k='msfr_relief_v1']")
        n = 257
        payload = dict(n=n, map=dict(width=200, height=200, scale=1),
                       layers=json.loads(relief.get('v')) if relief is not None else [])
        program = "require(process.argv[1]);let p=JSON.parse(require('fs').readFileSync(0,'utf8'));p.base=new Float32Array(p.n*p.n);process.stdout.write(JSON.stringify(Array.from(MSFRRelief.build(p))));"
        result = subprocess.run(['node', '-e', program, str(kernel)], input=json.dumps(payload),
                                text=True, capture_output=True, check=True)
        heights = json.loads(result.stdout)
        low, high = min(heights), max(heights)
        span = max(high-low, 0.001)
        image = Image.new('L', (n, n))
        image.putdata([round((h-low)/span*255) for h in heights])
        image.save(OUTPUT / f'{tile_id}.height.png')
        terrain.set('elevation', str(float(terrain.get('elevation', '0')) + low))
        terrain.set('heightScale', str(span))
        terrain.set('resolution', str(n))
        terrain.set('heightmap', f'{tile_id}.height.png')
        for layer in db.findall('terrain/layer'):
            for attr in ('texture', 'normal', 'mask'):
                if layer.get(attr):
                    layer.set(attr, '../' + layer.get(attr))
        source.set('db', f'{tile_id}.mdb')
        ET.ElementTree(source).write(OUTPUT / f'{tile_id}.msfr1', encoding='utf-8')
        ET.ElementTree(db).write(OUTPUT / f'{tile_id}.mdb', encoding='utf-8')
        print(f'{tile_id}: {len(list(source))-1} elements; height {low:.4f}..{high:.4f} m; quantization <= {span/510:.6f} m')


if __name__ == '__main__':
    main()
