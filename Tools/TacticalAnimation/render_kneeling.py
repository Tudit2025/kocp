"""Side and oblique views of the actual baked half-kneeling mesh."""
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).parent
pose = next(p for p in json.loads((ROOT / 'PoseReview.json').read_text())['poses'] if p['name'] == 'Crouch')
vertices = np.array([[v['x'], v['y'], v['z']] for v in pose['vertices']])
triangles = np.array(pose['triangles']).reshape(-1, 3)
W, H = 480, 430
image = Image.new('RGB', (W*2, H), '#182229'); draw = ImageDraw.Draw(image)
font = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 22)
small = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 15)
light = np.array([-.5, .8, .5]); light /= np.linalg.norm(light)
q = pose['weaponRotation']; x,y,z,w = q['x'],q['y'],q['z'],q['w']
weapon_rotation = np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
    [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)], [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
weapon_position = np.array([pose['weaponPosition'][axis] for axis in ['x','y','z']])
for col, camera in enumerate([np.array([-5., 1.5, .1]), np.array([-3.5, 2.5, 4.])]):
    back = camera / np.linalg.norm(camera); right = np.cross([0,1,0], back); right /= np.linalg.norm(right)
    up = np.cross(back, right); matrix = np.array([right,up,back])
    def project(points):
        v = (points - [0,.60,-.06]) @ matrix.T
        return np.stack([v[:,0]*205+col*W+W/2,-v[:,1]*205+H/2+20,v[:,2]],axis=1)
    floor = np.array([[-.65,0,-.85],[-.65,0,.7],[.65,0,.7],[.65,0,-.85]])
    draw.polygon([tuple(p[:2]) for p in project(floor)], fill='#2c3b42')
    faces = []
    for tri in triangles:
        xyz=vertices[tri]; normal=np.cross(xyz[1]-xyz[0],xyz[2]-xyz[0]); normal/=max(np.linalg.norm(normal),1e-9)
        shade=.48+.52*max(0,np.dot(normal,light)); p=project(xyz)
        faces.append((p[:,2].mean(),[tuple(v[:2]) for v in p],tuple((np.array([191,171,144])*shade).astype(int))))
    for offset,size in [([0,0,.14],[.065,.075,.34]),([0,-.012,-.11],[.055,.09,.19]),([0,.005,.37],[.027,.027,.18]),([0,-.09,.12],[.045,.13,.065])]:
        cube = np.array([[x,y,z] for x in [-1,1] for y in [-1,1] for z in [-1,1]])*np.array(size)/2+offset
        cube = cube @ weapon_rotation.T + weapon_position
        for quad in [[0,1,3,2],[4,6,7,5],[0,4,5,1],[2,3,7,6],[0,2,6,4],[1,5,7,3]]:
            p=project(cube[quad]); faces.append((p[:,2].mean(),[tuple(v[:2]) for v in p],(55,69,76)))
    for _,points,color in sorted(faces,key=lambda f:f[0]): draw.polygon(points,fill=color)
    draw.text((col*W+18,14), 'Half kneel / '+('side' if col==0 else 'oblique'),font=font,fill='#e4ebe9')
    draw.text((col*W+18,H-30),'Right knee down / left foot forward',font=small,fill='#afc5c9')
image.save(ROOT / 'KneelingReview.png')
print(ROOT / 'KneelingReview.png')
