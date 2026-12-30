"""delta.py make OLD NEW OUT | apply OLD DELTA OUT. Copies what the old file already holds, sends the rest."""
import sys, hashlib, struct, zlib, json
import numpy as np
def cuts(b):
    a = np.frombuffer(b, np.uint8).astype(np.uint64); t = np.random.RandomState(7).randint(0, 2**62, 256, dtype=np.int64).astype(np.uint64)[a]
    h = np.zeros(len(a), np.uint64)
    for k in range(24): h[k:] += t[:len(t)-k] * np.uint64(pow(1099511628211, k, 2**64))
    c = np.nonzero((h >> np.uint64(40)) & np.uint64(1023) == 0)[0] + 1
    return [0] + [int(x) for x in c if x < len(b)] + [len(b)]
def make(old, new):
    o = open(old, 'rb').read(); n = open(new, 'rb').read(); book = {}
    c = cuts(o)
    for a, b in zip(c, c[1:]): book.setdefault(hashlib.md5(o[a:b]).digest(), a)
    ops = []; lit = []; c = cuts(n)
    for a, b in zip(c, c[1:]):
        at = book.get(hashlib.md5(n[a:b]).digest())
        if at is None:
            if ops and ops[-1][0] == -1: ops[-1][1] += b - a
            else: ops.append([-1, b - a])
            lit.append(n[a:b])
        elif ops and ops[-1][0] >= 0 and ops[-1][0] + ops[-1][1] == at: ops[-1][1] += b - a
        else: ops.append([at, b - a])
    head = json.dumps({'ops': ops, 'new': hashlib.md5(n).hexdigest(), 'old': hashlib.md5(o).hexdigest()}).encode()
    return struct.pack('<I', len(head)) + head + b''.join(lit)
def apply(old, delta):
    o = open(old, 'rb').read(); d = open(delta, 'rb').read(); k, = struct.unpack('<I', d[:4]); h = json.loads(d[4:4+k]); p = 4 + k; out = []
    assert hashlib.md5(o).hexdigest() == h['old'], 'old file differs'
    for at, size in h['ops']:
        if at < 0: out.append(d[p:p+size]); p += size
        else: out.append(o[at:at+size])
    n = b''.join(out); assert hashlib.md5(n).hexdigest() == h['new'], 'result differs'; return n
if __name__ == '__main__':
    open(sys.argv[4], 'wb').write((make if sys.argv[1] == 'make' else apply)(sys.argv[2], sys.argv[3]))
