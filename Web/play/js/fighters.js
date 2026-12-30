// The husks, the Tollwarden and the people of the Gardens.
import * as T from 'three';
import { Body } from './body.js';

const turn = (a, b, k) => { let d = (b - a) % 6.2832; if (d > Math.PI) d -= 6.2832; if (d < -Math.PI) d += 6.2832; return a + Math.max(-k, Math.min(k, d)); };
export { turn };

export const KINDS = {
  raider: { body: 'raider', name: 'غارتگر چفت', hp: 74, hurt: 13, walk: 1.5, run: 4.7, reach: 2.1, see: 15, poise: 15, size: 1, r: .42, wait: [.7, 1.7], heavy: .22, speed: 1.0, glow: [1, .38, .08], gives: 9 },
  needle: { body: 'needle', name: 'سوزن‌بان', hp: 62, hurt: 17, walk: 1.7, run: 5.4, reach: 3.0, see: 18, poise: 12, size: 1, r: .40, wait: [1.0, 2.3], heavy: .4, speed: 1.05, glow: [.45, .70, 1], gives: 12, lunge: 5.5 },
  brute: { body: 'brute', name: 'کوره‌بان', hp: 210, hurt: 28, walk: 1.25, run: 3.5, reach: 2.9, see: 16, poise: 62, size: 1, r: .72, wait: [.9, 1.9], heavy: .45, speed: .92, glow: [1, .30, .05], gives: 24, slam: true },
  toll: { body: 'tollwarden', name: 'تول‌واردن، دربندِ دربار', hp: 780, hurt: 25, walk: 1.9, run: 4.6, reach: 4.7, see: 60, poise: 170, size: 1.62, r: 1.35, wait: [.55, 1.25], heavy: .36, speed: .50, glow: [1, .36, .07], gives: 60, slam: true, boss: true },
};
const HIT = .42;

