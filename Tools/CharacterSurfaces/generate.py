"""Original neutral pixel surfaces. No game artwork is sampled or redistributed."""
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Art/PixelMaterials/CharacterSurfaces/Textures'
OUT.mkdir(parents=True, exist_ok=True)
# tile metres, normal amplitude, pattern contrast, roughness, metal, specular, roughness variation
RECIPES = [
    ('Canvas', '帆布', .5, .12, .22, .88, 0, .12, .18),
    ('Denim', '牛仔', .5, .16, .28, .79, 0, .18, .22),
    ('Tactical', '战术布', .5, .10, .20, .84, 0, .14, .16),
    ('Webbing', '织带', .25, .34, .40, .88, 0, .18, .16),
    ('Leather', '皮革', .5, .18, .28, .56, 0, .48, .20),
    ('Rubber', '橡胶', .25, .15, .22, .94, 0, .10, .10),
    ('Metal', '金属', .5, .10, .25, .28, .9, 1.0, .20),
    ('Skin', '皮肤', .25, .08, .16, .78, 0, .16, .08),
    ('Hair', '头发', .25, .24, .40, .86, 0, .22, .12),
    ('Sportswear', '运动织物', .5, .25, .36, .72, 0, .32, .15),
]
y, x = np.mgrid[:32, :32]
rng = np.random.default_rng(57031)
atlases = {k: np.zeros((512, 32, 3), np.uint8) for k in ('Pattern', 'Normal', 'Response')}
profiles = []
for index, (name, label, tile, strength, contrast, rough, metal, spec, variation) in enumerate(RECIPES):
    grain = rng.integers(-1, 2, (32, 32)) * .015
    if name == 'Canvas': height = (((x//2 + y//2) % 2)*2-1)*.18 + ((x+y)%2)*.06
    elif name == 'Denim': height = ((x+y*2)%6 < 2)*.38 - .14 + (y%2)*.05
    elif name == 'Tactical': height = ((x%8 == 0) | (y%8 == 0))*.30 - .06 + ((x+y)%2)*.05
    elif name == 'Webbing': height = (x%4 < 2)*.38 - .16 + (y%2)*.05
    elif name == 'Leather': height = np.repeat(np.repeat(rng.integers(-2,3,(16,16)),2,0),2,1)*.06
    elif name == 'Rubber': height = ((x+y)%8 == 0)*.18 -.03
    elif name == 'Metal': height = (x%13 == 0)*.16 + ((x+y*3)%23 == 0)*.08 -.03
    elif name == 'Hair': height = (x%4 < 2)*.32 -.13 + (y%8 == 0)*.06
    elif name == 'Sportswear': height = ((x+y)%3 == 0)*.30 -.09
    else: height = np.repeat(np.repeat(rng.integers(-1,2,(16,16)),2,0),2,1)*.025
    levels = 32 if name == 'Skin' else 12
    pattern = np.clip(np.round((.5 + height + grain)*levels)/levels, .16, .84)
    # Normal shape is derived from its own height field, never from a colored albedo.
    dx = (np.roll(height,-1,1)-np.roll(height,1,1))*2
    dy = (np.roll(height,1,0)-np.roll(height,-1,0))*2
    normal = np.stack([-dx,-dy,np.ones_like(dx)],-1)
    normal /= np.linalg.norm(normal,axis=2)[...,None]
    response = np.stack([np.clip(.5+height*.8,0,1),np.ones_like(x),np.clip(.85+grain*2,0,1)],-1)
    maps = {'Pattern':np.repeat((pattern*255).astype('uint8')[...,None],3,2),
            'Normal':np.rint((normal*.5+.5)*255).astype('uint8'), 'Response':np.rint(response*255).astype('uint8')}
    for kind, data in maps.items():
        Image.fromarray(data).save(OUT / f'{name}_{kind}.png')
        # PNG top row maps to Unity's highest V; profile zero belongs at the bottom.
        atlases[kind][(15-index)*32:(16-index)*32] = data
    profiles.append(dict(id=name, displayName=label, tileMetres=tile, normalStrength=strength,
                         patternStrength=contrast, roughness=rough, metallic=metal,
                         specular=spec, roughnessVariation=variation, anatomy=name=='Skin'))
for kind, data in atlases.items(): Image.fromarray(data).save(OUT/f'{kind}Atlas.png')

# Front/back neutral anatomical value painting in Body05 rest space, 128 pixels/metre.
# Coordinates are deliberately sparse, with stepped clusters rather than smooth noise.
anatomy = Image.new('RGB',(256,512),(220,220,220))
draw = ImageDraw.Draw(anatomy)
def poly(points, value, back=False):
    pts = [(round((px+1)*128), round((2-py)*128)+(0 if back else 256)) for px,py in points]
    draw.polygon(pts,fill=(value,)*3)
def line(points, value, width=1, back=False):
    pts = [(round((px+1)*128), round((2-py)*128)+(0 if back else 256)) for px,py in points]
    draw.line(pts,fill=(value,)*3,width=width)
for side in (-1,1):
    def mirror(points): return [(side*a,b) for a,b in points]
    poly(mirror([(.012,1.40),(.14,1.43),(.18,1.39),(.12,1.37),(.02,1.37)]),239)
    line(mirror([(.02,1.43),(.09,1.46),(.16,1.44)]),171)
    line(mirror([(.018,1.35),(.09,1.34),(.15,1.36)]),184)
    poly(mirror([(.025,1.31),(.085,1.32),(.07,1.26),(.02,1.26)]),235)
    line(mirror([(.025,1.24),(.07,1.24)]),187)
    line(mirror([(.025,1.18),(.065,1.18)]),187)
    line(mirror([(.08,1.13),(.14,1.08),(.07,1.02)]),186)
    # Brows, eye socket, cheeks: adult face on the 1.8 m Body05 head.
    line(mirror([(.020,1.704),(.046,1.711),(.067,1.700)]),111)
    line(mirror([(.024,1.690),(.052,1.690)]),146)
    poly(mirror([(.035,1.670),(.07,1.675),(.055,1.651)]),183)
    line(mirror([(.024,1.694),(.039,1.694)]),72)
    poly(mirror([(.015,1.728),(.05,1.735),(.06,1.720),(.018,1.718)]),241)
    line(mirror([(.035,1.56),(.055,1.52)]),180)
    poly(mirror([(.02,1.45),(.14,1.44),(.09,1.32),(.04,1.35)]),235,True)
    line(mirror([(.04,1.43),(.1,1.39),(.06,1.34)]),180,back=True)
    line(mirror([(.11,.88),(.125,.70),(.10,.60)]),195)
    poly(mirror([(.08,.91),(.15,.91),(.14,.75),(.09,.72)]),234)
    line(mirror([(.085,.53),(.13,.52)]),173)
    line(mirror([(.10,.43),(.10,.25)]),237)
line([(0,1.69),(-.008,1.663),(.012,1.660)],159)
line([(-.025,1.633),(.025,1.633)],123)
line([(-.016,1.620),(.016,1.620)],191)
line([(0,1.40),(0,1.12)],194)
line([(0,1.47),(0,1.14)],175,back=True)
line([(-.008,1.16),(.008,1.16)],130)
anatomy.save(OUT/'Body05_Anatomy.png')

legacy = json.loads((ROOT/'Tools/PixelMaterials/materials.json').read_text())
family = {'Cloth':'Canvas', 'Skin':'Skin','Hair':'Hair','Leather':'Leather','Denim':'Denim',
          'Tactical':'Tactical','Webbing':'Webbing','Rubber':'Rubber','Sportswear':'Sportswear'}
colors = [dict(id=m['id'],hex=m['color'],surface=family[m['family']]) for m in legacy['materials'] if m['group']=='Character']
config = dict(schema=1, profiles=profiles, colors=colors)
(ROOT/'Tools/CharacterSurfaces/surfaces.json').write_text(json.dumps(config,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
print(f'{len(profiles)} neutral profiles, {len(colors)} independent colors; 32px point tiles, 256x512 anatomy.')
