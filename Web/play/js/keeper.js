// Kian, and the shape he can borrow from the Tollwarden once it is free.
import * as T from 'three';
import { Body } from './body.js';
import { turn } from './fighters.js';

const FORM = {
  kian: { r: .36, reach: 2.75, walk: 1.45, run: 5.0, sprint: 7.4, power: 1, clips: [['Attack1', 1.55, 17], ['Attack2', 1.50, 20], ['Attack3', 1.42, 32]], heavy: ['Heavy', 1.36, 52], dodge: [.50, 8.6], arc: 1.35, step: .98 },
  toll: { r: .95, reach: 4.0, walk: 1.9, run: 5.6, sprint: 7.0, power: 2.4, clips: [['Attack1', .82, 17], ['Attack2', .82, 17], ['Attack3', .78, 27]], heavy: ['Heavy', .66, 52], dodge: [.55, 7.6], arc: 1.6, step: 1.7 },
};

// Ways to fight: the weapon he holds, its own moves, speed and weight. Keys 1 to 6.
export const WAYS = [
  { id: 'Edge', name: 'رونین', what: 'شمشیر بلند، تیز و سریع', reach: 2.7, cost: 12, combo: [['Edge1', 1.45, 18], ['Edge2', 1.45, 19], ['Edge3', 1.35, 28]], heavy: ['Edge4', 1.30, 54] },
  { id: 'Colossus', name: 'تایتان', what: 'پتک سنگین، آهسته و کوبنده', reach: 3.0, cost: 20, combo: [['Colossus1', 1.35, 34], ['Colossus2', 1.35, 38]], heavy: ['Colossus3', 1.35, 84] },
  { id: 'Swift', name: 'فانتوم', what: 'دو خنجر، پنج ضربهٔ پشت هم', reach: 2.3, cost: 7, combo: [['Swift1', 1.45, 9], ['Swift2', 1.45, 9], ['Swift3', 1.45, 10], ['Swift4', 1.40, 13]], heavy: ['Swift5', 1.30, 36] },
  { id: 'Signhand', name: 'شینوبی', what: 'تیغ کوتاه و دستی که نشان می‌نویسد', reach: 2.4, cost: 10, combo: [['Signhand1', 1.5, 12], ['Signhand2', 1.5, 14]], heavy: ['Signhand3', 1.35, 34] },
  { id: 'Brawler', name: 'برسرکر', what: 'مشت آهنی، نزدیک و خشن', reach: 2.1, cost: 10, combo: [['Brawler1', 1.45, 13], ['Brawler2', 1.45, 16], ['Brawler3', 1.40, 20]], heavy: ['Brawler4', 1.30, 50] },
  { id: '', name: 'احضارگر', what: 'چوب فانوس', reach: 2.75, cost: 13, combo: [['Attack1', 1.55, 17], ['Attack2', 1.50, 20], ['Attack3', 1.42, 32]], heavy: ['Heavy', 1.36, 52] },
];

