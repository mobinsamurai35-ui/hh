import sys
from PIL import Image
t=int(sys.argv[2]) if len(sys.argv)>2 else 1
c=[(i,k) for i in ['human','flicker','kitewright','reefbound','palimpsest','tollwarden','stillheron','orrery','oldnight'] for k in 'eq'][1:]+[('SASD','e')]
W=Image.new('RGB',(3*620,6*330))
for n,(i,k) in enumerate(c):
    im=Image.open('el_%s_%s_%d.png'%(i,k,t)).convert('RGB');w,h=im.size
    cw=int(w*.80);ch=int(cw*326/616);x=int(w*.08);y=int(h*.06)
    W.paste(im.crop((x,y,x+cw,min(h,y+ch))).resize((616,326)),((n%3)*620,(n//3)*330))
W.save(sys.argv[1],quality=88)
