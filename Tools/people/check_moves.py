"""Reads finished clips and says what is wrong with them: python3 check_moves.py MOVES.blend [names]
Order of the joints in a blow, elbows and knees past what a body can do, joints that pop, the seam of a loop, the weapon in the body."""
import sys, math, bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=sys.argv[1])
only = sys.argv[2].split(',') if len(sys.argv) > 2 else None
S = bpy.context.scene; FPS = S.render.fps
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); rig.animation_data_create()
B = rig.pose.bones; tips = [b for b in ('Pole',) if b in B]


def yaw(m):
    v = m.to_3x3() @ Vector((1, 0, 0)); return math.atan2(v.y, v.x)


lines = {}
for k in ('Edge', 'Colossus', 'Swift', 'Signhand'):
    o = bpy.data.objects.get('Weapon ' + k)
    if not o: continue
    P = np.array([o.matrix_world @ v.co for v in o.data.vertices]); c = P.mean(0); d = np.linalg.svd(P - c, full_matrices=False)[2][0]
    t = (P - c) @ d; lines[k] = [Vector(c + d * u) for u in np.linspace(t.min(), t.max(), 30)]
rest_pole = B['Pole'].bone.matrix_local.inverted() if 'Pole' in B else None


def through():
    """How deep the weapon is in the trunk, the head or a thigh, taken as round bars."""
    m = B['Pole'].matrix @ rest_pole; deep = 0
    bars = [(B['Hips'].head, B['Chest'].head, .125), (B['Chest'].head, B['Neck'].head, .135), (B['Head'].head, B['Head'].tail, .085), (B['Thigh_L'].head, B['Thigh_L'].tail, .065), (B['Thigh_R'].head, B['Thigh_R'].tail, .065)]
    for q in line:
        q = m @ q
        for a, b, r in bars:
            ab = b - a; u = max(0, min(1, (q - a).dot(ab) / ab.length_squared)); deep = max(deep, r - (q - (a + ab * u)).length)
    return deep


bad = 0
for a in sorted(bpy.data.actions, key=lambda a: a.name):
    if only and a.name not in only: continue
    rig.animation_data.action = a
    if getattr(a, 'slots', None): rig.animation_data.action_slot = a.slots[0]
    f0, f1 = map(int, a.frame_range); n = f1 - f0 + 1
    rest = {k: B[k].bone.matrix_local for k in ('Hips', 'Chest')}
    yaws = {'Hips': [], 'Chest': []}; heads = {k: [] for k in ('Hips', 'Chest', 'Head', 'Hand_L', 'Hand_R', 'Foot_L', 'Foot_R', 'Forearm_L', 'Forearm_R', 'Shin_L', 'Shin_R')}
    bend = {k: [] for k in ('ElbowL', 'ElbowR', 'KneeL', 'KneeR')}; quats = []; inside = []
    weapon = next((k for k in ('Edge', 'Colossus', 'Swift', 'Signhand') if a.name.startswith(k)), None)
    if weapon: line = lines[weapon]
    for f in range(f0, f1 + 1):
        S.frame_set(f)
        for k in yaws: yaws[k].append(yaw(B[k].matrix @ rest[k].inverted()))
        for k in heads: heads[k].append(list(B[k].tail if k.startswith('Hand') else B[k].head))
        for s in 'LR':
            for name, u, l in (('Elbow', 'UpperArm_', 'Forearm_'), ('Knee', 'Thigh_', 'Shin_')):
                bend[name + s].append(math.degrees((B[u + s].tail - B[u + s].head).angle(B[l + s].tail - B[l + s].head)))
        if weapon: inside.append(through())
        quats.append([list(b.matrix.to_quaternion()) for b in B if b.name.split('_')[0] in ('Hips', 'Spine', 'Chest', 'Head', 'UpperArm', 'Forearm', 'Hand', 'Thigh', 'Shin', 'Foot')])
    H = {k: np.array(v) for k, v in heads.items()}; Q = np.array(quats); say = []
    dots = np.abs((Q[1:] * Q[:-1]).sum(2)).clip(0, 1); spin = np.degrees(2 * np.arccos(dots)) * FPS          # Degrees a second.
    jerk = np.abs(np.diff(spin, axis=0)).max() if n > 2 else 0
    if jerk > 1600: 
        i = np.unravel_index(np.abs(np.diff(spin, axis=0)).argmax(), (n - 2, Q.shape[1])); say.append(f"pop {jerk:.0f} deg/s in a frame at {i[0]}/{n}")
    for k, v in bend.items():
        top = 150 if k[0] == 'E' else 152
        if max(v) > top: say.append(f"{k} bent {max(v):.0f}")
    if inside and max(inside) > .02: say.append(f"weapon {max(inside) * 100:.0f} cm in the body at {int(np.argmax(inside))}/{n}, {sum(v > .02 for v in inside)} frames")
    loop = any(a.name.endswith(w) for w in ('Walk', 'Run', 'Idle', 'Stance', 'Sprint', 'WalkArmed', 'RunArmed', 'Talk'))
    if loop:
        gap = max(np.linalg.norm(H[k][0] - H[k][-1]) for k in H) * 1000
        if gap > 2: say.append(f"seam {gap:.1f} mm")
        if a.name.endswith(('Walk', 'Run', 'Armed')):
            h, c = (np.unwrap(yaws[k]) for k in ('Hips', 'Chest')); r = np.corrcoef(h, c)[0, 1]
            say.append(f"hips against chest {r:+.2f}" + ("" if r < -.3 else "  <-- should be opposite"))
    elif n > 20 and any(ch.isdigit() for ch in a.name) or a.name.endswith('Rush') or a.name == 'Heavy':
        lo, hi = int(.20 * n), int(.60 * n)
        def peak(v): return lo + int(np.argmax(np.abs(v[lo:hi])))
        k = np.ones(3) / 3; sm = lambda v: np.convolve(v, k, 'same')
        order = [('hips', peak(sm(np.gradient(np.unwrap(yaws['Hips']))))), ('chest', peak(sm(np.gradient(np.unwrap(yaws['Chest'])))))]
        hand = max(('Hand_L', 'Hand_R'), key=lambda k: np.linalg.norm(np.gradient(H[k] - H['Chest'], axis=0), axis=1)[lo:hi].max())
        order.append(('hand', peak(sm(np.linalg.norm(np.gradient(H[hand] - H['Chest'], axis=0), axis=1)))))
        t = [round((i / (n - 1)) * (n - 1) / FPS * 1000) for _, i in order]; ok = t[0] <= t[1] + 17 and t[1] <= t[2] + 17
        turn = math.degrees(np.ptp(np.unwrap(yaws['Hips'])))
        if turn > 25: say.append(f"hips {t[0]} chest {t[1]} hand {t[2]} ms" + ("" if ok else "  <-- order"))
    flag = [s for s in say if '<--' in s or s.startswith(('weapon', 'pop', 'Elbow', 'Knee', 'seam'))]; bad += bool(flag)
    print(('FIX ' if flag else 'ok  ') + a.name.ljust(14), '; '.join(say), flush=True)
print('clips to fix:', bad)
