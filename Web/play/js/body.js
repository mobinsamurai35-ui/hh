// Characters: load once, copy many. Each copy has its own animation, its own flash and its own way to turn into embers.
import * as T from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { clone } from 'three/addons/utils/SkeletonUtils.js';
import { enchant } from './world.js';

const store = {};
// Pictures inside the models go through plain image elements, which every page policy allows.
const reader = new GLTFLoader().register(p => { p.textureLoader = new T.TextureLoader(); return { name: 'plain-pictures' }; });
export async function loadBody(name, tell) {
  const r = await fetch(`./models/${name}.glb`); if (!r.ok) throw new Error(name); const b = await r.arrayBuffer(); tell(b.byteLength);
  const g = await reader.parseAsync(b, './models/'); store[name] = g; return g;
}

export class Body {
  constructor(name, { scale = 1, glow = [1, .38, .08], tint = null } = {}) {
    const g = store[name]; this.name = name; this.root = clone(g.scene); this.root.scale.setScalar(scale); this.gone = { value: 0 }; this.hurt = { value: new T.Color(0, 0, 0) };
    this.glow = new T.Color(...glow); this.mats = []; const own = { uGone: this.gone, uGlow: { value: this.glow }, uHurt: this.hurt }, made = new Map();
    this.root.traverse(o => {
      if (!o.isMesh) return; o.frustumCulled = false; o.castShadow = o.receiveShadow = true;
      let m = made.get(o.material);
      if (!m) {
        m = o.material.clone(); m.envMapIntensity = .7; made.set(o.material, m);
        if (/Hair|Lash/.test(m.name)) { m.transparent = false; m.alphaTest = m.map ? .32 : 0; m.depthWrite = true; }
        if (tint && /Citizen/.test(m.name)) m.color.setRGB(...tint);
        if (m.emissiveIntensity > 1 || m.emissiveMap) { this.lights = this.lights || []; this.lights.push([m, m.emissiveIntensity]); }
        const hair = /Hair/.test(m.name); if (hair) { m.alphaTest = 0; m.roughness = .62; m.envMapIntensity = .2; } if (/Eye$/.test(m.name) && /Kian/.test(m.name)) m.color.setScalar(.5); enchant(m, hair ? 'hair' : '', own); this.mats.push(m);
      }
      o.material = m; if (/Lash|Brow/.test(o.name)) o.castShadow = false;
    });
    this.mixer = new T.AnimationMixer(this.root); this.clips = {}; for (const c of g.animations) this.clips[c.name] = this.mixer.clipAction(c);
    this.now = null; this.bones = {}; this.root.traverse(o => { if (o.isBone) this.bones[o.name] = o; });
  }
  length(n) { return this.clips[n].getClip().duration; }
  play(n, { fade = .14, once = false, speed = 1, at = 0, again = false } = {}) {
    const a = this.clips[n]; if (!a) return; if (this.now === a && !again && !once) { a.timeScale = speed; return; }
    const old = this.now; a.enabled = true; a.reset(); a.time = at; a.timeScale = speed; a.setLoop(once ? T.LoopOnce : T.LoopRepeat, once ? 1 : Infinity); a.clampWhenFinished = true; a.setEffectiveWeight(1); a.play();
    if (old && old !== a) { if (fade > 0) old.crossFadeTo(a, fade, false); else old.stop(); } this.now = a; this.nowName = n;
  }
  dim(k) { for (const [m, v] of this.lights || []) m.emissiveIntensity = v * k; }
  update(dt) { this.mixer.update(dt); const h = this.hurt.value; h.multiplyScalar(Math.exp(-dt * 11)); }
  flash(r, g, b) { this.hurt.value.setRGB(r, g, b); }
  show(v) { this.root.visible = v; }
}
