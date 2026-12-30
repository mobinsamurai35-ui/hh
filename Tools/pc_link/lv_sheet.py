import sys
from PIL import Image
ids=sys.argv[2].split(','); rows=[(i,k) for i in ids for k in 'eq']
W=Image.new('RGB',(3*620,len(rows)*330))
for r,(i,k) in enumerate(rows):
    for c,l in enumerate((1,3,5)):
        im=Image.open('lv_%s_%s_%d.png'%(i,k,l)).convert('RGB');w,h=im.size
        cw=int(w*.78);ch=int(cw*326/616);x=int(w*.11);y=int(h*.05)
        W.paste(im.crop((x,y,x+cw,min(h,y+ch))).resize((616,326)),(c*620,r*330))
W.save(sys.argv[1],quality=87)
