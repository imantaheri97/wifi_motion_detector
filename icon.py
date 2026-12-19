# SPDX-License-Identifier: MIT
from PIL import Image, ImageDraw
import math
im=Image.new('RGBA',(2048,2048))
p=ImageDraw.Draw(im)
p.rounded_rectangle((0,0,2047,2047),radius=480,fill='#121b30')
def stroke(coords,width,color):
    xy=[(round(x*8),round(y*8)) for x,y in coords]
    p.line(xy,fill=color,width=width*8,joint='curve')
    for x,y in [xy[0],xy[-1]]:
        r=4*width
        p.ellipse((x-r,y-r,x+r,y+r),fill=color)
for r,c in [(118,'#ff9535'),(86,'#ffca66')]:
    stroke([(128+r*math.sin(i/100),155-r*math.cos(i/100)) for i in range(-78,79)],16,c)
stroke([(36,182),(75,182),(112,114),(128,88),(183,182),(220,182)],18,'#ffe2a1')
stroke([(128,176),(128,176)],29,'#ff9d36')
im=im.resize((1024,1024),Image.Resampling.LANCZOS)
im.save('Astra.png')
im.save('Astra.ico',sizes=[(i,i) for i in (16,24,32,48,64,128,256)])