export class Foe {
  constructor(G, kind, x, z, yaw = 0) {
    this.G = G; this.k = KINDS[kind]; this.kind = kind; this.p = new T.Vector3(x, G.world.ground.at(x, z), z); this.home = this.p.clone(); this.yaw = yaw; this.hp = this.k.hp; this.v = new T.Vector3();
    this.b = new Body(this.k.body, { scale: this.k.size * (this.k.boss ? 1 : .97 + Math.random() * .08), glow: this.k.glow }); G.scene.add(this.b.root); this.state = 'idle'; this.t = 0; this.poise = this.k.poise; this.next = 1; this.side = Math.random() < .5 ? -1 : 1;
    this.b.play('Idle', { at: Math.random() * 1.5 }); if (this.k.boss) this.b.root.traverse(o => { if (/^Awake/.test(o.name)) o.visible = false; });
    this.sweep = null; this.b.gone.value = 0; this.alive = true; this.step = 0;
  }
  get busy() { return this.state === 'attack' || this.state === 'hit' || this.state === 'dead' || this.state === 'wake'; }
  set(s) { this.state = s; this.t = 0; }
  update(dt) {
    const { G, k, b } = this, P = G.player; this.t += dt; const dx = P.p.x - this.p.x, dz = P.p.z - this.p.z, d = Math.hypot(dx, dz), face = Math.atan2(dx, dz); let want = 0, dir = face;
    if (this.state === 'dead') { b.update(dt); const s = k.boss ? 3.4 : 1.5; if (!k.boss) { b.gone.value = Math.max(0, (this.t - s) / 1.5) * .95; if (this.t > s && this.t < s + 1.2 && Math.random() < dt * 60) G.sparks.burst(this.chest(), 2, { box: 1.1, speed: 1.2, up: 1.4, size: .07, life: 1.6, color: k.glow.map(v => v * 4), pull: 5 }); if (this.t > s + 1.6) this.remove(); } return; }
    if (this.state === 'idle') { b.play('Idle'); if (!P.dead && (d < k.see || this.hp < k.hp)) { this.set('chase'); G.alert(this); } }
    else if (P.dead) { this.set('idle'); this.hp = Math.min(k.hp, this.hp + dt * 20); }
    else if (this.state === 'chase') {
      const far = Math.hypot(this.p.x - this.home.x, this.p.z - this.home.z); this.next -= dt;
      if (far > 46 && !k.boss) { this.set('back'); }
      else if (d > k.reach * 2.3) { want = k.run; b.play('Run', { speed: k.run / (k.boss ? 6.5 : 5) }); }
      else if (this.next <= 0 && G.token(this)) { this.attack(d); }
      else if (d > k.reach * 1.35) { want = k.walk; dir = face + this.side * .75; b.play('Walk', { speed: k.boss ? .55 : k.walk / 1.45 }); }
      else if (d < k.reach * .75) { want = -k.walk * .7; b.play('Walk', { speed: k.boss ? -.4 : -.8 }); }
      else { want = k.walk * .55; dir = face + this.side * 1.57; b.play('Walk', { speed: k.boss ? .4 : .6 }); }
      if (this.t > 2.2 && Math.random() < dt) { this.side *= -1; }
      this.yaw = turn(this.yaw, face, dt * (k.boss ? 2.6 : 6));
    } else if (this.state === 'back') { const hx = this.home.x - this.p.x, hz = this.home.z - this.p.z; dir = Math.atan2(hx, hz); this.yaw = turn(this.yaw, dir, dt * 5); want = k.walk * 1.4; b.play('Walk', { speed: 1.4 }); if (Math.hypot(hx, hz) < 1) this.set('idle'); if (d < k.see * .6) this.set('chase'); }
    else if (this.state === 'attack') {
      const at = this.t / this.len, h = this.heavy ? .44 : HIT;
      if (at < h * .72) this.yaw = turn(this.yaw, face, dt * (k.boss ? 2.2 : 4.4)); // follows you, then commits
      if (this.walk) { const x = Math.min(.9999, at) * (this.walk.length - 1), i = x | 0, u = this.walk[i] + (this.walk[i + 1] - this.walk[i]) * (x - i), m = (u - this.last) * this.stretch; this.last = u; this.p.x += Math.sin(this.yaw) * m; this.p.z += Math.cos(this.yaw) * m; this.v.set(0, 0, 0); }
      else if (at > h * .62 && at < h * 1.05) want = Math.min(k.lunge || (k.boss ? 5 : 3.2), Math.max(0, (d - k.reach * .55) / (this.len * h * .4))); dir = this.yaw;
      if (!this.told && at > h * .30) { this.told = true; if (this.heavy) { b.flash(...k.glow.map(v => v * .5)); G.sound('tell', { gain: .55, rate: k.boss ? .7 : 1.05, at: this.p }); } }
      if (!this.swung && at > h * .82) { this.swung = true; G.sound(this.heavy || k.boss ? 'swing_heavy' : 'swing', { gain: .7, rate: k.boss ? .72 : .95, at: this.p }); }
      if (!this.struck && at >= h) { this.struck = true; this.strike(); }
      if (at >= 1) { this.next = T.MathUtils.lerp(...k.wait, Math.random()) * (this.rage ? .55 : 1); G.release(this); if (this.chain > 0 && d < k.reach * 1.5) { this.chain--; this.attack(d, true); } else this.set('chase'); }
    } else if (this.state === 'hit') { if (this.t > this.len) { this.set('chase'); this.next = Math.min(this.next, .5); } }
    else if (this.state === 'wake') { if (this.t > this.len) this.set('chase'); }
    this.v.lerp(new T.Vector3(Math.sin(dir) * want, 0, Math.cos(dir) * want), Math.min(1, dt * 9)); this.push = (this.push || new T.Vector3()).multiplyScalar(Math.exp(-dt * 7));
    this.p.addScaledVector(this.v, dt).addScaledVector(this.push, dt); G.collide(this.p, k.r); this.p.y += (G.world.ground.at(this.p.x, this.p.z) - this.p.y) * Math.min(1, dt * 14);
    const sp = Math.hypot(this.v.x, this.v.z); this.step += sp * dt; if (this.step > (k.boss ? 1.9 : 1.05)) { this.step = 0; G.sound('step', { gain: k.boss ? 1.6 : .35, rate: k.boss ? .5 : .8, at: this.p }); if (k.boss) { G.shake(.10 / (1 + d * .12)); G.dust(this.p, 8); } }
    this.poise = Math.min(k.poise, this.poise + dt * k.poise * .22); b.root.position.copy(this.p); b.root.rotation.order = "YXZ"; b.root.rotation.y = this.yaw; if (this.jolt > .01) { this.jolt *= Math.exp(-dt * 9); const j = this.jolt * (k.boss ? .05 : .2); b.root.rotation.x = -j; b.root.position.y += .03 * this.jolt; } else b.root.rotation.x = 0; b.update(dt);
  }
  attack(d, chained) {
    const { k, b, G } = this; this.heavy = !chained && Math.random() < k.heavy; const c = this.heavy ? 'Heavy' : 'Attack' + (1 + Math.random() * 3 | 0); this.len = b.length(c) / (k.speed * (this.rage ? 1.22 : 1)); this.told = this.swung = this.struck = false; if (!chained) this.chain = this.heavy ? 0 : (k.boss ? 1 + (Math.random() * 2 | 0) : Math.random() < .4 ? 1 : 0);
    this.walk = G.travel[this.kind]?.[c] || null; this.last = 0; if (this.walk) { const L = this.walk; this.stretch = Math.max(.1, Math.min(k.lunge ? 3 : 2, (d - k.reach * .62) / L[10])); }
    this.set('attack'); b.play(c, { once: true, speed: b.length(c) / this.len, fade: .16 });
  }
  strike() {
    const { G, k } = this, P = G.player, dx = P.p.x - this.p.x, dz = P.p.z - this.p.z, d = Math.hypot(dx, dz); let off = Math.abs(((Math.atan2(dx, dz) - this.yaw + Math.PI) % 6.2832 + 6.2832) % 6.2832 - Math.PI);
    const slam = k.slam && this.heavy, at = this.p.clone().add(new T.Vector3(Math.sin(this.yaw), 0, Math.cos(this.yaw)).multiplyScalar(k.reach * .7));
    if (slam) { G.sound('hit_heavy', { gain: 1.2, rate: .6, at: this.p }); G.shake(.42 / (1 + d * .08)); G.dust(at, 40, 1.6); G.sparks.burst(at, 40, { speed: 7, up: 3, color: k.glow.map(v => v * 5), life: .8, size: .07 }); }
    const hit = slam ? Math.hypot(P.p.x - at.x, P.p.z - at.z) < k.reach * .85 : d < k.reach + .55 && off < 1.05; if (hit) P.take(k.hurt * (this.heavy ? 1.55 : 1) * (.9 + Math.random() * .2), this, this.heavy);
  }
  chest() { return new T.Vector3(this.p.x, this.p.y + 1.2 * this.k.size * (this.kind === 'brute' ? 1.3 : 1), this.p.z); }
  take(dmg, from, { poise = 18, push = 3 } = {}) {
    if (!this.alive) return false; const { G, k, b } = this; if (this.state === 'wake') return false; this.hp -= dmg; this.poise -= poise; b.flash(.55, .18, .05); const a = Math.atan2(this.p.x - from.x, this.p.z - from.z); this.push = this.push || new T.Vector3(); this.push.add(new T.Vector3(Math.sin(a), 0, Math.cos(a)).multiplyScalar(push * (k.boss ? .12 : k.poise > 40 ? .4 : 1)));
    this.seen = 4; if (this.state === 'idle' || this.state === 'back') { this.set('chase'); G.alert(this); }
    if (k.boss && !this.rage && this.hp < k.hp * .5) { this.rage = true; G.bossRage(this); }
    if (this.hp <= 0) { this.die(); return true; }
    if (this.poise <= 0) { this.poise = k.poise; G.release(this); this.len = b.length('Hit') / (k.boss ? .28 : .85); this.set('hit'); b.play('Hit', { once: true, fade: .04, speed: k.boss ? .28 : .85, again: true }); } this.jolt = 1;
    return true;
  }
  die() { const { G, b, k } = this; this.alive = false; this.hp = 0; G.release(this); this.set('dead'); b.play('Death', { once: true, speed: k.boss ? .42 : 1.15, fade: .1 }); G.sound('fall', { gain: k.boss ? 1.4 : .8, rate: k.boss ? .55 : 1, at: this.p }); G.fell(this); }
  remove() { this.G.scene.remove(this.b.root); this.gone = true; }
}

