"""pack2.py OUT.tgz [skip ...]: like pack.py, but models go as the difference to what the PC has. Needs unpack2.py there."""
import sys, json, hashlib, subprocess, tarfile, io, os, lzma, shutil
sys.path.insert(0, '/home/claude'); import delta
A='/home/claude/lamplit/'; st='/home/claude/sent.json'; last='/home/claude/lastsent/'; B='/home/claude/hh/'
sent=json.load(open(st)); skip=sys.argv[2:]; man={}
out=subprocess.run([sys.executable,'/home/claude/changed.py'],capture_output=True,text=True).stdout.splitlines()
f=[{'id':lzma.FILTER_LZMA2,'preset':6,'dict_size':1<<26}]
with tarfile.open(sys.argv[1],'w:gz') as t:
    for l in out:
        rel=l.rsplit(' ',1)[0]
        if any(rel.startswith(s) for s in skip): continue
        old=sent.get(rel) or (hashlib.md5(open(B+rel,'rb').read()).hexdigest() if os.path.exists(B+rel) else None)
        new=hashlib.md5(open(A+rel,'rb').read()).hexdigest(); man[rel]=[old,new]
        if rel.endswith('.fbx') and os.path.exists(last+rel) and hashlib.md5(open(last+rel,'rb').read()).hexdigest()==old:
            b=lzma.compress(delta.make(last+rel,A+rel),format=lzma.FORMAT_XZ,filters=f); i=tarfile.TarInfo(rel+'.delta.xz'); i.size=len(b); t.addfile(i,io.BytesIO(b))
        else: t.add(A+rel,rel)
        if rel.endswith('.fbx'): os.makedirs(os.path.dirname(last+rel),exist_ok=True); shutil.copy(A+rel,last+rel)
        sent[rel]=new
    b=json.dumps(man).encode(); i=tarfile.TarInfo('manifest.json'); i.size=len(b); t.addfile(i,io.BytesIO(b))
json.dump(sent,open(st,'w')); print(len(man),os.path.getsize(sys.argv[1])//1024,'KB',list(man))
