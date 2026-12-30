import sys,glob
from PIL import Image
out,pats=sys.argv[1],sys.argv[2:]
f=[x for p in pats for x in sorted(glob.glob(p))]
n=3; W=Image.new('RGB',(n*620,((len(f)+n-1)//n)*300))
for i,x in enumerate(f):
    im=Image.open(x).convert('RGB');w,h=im.size
    cw=int(w*.72);ch=int(cw*296/616);X=(w-cw)//2;y=int(h*.18)
    W.paste(im.crop((X,y,X+cw,y+ch)).resize((616,296)).point(lambda v:min(255,int(v*1.35+6))),((i%n)*620,(i//n)*300))
W.save(out,quality=87); print(f)