export class Person { // someone who lives here: hides while the district is dead, walks and talks once it is not
  constructor(G, kind, path, { cower = false, scale = 1, tint = null, line = null, talk = null } = {}) {
    this.G = G; this.b = new Body(kind, { scale, tint }); G.scene.add(this.b.root); this.path = path; this.i = 1 % path.length; this.p = new T.Vector3(path[0][0], 0, path[0][1]); this.yaw = talk ?? Math.random() * 6; this.cower = cower; this.line = line; this.talk = talk; this.state = ''; this.wait = 0; this.pace = .92 + Math.random() * .2;
    this.b.gone.value = 0;
  }
  update(dt) {
    const { G, b } = this, live = G.lifeAt(this.p.x, this.p.z) > .5; let sp = 0; this.wait -= dt;
    if (this.cower && !live) b.play('Cower'); else if (this.talk !== null) b.play(live ? 'Talk' : 'Idle', { fade: .6 });
    else if (this.path.length < 2 || this.wait > 0) b.play('Idle', { fade: .5 });
    else { const [x, z] = this.path[this.i], dx = x - this.p.x, dz = z - this.p.z, d = Math.hypot(dx, dz); if (d < .4) { this.i = (this.i + 1) % this.path.length; if (Math.random() < .4) this.wait = 2 + Math.random() * 5; } else { this.yaw = turn(this.yaw, Math.atan2(dx, dz), dt * 3.2); sp = 1.4 * this.pace; b.play('Walk', { speed: this.pace, fade: .35 }); } }
    const near = Math.hypot(G.player.p.x - this.p.x, G.player.p.z - this.p.z); if (near < 1.1) sp = 0;
    this.p.x += Math.sin(this.yaw) * sp * dt; this.p.z += Math.cos(this.yaw) * sp * dt; G.collide(this.p, .3); this.p.y = G.world.ground.at(this.p.x, this.p.z);
    if (this.talk !== null && live && near < 4) this.yaw = turn(this.yaw, Math.atan2(G.player.p.x - this.p.x, G.player.p.z - this.p.z), dt * 2);
    if (this.line && live && near < 3.2 && !this.said) { this.said = true; G.hud.say(this.line[0], this.line[1]); }
    b.root.position.copy(this.p); b.root.rotation.y = this.yaw; b.update(dt);
  }
}
