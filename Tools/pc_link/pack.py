"""pack.py OUT.tgz [BASE]: everything under Assets that changed since BASE, ready for unpack2.py on the owner's PC.

BASE is the commit the PC has (default: the one written in Tools/pc_link/ON_PC.txt). After it was unpacked there, write the new commit into ON_PC.txt.
Each file carries the hash the PC should still have: what the owner edited himself is left alone and reported. Models travel whole here; make them
rarely, his internet is paid. One pack may be 25 MB at most. Files that were deleted are only listed: move them away on the PC by hand."""
import sys, json, hashlib, subprocess, tarfile, io, os
here = os.path.dirname(os.path.abspath(__file__)); root = subprocess.run(['git', '-C', here, 'rev-parse', '--show-toplevel'], capture_output=True, text=True).stdout.strip()
base = sys.argv[2] if len(sys.argv) > 2 else open(os.path.join(here, 'ON_PC.txt')).read().split()[0]
git = lambda *a: subprocess.run(['git', '-C', root, *a], capture_output=True, check=True).stdout
names = git('diff', '--name-only', '-z', base, '--', 'Assets').decode().split('\0') + git('ls-files', '-o', '--exclude-standard', '-z', '--', 'Assets').decode().split('\0'); man = {}
with tarfile.open(sys.argv[1], 'w:gz') as t:
    for rel in sorted(set(n for n in names if n and not n.endswith('.meta'))):
        p = os.path.join(root, rel)
        if not os.path.exists(p): print('DELETED, do it by hand:', rel); continue
        old = subprocess.run(['git', '-C', root, 'show', f'{base}:{rel}'], capture_output=True)
        man[rel] = [hashlib.md5(old.stdout).hexdigest() if old.returncode == 0 else None, hashlib.md5(open(p, 'rb').read()).hexdigest()]; t.add(p, rel)
    b = json.dumps(man).encode(); i = tarfile.TarInfo('manifest.json'); i.size = len(b); t.addfile(i, io.BytesIO(b))
print(len(man), 'files', os.path.getsize(sys.argv[1]) // 1024, 'KB')
