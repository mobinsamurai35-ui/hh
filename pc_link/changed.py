import os,hashlib,json,shutil,sys
A='/home/claude/lamplit/'; st='/home/claude/sent.json'
try: sent=json.load(open(st))
except: sent={}
out=[]
B='/home/claude/hh/'
for r,_,fs in os.walk(A+'Assets'):
    for f in fs:
        if f.endswith('.meta'): continue
        p=os.path.join(r,f); rel=os.path.relpath(p,A); h=hashlib.md5(open(p,'rb').read()).hexdigest()
        old=sent.get(rel)
        if old is None and os.path.exists(B+rel) : old=hashlib.md5(open(B+rel,'rb').read()).hexdigest()
        if old!=h: out.append((rel,h,os.path.getsize(p)))
for x in out: print(x[0],x[2])
if len(sys.argv)>1:
    for x in out: sent[x[0]]=x[1]
    json.dump(sent,open(st,'w'))
