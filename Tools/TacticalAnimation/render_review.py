"""Render Unity BakeMesh output for pose inspection (no replacement animation simulation)."""
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).parent
data = json.loads((ROOT / 'PoseReview.json').read_text())['poses']
W, H = 360, 400
image = Image.new('RGB', (W * 6, H * 2), '#182229')
draw = ImageDraw.Draw(image)
font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 21)
small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 14)

def vec(v): return np.array([v['x'], v['y'], v['z']])
def rotation(q):
    x,y,z,w = q['x'],q['y'],q['z'],q['w']
    return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
                     [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
                     [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])

for col, pose in enumerate(data):
    vertices = np.array([vec(v) for v in pose['vertices']])
    tris = np.array(pose['triangles']).reshape(-1,3)
    for row, camera in enumerate([np.array([2.7,1.9,4.7]), np.array([.8,5,3.7])]):
        back = camera / np.linalg.norm(camera)
        right = np.cross([0,1,0],back); right /= np.linalg.norm(right)
        up = np.cross(back,right)
        matrix = np.array([right,up,back])
        center = np.array([0,.88,0])
        def project(v):
            c = (v - center) @ matrix.T
            return np.stack([c[:,0]*162+col*W+W/2, -c[:,1]*162+row*H+H/2+15,c[:,2]],axis=1)
        faces = []
        light = np.array([.4,.8,.5]); light /= np.linalg.norm(light)
        for tri in tris:
            xyz = vertices[tri]
            normal = np.cross(xyz[1]-xyz[0],xyz[2]-xyz[0]); normal /= max(np.linalg.norm(normal),1e-9)
            p = project(xyz)
            shade = .48+.52*max(0,np.dot(normal,light))
            color = tuple((np.array([191,171,144])*shade).astype(int))
            faces.append((p[:,2].mean(), [tuple(v[:2]) for v in p], color))
        if pose['name'] != 'Interact':
            rot = rotation(pose['weaponRotation']); anchor = vec(pose['weaponPosition'])
            for offset,size in [([0,0,.14],[.065,.075,.34]),([0,-.012,-.11],[.055,.09,.19]),([0,.005,.37],[.027,.027,.18]),([0,-.09,.12],[.045,.13,.065])]:
                v = np.array([[x,y,z] for x in [-1,1] for y in [-1,1] for z in [-1,1]])*np.array(size)/2+offset
                v = v@rot.T+anchor
                for quad in [[0,1,3,2],[4,6,7,5],[0,4,5,1],[2,3,7,6],[0,2,6,4],[1,5,7,3]]:
                    p=project(v[quad]); faces.append((p[:,2].mean(),[tuple(a[:2]) for a in p],(55,69,76)))
        draw.line([(col*W+18,row*H+H-38),(col*W+W-18,row*H+H-38)],fill='#35454e')
        for _,points,color in sorted(faces,key=lambda f:f[0]): draw.polygon(points, fill=color)
        draw.text((col*W+18,row*H+12),pose['name']+(' / 3D' if row==0 else ' / top'),font=font,fill='#e4ebe9')
        if row==0: draw.text((col*W+18,row*H+H-25),f"max foot error: {pose['maximumFootError']*1000:.1f} mm",font=small,fill='#afc5c9')
image.save(ROOT / 'PoseReview.png')
print(ROOT / 'PoseReview.png')
