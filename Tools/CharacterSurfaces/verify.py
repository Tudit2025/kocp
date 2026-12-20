"""Validate authored profile maps, Unity references, color independence and import settings."""
import json
import re
from pathlib import Path
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Assets/Art/PixelMaterials/CharacterSurfaces'

def verify():
    config=json.loads((ROOT/'Tools/CharacterSurfaces/surfaces.json').read_text(encoding='utf8'))
    shader=ROOT/'Assets/Art/PixelMaterials/Shaders/CharacterPixelSurface.shader.meta'
    shader_guid=re.search(r'^guid: (\w+)',shader.read_text(),re.M)[1]
    for i,p in enumerate(config['profiles']):
        for kind in ['Pattern','Normal','Response']:
            path=ART/f'Textures/{p["id"]}_{kind}.png'
            pixels=np.asarray(Image.open(path)).astype(float)
            assert pixels.shape==(32,32,3),path
            atlas=np.asarray(Image.open(ART/f'Textures/{kind}Atlas.png'))
            assert np.array_equal(pixels,atlas[(15-i)*32:(16-i)*32]),path
            meta=path.with_suffix('.png.meta').read_text()
            for required in ['filterMode: 0','enableMipMap: 0','sRGBTexture: 0','textureCompression: 0']:
                assert required in meta,(path,required)
            if kind=='Pattern':
                assert np.array_equal(pixels[:,:,0],pixels[:,:,1]) and np.array_equal(pixels[:,:,1],pixels[:,:,2]),path
                assert len(np.unique(pixels))>1,path
            elif kind=='Normal':
                vectors=pixels/127.5-1
                assert np.max(np.abs(np.linalg.norm(vectors,axis=2)-1))<.012,path
                assert np.all(vectors[:,:,2]>0),path
        profile=(ART/f'Profiles/{p["id"]}.asset').read_text(encoding='utf-8-sig')
        assert all(f'{k}:' in profile for k in ['pattern','normal','response','roughness','metallic','specular']),p
        assert 'color:' not in profile.lower(),p
    for path in (ROOT/'Assets/Art/PixelMaterials/Materials/Character').rglob('*.mat'):
        text=path.read_text(encoding='utf-8-sig')
        assert f'guid: {shader_guid}' in text,path
        for slot in ['_PatternAtlas','_NormalAtlas','_ResponseAtlas','_ProfileData','_Palette','_AnatomyMap']:
            assert re.search(re.escape(slot)+r':\s+m_Texture: \{fileID: 2800000, guid: \w+',text), (path,slot)
    for path in ART.rglob('*'):
        if path.is_file() and path.suffix!='.meta': assert Path(str(path)+'.meta').exists(),path
    assert Image.open(ART/'Textures/Body05_Anatomy.png').size==(256,512)
    print(f'PASS: {len(config["profiles"])} neutral surface profiles, {len(config["colors"])} independent colors, atlas slices, unit normals, pixel importers, and shader references.')

if __name__=='__main__': verify()
