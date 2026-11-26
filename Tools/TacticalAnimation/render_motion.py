"""Create an animated review from actual Unity BakeMesh samples."""
import gzip
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).parent
review = json.loads(gzip.decompress((ROOT / 'MotionReview.json.gz').read_bytes()))
triangles = np.array(review['triangles']).reshape(-1, 3)
font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 18)
small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 13)
W, H = 320, 350
camera = np.array([2.1, 4.8, 6.0]); back = camera / np.linalg.norm(camera)
right = np.cross([0, 1, 0], back); right /= np.linalg.norm(right)
up = np.cross(back, right); matrix = np.array([right, up, back])
light = np.array([.4, .8, .5]); light /= np.linalg.norm(light)
center = np.array([0, .87, .02])

def vector(v): return np.array([v['x'], v['y'], v['z']])
def rotation(q):
    x, y, z, w = q['x'], q['y'], q['z'], q['w']
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                     [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])

frames = []
for frame_index in range(len(review['clips'][0]['frames'])):
    image = Image.new('RGB', (W*4, H*2), '#182229'); draw = ImageDraw.Draw(image)
    for clip_index, clip in enumerate(review['clips']):
        col, row = clip_index % 4, clip_index // 4
        frame = clip['frames'][frame_index]
        vertices = np.array(frame['vertices']).reshape(-1, 3) / 10000.0
        def project(v):
            p = (v-center) @ matrix.T
            return np.stack([p[...,0]*153+col*W+W/2, -p[...,1]*153+row*H+H/2+18, p[...,2]], axis=-1)
        xyz = vertices[triangles]
        normals = np.cross(xyz[:,1]-xyz[:,0], xyz[:,2]-xyz[:,0])
        normals /= np.maximum(np.linalg.norm(normals, axis=1)[:,None], 1e-10)
        shade = .48+.52*np.maximum(0, normals@light)
        colors = (shade[:,None]*np.array([191,171,144])).astype(np.uint8)
        projected = project(xyz)
        faces = [(p[:,2].mean(), p[:,:2], tuple(int(c) for c in color)) for p,color in zip(projected,colors)]
        if frame['weaponVisible']:
            rot, anchor = rotation(frame['weaponRotation']), vector(frame['weaponPosition'])
            for offset,size in [([0,0,.14],[.065,.075,.34]),([0,-.012,-.11],[.055,.09,.19]),([0,.005,.37],[.027,.027,.18]),([0,-.09,.12],[.045,.13,.065])]:
                v = np.array([[x,y,z] for x in [-1,1] for y in [-1,1] for z in [-1,1]])*np.array(size)/2+offset
                v = v@rot.T+anchor
                for quad in [[0,1,3,2],[4,6,7,5],[0,4,5,1],[2,3,7,6],[0,2,6,4],[1,5,7,3]]:
                    p=project(v[quad]); faces.append((p[:,2].mean(),p[:,:2],(55,69,76)))
        for _,points,color in sorted(faces,key=lambda item:item[0]): draw.polygon([tuple(p) for p in points],fill=color)
        draw.text((col*W+14,row*H+10),clip['name'],font=font,fill='#e4ebe9')
        draw.line([(col*W+15,row*H+H-26),(col*W+W-15,row*H+H-26)],fill='#35454e')
        draw.text((col*W+15,row*H+H-21),f'Unity BakeMesh / {frame_index/review["fps"]:.2f}s',font=small,fill='#9db5bd')
    if frame_index in [12,24,36]: image.save(ROOT / f'MotionReview_{frame_index}.png')
    frames.append(image.quantize(colors=128))
frames[0].save(ROOT / 'MotionReview.gif', save_all=True, append_images=frames[1:], duration=round(1000/review['fps']), loop=0, optimize=False, disposal=2)
print(ROOT / 'MotionReview.gif')
