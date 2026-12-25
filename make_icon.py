# Рисует иконку: синяя плитка и звуковая волна.
import sys
from PIL import Image, ImageDraw
S=1024
g=Image.new('RGB',(1,S))
for y in range(S):
    t=y/S; g.putpixel((0,y),tuple(int(a+(b-a)*t) for a,b in zip((74,166,255),(0,84,205))))
m=Image.new('L',(S,S),0); ImageDraw.Draw(m).rounded_rectangle((56,56,S-56,S-56),212,fill=255)
im=Image.new('RGBA',(S,S)); im.paste(g.resize((S,S)),(0,0),m); d=ImageDraw.Draw(im)
def bars(d,hs,w,p):
    x=S/2-(len(hs)-1)*p/2
    for h in hs: d.rounded_rectangle((x-w/2,S/2-h/2,x+w/2,S/2+h/2),w/2,fill='white'); x+=p
sm=im.copy(); bars(d,(130,300,520,380,210,110),64,112); bars(ImageDraw.Draw(sm),(260,560,360),110,200)
im.resize((256,256),Image.LANCZOS).save(sys.argv[1],sizes=[(16,16),(20,20),(24,24),(32,32),(48,48),(64,64),(256,256)],append_images=[sm.resize((n,n),Image.LANCZOS) for n in (16,20,24)])
im.resize((256,256),Image.LANCZOS).save(sys.argv[1].replace(".ico",".png"))