export class Keeper {
  constructor(G, x, z) {
    this.G = G; this.p = new T.Vector3(x, 0, z); this.v = new T.Vector3(); this.yaw = Math.PI; this.max = { hp: 100, st: 100, light: 100 }; this.hp = 100; this.st = 100; this.light = 60; this.sips = 4; this.state = 'move'; this.t = 0; this.idle = 0; this.want = null; this.wantT = 0; this.combo = 0; this.stepD = 0; this.push = new T.Vector3(); this.form = 'kian'; this.formT = 0;
    this.kian = new Body('kian', { glow: [1, .36, .07] }); G.scene.add(this.kian.root); this.toll = new Body('tollwarden', { scale: 1.12, glow: [1, .36, .07] }); this.toll.show(false); this.toll.gone.value = 1; G.scene.add(this.toll.root); this.b = this.kian; this.b.play('Idle'); this.arms = []; this.kian.root.traverse(o => { const m = /^(Weapon|Worn)_(\w+)$/.exec(o.name.replace(/ /g, '_')); if (m) this.arms.push([o, WAYS.findIndex(w => w.id && m[2].startsWith(w.id)), m[1] === 'Worn']); if (o.name.replace(/ /g, '_') === 'Kian_Pole') this.pole = o; }); this.way = 0;
    // The lantern hangs from the belt and the crook is the weapon; both places are measured from the model itself.
    this.kian.root.updateMatrixWorld(true); const part = n => { let r = null; this.kian.root.traverse(o => { if (o.isMesh && o.name.replace(/_/g, ' ') === n) r = o; }); return r; }, fix = (mesh, bone, p) => { const o = new T.Object3D(); o.position.copy(p).applyMatrix4(mesh.skeleton.boneInverses[mesh.skeleton.bones.indexOf(this.kian.bones[bone])]); this.kian.bones[bone].add(o); return o; };
    const lamp = part('Kian Lantern'), pole = part('Kian Pole'), q = pole.geometry.attributes.position, ends = [new T.Vector3(0, 9, 0), new T.Vector3(0, -9, 0)], v = new T.Vector3(); for (let i = 0; i < q.count; i++) { v.fromBufferAttribute(q, i); if (v.y < ends[0].y) ends[0].copy(v); if (v.y > ends[1].y) ends[1].copy(v); }
    this.lamp = fix(lamp, 'Hips', new T.Box3().setFromBufferAttribute(lamp.geometry.attributes.position).getCenter(new T.Vector3())); this.tip = fix(pole, 'Pole', ends[1]); this.grip = fix(pole, 'Pole', ends[0].clone().lerp(ends[1], .62)); this.tp = new T.Vector3(); this.tip0 = this.tip.position.clone(); this.dress(true);
    this.glow = new T.PointLight(0xff9a48, 9, 13, 1.7); G.scene.add(this.glow); this.flame = new T.Sprite(new T.SpriteMaterial({ map: G.spark, color: new T.Color(3.2, 1.25, .3), transparent: true, blending: T.AdditiveBlending, depthWrite: false, fog: false })); this.flame.scale.setScalar(.26); G.scene.add(this.flame); this.lp = new T.Vector3(); this.gp = new T.Vector3();
  }
  get way_() { return WAYS[this.way]; }
  take_up(i) { if (i === this.way || this.dead || this.state === 'attack') return; this.way = i; this.combo = 0; this.armedT = 4; this.dress(true); const { G } = this; G.sparks.burst(this.chest(), 26, { speed: 2, up: 1, box: .7, size: .05, life: .7, color: [5, 2.2, .5] }); G.sound('swing', { gain: .4, rate: .8 }); G.hud.say('', this.way_.name + '  -  ' + this.way_.what); }
  dress(force) { const out = this.armedT > 0; if (!force && out === this.drawn) return; this.drawn = out; const long = [1.09, .86, .43, .64, 0, 0][this.way], g = this.grip.position; this.tip.position.copy(long ? g.clone().add(this.tip0.clone().sub(g).setLength(long)) : this.tip0); if (this.pole) this.pole.visible = this.way === 5; for (const [o, w, worn] of this.arms) o.visible = w === this.way && (w === 4 || worn !== out); }
  get f() { return FORM[this.form]; } get dead() { return this.state === 'dead'; }
  set(s) { this.state = s; this.t = 0; }
  ask(k) { this.want = k; this.wantT = .32; }
  pay(n) { if (this.st <= 0) return false; this.st = Math.max(-18, this.st - n); this.idle = .55; return true; }
  aim(range = 5) { // the foe you most likely mean
    const { G } = this; if (G.locked) return G.locked; const s = G.stick, a = s.m > .2 ? s.a : this.yaw; let best = null, bs = 1e9;
    for (const f of G.foes) { if (!f.alive) continue; const dx = f.p.x - this.p.x, dz = f.p.z - this.p.z, d = Math.hypot(dx, dz) - f.k.r; if (d > range) continue; let o = Math.abs(((Math.atan2(dx, dz) - a + Math.PI) % 6.2832 + 6.2832) % 6.2832 - Math.PI); if (o > 1.7) continue; const q = d + o * 1.6; if (q < bs) { bs = q; best = f; } } return best;
  }
  swing(heavy) {
    const { G, f } = this; const W = this.form === 'kian' ? this.way_ : null; if (!this.pay(W ? (heavy ? W.cost * 2 : W.cost) : heavy ? 27 : 13)) return; const set = W ? W.combo : f.clips, [c, sp, dmg] = heavy ? (W || f).heavy : set[this.combo % set.length]; this.reach = W ? W.reach : f.reach; this.heavy = heavy; this.dmg = dmg * f.power; this.clip = c; this.len = this.b.length(c) / sp; this.at = .42; this.walk = this.form === 'kian' ? G.travel.kian[c] : null; this.last = 0; this.armedT = 5; this.told = this.struck = false; this.target = this.aim(heavy ? 6 : 5); const s = G.stick; if (!this.target && s.m > .2) this.face = s.a; else this.face = null;
    if (this.walk) { const T0 = this.target, need = T0 ? Math.hypot(T0.p.x - this.p.x, T0.p.z - this.p.z) - T0.k.r - this.reach * .50 : 9; this.stretch = Math.max(.12, Math.min(1.45, need / this.along(.46))); if (need > 8) this.stretch = 1; }
    this.combo = heavy ? 0 : this.combo + 1; this.set('attack'); this.b.play(c, { once: true, speed: sp, fade: .09 });
  }
  along(u) { const w = this.walk, x = Math.max(0, Math.min(.9999, u)) * (w.length - 1), i = x | 0; return w[i] + (w[i + 1] - w[i]) * (x - i); }
  dodge() {
    const { G } = this; if (!this.pay(20)) return; const s = G.stick; this.dir = s.m > .2 ? s.a : this.yaw + Math.PI; if (s.m > .2) this.yaw = s.a; this.set('dodge'); const [t] = this.f.dodge; this.b.play(this.armedT > 0 && this.form === 'kian' && this.way !== 4 ? 'DodgeArmed' : 'Dodge', { once: true, speed: this.b.length('Dodge') / t, fade: .05 }); G.sound('dodge', { gain: .6, rate: this.form === 'toll' ? .7 : 1 }); this.combo = 0; G.dust(this.p, 7);
  }
  cast() { const { G } = this; if (this.light < 34) { G.hud.need('light'); return; } this.light -= 34; const t = this.aim(12); if (t) this.yaw = Math.atan2(t.p.x - this.p.x, t.p.z - this.p.z); this.len = this.b.clips.Cast ? .86 : .9; this.told = false; this.set('cast'); this.b.play(this.b.clips.Cast ? 'Cast' : 'Attack3', { once: true, speed: this.b.length(this.b.clips.Cast ? 'Cast' : 'Attack3') / this.len, fade: .08 }); }
  sip() { const { G } = this; if (this.sips <= 0 || this.hp >= this.max.hp || this.form !== 'kian') return; this.sips--; this.set('sip'); this.told = false; this.b.play('Kindle', { once: true, speed: 2.6, fade: .12 }); G.sound('kindle', { gain: .5, rate: 1.3 }); }
  become() {
    const { G } = this; if (!G.freed) return; if (this.form === 'kian') { if (this.light < 50) { G.hud.need('light'); return; } } this.shift(this.form === 'kian' ? 'toll' : 'kian');
  }
  shift(to) { const { G } = this; if (this.form === to) return; this.old = this.b; this.form = to; this.b = this[to]; this.b.show(true); this.b.gone.value = 1; this.shiftT = 0; this.b.play('Idle', { fade: 0 }); this.set('move'); G.sound('awaken', { gain: 1, rate: to === 'toll' ? .8 : 1.2 }); G.shake(.3); G.sparks.burst(this.chest(), 120, { speed: 5, up: 2, box: 1.6, size: .09, life: 1.1, color: [6, 2, .35] }); G.dust(this.p, 26, 1.4); if (to === 'toll') G.hud.say('', 'تول‌واردن در تو بیدار شد'); }
  chest() { return new T.Vector3(this.p.x, this.p.y + (this.form === 'toll' ? 1.9 : 1.25), this.p.z); }
  take(n, from, heavy) {
    const { G } = this; if (this.dead || G.over) return; if (this.state === 'dodge' && this.t < .36) { G.hud.edge(); this.light = Math.min(100, this.light + 4); return; }
    const a = Math.atan2(from.p.x - this.p.x, from.p.z - this.p.z), front = Math.cos(a - this.yaw) > .1, mid = this.chest().lerp(from.chest(), .4);
    if (this.state === 'guard' && front) {
      if (this.t < .22) { G.sound('parry', { gain: 1 }); G.stop(.12); G.shake(.18); G.sparks.burst(mid, 60, { speed: 9, up: 1, size: .06, life: .45, color: [7, 4, 1.6] }); this.light = Math.min(100, this.light + 18); from.poise = from.k.boss ? from.poise - 70 : 0; from.take(6, this.p, { poise: 1, push: 5 }); return; }
      this.st -= n * 1.3; this.idle = .8; this.hp -= n * .18; G.sound('hit', { gain: .5, rate: .7 }); G.sparks.burst(mid, 16, { speed: 5, size: .045 }); this.push.set(-Math.sin(a) * 3.4, 0, -Math.cos(a) * 3.4); G.shake(.1); if (this.st > 0) { if (this.hp <= 0) this.fall(); return; } n *= .5;
    }
    this.hp -= n / (this.form === 'toll' ? 2.2 : 1); this.b.flash(.34, .03, .015); G.sound('hurt', { gain: .9 }); G.sound('hit', { gain: .7 }); G.shake(heavy ? .42 : .25); G.stop(.06); G.hud.hurt(n); G.sparks.burst(mid, 18, { speed: 4, color: [3, .4, .2], size: .05 }); this.push.set(-Math.sin(a) * (heavy ? 7 : 3.6), 0, -Math.cos(a) * (heavy ? 7 : 3.6));
    if (this.hp <= 0) { this.fall(); return; }
    if (this.form === 'toll' || (this.state === 'attack' && this.heavy && !heavy)) return; G.cancelKindle(); this.set('hit'); this.len = heavy ? .62 : .42; this.armedT = 5; this.b.play(this.form === 'kian' && this.way !== 4 ? 'HitArmed' : 'Hit', { once: true, fade: .05, speed: this.b.length('Hit') / this.len }); this.combo = 0;
  }
  fall() { const { G } = this; this.hp = 0; if (this.form === 'toll') { this.hp = 35; this.shift('kian'); return; } this.set('dead'); this.b.play('Death', { once: true, fade: .1 }); G.sound('fall', { gain: 1 }); G.died(); }
  strike() {
    const { G, f } = this, face = new T.Vector3(Math.sin(this.yaw), 0, Math.cos(this.yaw)); let any = 0; const giant = this.form === 'toll';
    for (const e of G.foes) { if (!e.alive) continue; const dx = e.p.x - this.p.x, dz = e.p.z - this.p.z, d = Math.hypot(dx, dz); if (d > this.reach + e.k.r) continue; const o = Math.abs(((Math.atan2(dx, dz) - this.yaw + Math.PI) % 6.2832 + 6.2832) % 6.2832 - Math.PI); if (o > (this.heavy ? 1.0 : f.arc) && d > e.k.r + .5) continue;
      const crit = e.state === 'hit' ? 1.35 : 1; if (e.take(this.dmg * crit * (.92 + Math.random() * .16), this.p, { poise: this.heavy ? 46 * f.power : 17 * f.power, push: this.heavy ? 7 : 3.4 })) { any++; const at = e.chest().lerp(this.chest(), .35 * e.k.r); G.sparks.burst(at, this.heavy ? 44 : 22, { speed: this.heavy ? 9 : 6.5, up: 1.4, size: .055, life: .5, dir: { x: face.x * .8 + face.z * .5, y: .2, z: face.z * .8 - face.x * .5 }, spread: .55, color: e.k.glow.map(v => 1 + v * 5) }); } }
    if (any) { G.stop(this.heavy ? .15 : this.combo % 3 === 0 ? .12 : .075); G.shake(this.heavy ? .42 : .2); G.punch = this.heavy ? 6.5 : this.combo % 3 === 0 ? 5 : 3; G.kick = (this.combo % 2 ? 1 : -1) * (this.heavy ? .05 : .026); if (!G.foes.some(e => e.alive && e.state !== 'idle')) G.slow = .55; G.sound(this.heavy ? 'hit_heavy' : 'hit', { gain: .95, rate: giant ? .7 : 1 }); this.light = Math.min(100, this.light + (this.heavy ? 7 : 4) * (giant ? 0 : 1)); }
    if (this.heavy || giant) { const at = this.p.clone().addScaledVector(face, f.reach * .62); G.dust(at, giant ? 36 : 16, giant ? 1.7 : 1); if (giant) { G.shake(.3); G.sound('hit_heavy', { gain: .7, rate: .55 }); G.sparks.burst(at, 40, { speed: 7, up: 3, size: .07, life: .8 }); } }
  }
  update(dt) {
    const { G, f } = this, s = G.stick; this.t += dt; this.wantT -= dt; if (this.wantT <= 0) this.want = null; this.idle -= dt; let speed = 0, dir = this.yaw, spin = 0; const open = this.state === 'move' || this.state === 'guard', late = this.state === 'attack' && this.t > this.len * (this.form === 'kian' ? .56 : .60); this.armedT = Math.max(0, (this.armedT || 0) - dt); if (G.foes.some(e => e.alive && e.state !== 'idle' && e.p.distanceTo(this.p) < 17)) this.armedT = Math.max(this.armedT, 3); const armed = this.form === 'kian' && this.armedT > 0, w0 = this.way_.id; this.dress();
    if (this.want && !G.over) {
      const w = this.want; if (open || late || (this.state === 'cast' && this.t > this.len * .7)) { this.want = null; if (this.t > .75 && open) this.combo = 0; if (w === 'light') this.swing(false); else if (w === 'heavy') this.swing(true); else if (w === 'dodge') this.dodge(); else if (w === 'cast') this.cast(); else if (w === 'sip') this.sip(); else if (w === 'form') this.become(); }
      else if (w === 'dodge' && this.state === 'attack' && this.t < this.len * .18) { this.want = null; this.dodge(); } else if (w === 'dodge' && this.state === 'kindle') { this.want = null; G.cancelKindle(); this.dodge(); }
    }
    if (this.state === 'move' || this.state === 'guard') {
      const guard = G.keys.guard && this.st > 0 && this.form === 'kian'; if (guard && this.state === 'move') { this.set('guard'); this.b.play('Guard', { fade: .08 }); } if (!guard && this.state === 'guard') this.set('move');
      const run = G.keys.sprint && this.st > 0 && s.m > .5 && !guard; speed = s.m < .12 ? 0 : guard ? 1.3 : run ? f.sprint : s.m < .55 || G.keys.walk ? f.walk : f.run; if (run && speed) { this.st -= dt * 11; this.idle = .3; }
      if (speed) { dir = s.a; const t = G.locked && !run ? Math.atan2(G.locked.p.x - this.p.x, G.locked.p.z - this.p.z) : dir; spin = (G.locked && !run ? 9 : 11); this.yaw = turn(this.yaw, G.locked && !run && guard ? t : dir, dt * spin); } else if (G.locked) this.yaw = turn(this.yaw, Math.atan2(G.locked.p.x - this.p.x, G.locked.p.z - this.p.z), dt * 8);
      if (this.state === 'move') { const r = Math.hypot(this.v.x, this.v.z), g = this.form === 'toll'; if (r < .35) this.b.play(armed ? w0 + 'Stance' : 'Idle', { fade: .20 }); else if (r < 2.7) this.b.play(armed ? (w0 ? w0 + 'Walk' : 'WalkArmed') : 'Walk', { speed: g ? .62 : Math.max(.6, r / 1.45), fade: .18 }); else if (r < 6.3 || !this.b.clips.Sprint) this.b.play(armed ? (w0 ? w0 + 'Run' : 'RunArmed') : 'Run', { speed: g ? .62 : r / 5, fade: .16 }); else this.b.play('Sprint', { speed: r / 7.4, fade: .18 }); }
    } else if (this.state === 'attack') {
      const at = this.t / this.len, T0 = this.target; if (at < this.at) { const a = T0 && T0.alive ? Math.atan2(T0.p.x - this.p.x, T0.p.z - this.p.z) : this.face; if (a !== null && a !== undefined) this.yaw = turn(this.yaw, a, dt * 13); } dir = this.yaw;
      if (this.walk) { const u = this.along(at), m = (u - this.last) * this.stretch; this.last = u; speed = 0; this.v.set(0, 0, 0); this.p.x += Math.sin(this.yaw) * m; this.p.z += Math.cos(this.yaw) * m; }
      else if (at > this.at * .45 && at < this.at * 1.1) { const d = T0 && T0.alive ? Math.hypot(T0.p.x - this.p.x, T0.p.z - this.p.z) - T0.k.r - f.reach * .52 : 9; speed = d < .1 ? 0 : (this.heavy ? 5.4 : 3.6); }
      if (!this.told && at > this.at * .74) { this.told = true; G.sound(this.heavy ? 'swing_heavy' : 'swing', { gain: .75, rate: this.form === 'toll' ? .68 : 1 }); } if (!this.struck && at >= this.at) { this.struck = true; this.strike(); } if (at >= .97 || (late && s.m > .3 && at > .74)) this.set('move');
    } else if (this.state === 'dodge') { const [t, v] = f.dodge; dir = this.dir; speed = v * Math.max(.15, 1 - (this.t / t) ** 2 * .85); if (this.t > t) this.set('move'); }
    else if (this.state === 'cast') { if (!this.told && this.t > this.len * .42) { this.told = true; G.wave.fire(this.p, this.yaw); G.wavePower = f.power; G.sound('fire', { gain: .8, rate: .8 }); G.sound('swing_heavy', { gain: .6, rate: .6 }); G.shake(.2); } if (this.t > this.len) this.set('move'); }
    else if (this.state === 'sip') { if (!this.told && this.t > .5) { this.told = true; this.hp = Math.min(this.max.hp, this.hp + 48); G.sparks.burst(this.chest(), 40, { speed: 1.4, up: 1.6, box: .9, size: .06, life: 1, color: [5, 2.6, .7] }); G.hud.heal(); } if (this.t > .95) this.set('move'); }
    else if (this.state === 'hit') { if (this.t > this.len) this.set('move'); }
    else if (this.state === 'kindle') { const l = G.lampNear; if (l) this.yaw = turn(this.yaw, Math.atan2(l.p.x - this.p.x, l.p.z - this.p.z), dt * 6); }
    const k = this.state === 'dodge' ? 1 : Math.min(1, dt * (speed ? 11 : 14)); this.v.x += (Math.sin(dir) * speed - this.v.x) * k; this.v.z += (Math.cos(dir) * speed - this.v.z) * k; if (this.state === 'dead' || this.state === 'kindle') this.v.multiplyScalar(Math.exp(-dt * 12)); this.push.multiplyScalar(Math.exp(-dt * 8));
    this.p.addScaledVector(this.v, dt).addScaledVector(this.push, dt); for (const e of G.foes) if (e.alive) { const dx = this.p.x - e.p.x, dz = this.p.z - e.p.z, d = Math.hypot(dx, dz) || .01, m = f.r + e.k.r; if (d < m && this.state !== 'dodge') { this.p.x += dx / d * (m - d); this.p.z += dz / d * (m - d); } } G.collide(this.p, f.r); G.bound(this.p);
    this.p.y += (G.world.ground.at(this.p.x, this.p.z) - this.p.y) * Math.min(1, dt * 16); const r = Math.hypot(this.v.x, this.v.z); if (this.state === 'move' || this.state === 'guard') { this.stepD += r * dt; const l = this.form === 'toll' ? 1.9 : r > 6 ? 1.95 : r > 3 ? 1.5 : .76; if (this.stepD > l) { this.stepD = 0; G.sound(['step', 'step2', 'step3'][Math.random() * 3 | 0], { gain: this.form === 'toll' ? 1.3 : .28 + r * .035, rate: this.form === 'toll' ? .55 : 1 }); if (this.form === 'toll') { G.shake(.05); G.dust(this.p, 5); } } }
    if (this.idle <= 0 && !this.dead) this.st = Math.min(this.max.st, this.st + dt * (this.state === 'guard' ? 12 : 38)); if (this.form === 'toll') { this.light -= dt * 2.6; if (this.light <= 0) { this.light = 0; this.shift('kian'); } }
    if (this.shiftT !== undefined) { this.shiftT += dt / .7; this.b.gone.value = Math.max(0, 1 - this.shiftT); this.old.gone.value = Math.min(1, this.shiftT); this.old.root.position.copy(this.p); this.old.root.rotation.y = this.yaw; this.old.update(dt); if (this.shiftT >= 1) { this.b.gone.value = 0; this.old.show(false); this.shiftT = undefined; } }
    this.b.root.position.copy(this.p); this.b.root.rotation.y = this.yaw; this.b.update(dt); this.b.root.updateMatrixWorld(true);
    if (this.form === 'kian') { this.lamp.getWorldPosition(this.lp); this.grip.getWorldPosition(this.gp); this.tip.getWorldPosition(this.tp); if (this.way === 4) { const h = this.clip === 'Brawler1' || this.clip === 'Brawler3' ? '_L' : '_R'; this.b.bones['Tips' + h].getWorldPosition(this.tp); this.b.bones['Hand' + h].getWorldPosition(this.gp); } } else { this.b.bones.Hand_R.getWorldPosition(this.lp); this.tp.copy(this.lp); this.b.bones.Forearm_R.getWorldPosition(this.gp); }
    const fl = .88 + .08 * Math.sin(G.time * 11) + .06 * Math.sin(G.time * 23.7), low = .45 + .55 * this.light / 100; this.flame.position.copy(this.lp); this.flame.visible = this.form === 'kian'; this.flame.scale.setScalar(.34 * (.8 + .3 * fl) * (.7 + .4 * low)); const c = this.form === 'toll' ? this.chest() : this.lp; this.glow.position.lerp(this.form === 'toll' ? c : c.clone().add(new T.Vector3((c.x - this.p.x) * 1.5 + Math.sin(this.yaw) * .35, .25, (c.z - this.p.z) * 1.5 + Math.cos(this.yaw) * .35)), .5); this.glow.intensity = (this.form === 'toll' ? 20 : 8) * fl * low;
  }
}
