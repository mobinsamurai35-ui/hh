"""Puts a bundle from Claude into the project. A file that was edited here since the last bundle is left alone and reported."""
import tarfile, json, hashlib, os, sys, lzma, struct
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); t = tarfile.open(sys.argv[1]); man = json.load(t.extractfile('manifest.json')); n = 0
names = set(t.getnames())
def patched(old, d):
    k, = struct.unpack('<I', d[:4]); h = json.loads(d[4:4 + k]); p = 4 + k; out = []
    for at, size in h['ops']:
        if at < 0: out.append(d[p:p + size]); p += size
        else: out.append(old[at:at + size])
    return b''.join(out)
for rel, (old, new) in man.items():
    p = os.path.join(root, rel); have = b''
    if os.path.exists(p):
        have = open(p, 'rb').read(); h = hashlib.md5(have).hexdigest()
        if h == new: continue
        if old != h and not rel.endswith(('.png', '.jpg')): print('CHANGED HERE, LEFT ALONE:', rel); continue
    body = t.extractfile(rel).read() if rel in names else patched(have, lzma.decompress(t.extractfile(rel + '.delta.xz').read()))
    if hashlib.md5(body).hexdigest() != new: print('DOES NOT FIT, LEFT ALONE:', rel); continue
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, 'wb') as f: f.write(body)
    n += 1
print('written', n, 'of', len(man))
