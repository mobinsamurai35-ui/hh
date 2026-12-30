// Embers, ash, sparks, sweeps and ground mist. One draw call each.
import * as T from 'three';
import { shared, lit } from './world.js';

export class Air { // embers and ash that live around the camera and change with the district
  constructor(scene, n = 900) {
    const g = new T.BufferGeometry(), s = new Float32Array(n * 3), k = new Float32Array(n * 2);
    for (let i = 0; i < n; i++) { s.set([Math.random() * 60, Math.random() * 22, Math.random() * 60], i * 3); k.set([Math.random(), Math.random()], i * 2); }
    g.setAttribute('position', new T.BufferAttribute(s, 3)); g.setAttribute('k', new T.BufferAttribute(k, 2));
    this.u = { uTime: shared.uTime, uLit: { value: lit }, uPx: { value: 900 }, uWind: { value: new T.Vector3(.5, .12, .25) } };
    const m = new T.ShaderMaterial({ transparent: true, depthWrite: false, blending: T.CustomBlending, blendSrc: T.OneFactor, blendDst: T.OneMinusSrcAlphaFactor, uniforms: this.u,
      vertexShader: `attribute vec2 k;uniform float uTime,uPx;uniform vec3 uWind;uniform vec4 uLit[5];varying vec4 c;
void main(){vec3 b=vec3(60.,22.,60.),p=position+uWind*uTime*(1.+k.x*1.6);p+=vec3(sin(uTime*.7+k.x*40.),sin(uTime*.9+k.y*30.)*.6,cos(uTime*.6+k.y*50.))*.7;
p=mod(p-cameraPosition,b)-b*.5+cameraPosition;p.y=mod(p.y,22.);float a=0.;for(int i=0;i<5;i++)a=max(a,smoothstep(0.,4.,uLit[i].w-distance(p.xz,uLit[i].xz)));
vec4 v=viewMatrix*vec4(p,1.);float d=-v.z;gl_Position=projectionMatrix*v;float em=step(k.x,.16+.64*a);float tw=.55+.45*sin(uTime*(3.+k.y*5.)+k.x*60.);
gl_PointSize=clamp(uPx*(em>.5?.034+.03*k.y:.03+.035*k.y)/d,1.,22.);float f=smoothstep(.6,2.,d)*smoothstep(32.,14.,d);
c=em>.5?vec4(vec3(1.,.36,.07)*3.4*tw*f,0.):vec4(vec3(.012,.013,.017)*f,.75*f);}`,
      fragmentShader: 'varying vec4 c;void main(){float r=length(gl_PointCoord-.5)*2.;float a=smoothstep(1.,.15,r);gl_FragColor=c*a*a;}' });
    this.mesh = new T.Points(g, m); this.mesh.frustumCulled = false; this.mesh.renderOrder = 6; scene.add(this.mesh);
  }
}

export class Sparks { // short lived glowing points
  constructor(scene, n = 1600) {
    this.n = n; this.i = 0; this.p = new Float32Array(n * 3); this.c = new Float32Array(n * 4); this.v = new Float32Array(n * 3); this.l = new Float32Array(n * 4); // life, max, size, pull
    this.col = new Float32Array(n * 3); this.to = null;
    const g = new T.BufferGeometry(); g.setAttribute('position', this.ap = new T.BufferAttribute(this.p, 3).setUsage(T.DynamicDrawUsage)); g.setAttribute('c', this.ac = new T.BufferAttribute(this.c, 4).setUsage(T.DynamicDrawUsage));
    this.u = { uPx: { value: 900 } };
    this.mesh = new T.Points(g, new T.ShaderMaterial({ transparent: true, depthWrite: false, blending: T.AdditiveBlending, uniforms: this.u,
      vertexShader: 'attribute vec4 c;uniform float uPx;varying vec3 k;void main(){vec4 v=viewMatrix*vec4(position,1.);gl_Position=c.w>0.?projectionMatrix*v:vec4(2.,2.,2.,1.);gl_PointSize=clamp(uPx*c.w/-v.z,1.,90.);k=c.rgb;}',
      fragmentShader: 'varying vec3 k;void main(){float r=length(gl_PointCoord-.5)*2.;float a=smoothstep(1.,0.,r);gl_FragColor=vec4(k*a*a,1.);}' }));
    this.mesh.frustumCulled = false; this.mesh.renderOrder = 7; scene.add(this.mesh);
  }
  one(x, y, z, vx, vy, vz, life, size, r, g, b, pull = 0) {
    const i = this.i = (this.i + 1) % this.n; this.p.set([x, y, z], i * 3); this.v.set([vx, vy, vz], i * 3); this.l.set([life, life, size, pull], i * 4); this.col.set([r, g, b], i * 3);
  }
  burst(at, n, { speed = 5, up = 2, size = .05, life = .5, color = [6, 2.2, .4], dir = null, spread = 1, pull = 0, box = .22 } = {}) {
    for (let k = 0; k < n; k++) {
      const a = Math.random() * 6.283, e = Math.random() * 2 - 1, q = Math.sqrt(1 - e * e), s = speed * (.25 + Math.random()), d = dir || { x: 0, y: 0, z: 0 };
      this.one(at.x + (Math.random() - .5) * box, at.y + (Math.random() - .5) * box * 1.6, at.z + (Math.random() - .5) * box, (q * Math.cos(a) * spread + d.x) * s, (e * spread + d.y) * s + up, (q * Math.sin(a) * spread + d.z) * s, life * (.5 + Math.random()), size * (.5 + Math.random()), ...color, pull);
    }
  }
  update(dt, target) {
    const { p, v, l, c, col } = this;
    for (let i = 0; i < this.n; i++) {
      if (l[i * 4] <= 0) { c[i * 4 + 3] = 0; continue; }
      l[i * 4] -= dt; const j = i * 3, k = Math.max(0, l[i * 4] / l[i * 4 + 1]), pull = l[i * 4 + 3];
      if (pull && target) { const dx = target.x - p[j], dy = target.y - p[j + 1], dz = target.z - p[j + 2], d = Math.hypot(dx, dy, dz) || 1, s = pull * (1.4 - k) * dt * 14; v[j] += dx / d * s; v[j + 1] += dy / d * s; v[j + 2] += dz / d * s; const q = Math.exp(-dt * 2.2); v[j] *= q; v[j + 1] *= q; v[j + 2] *= q; if (d < .35) l[i * 4] = 0; }
      else { v[j + 1] -= 7 * dt; const q = Math.exp(-dt * 1.8); v[j] *= q; v[j + 2] *= q; if (p[j + 1] < .04 && v[j + 1] < 0) { v[j + 1] *= -.35; } }
      p[j] += v[j] * dt; p[j + 1] += v[j + 1] * dt; p[j + 2] += v[j + 2] * dt; c[i * 4] = col[j] * k; c[i * 4 + 1] = col[j + 1] * k * k; c[i * 4 + 2] = col[j + 2] * k * k; c[i * 4 + 3] = l[i * 4 + 2] * (.4 + .6 * k);
    }
    this.ap.needsUpdate = this.ac.needsUpdate = true;
  }
}

export class Sweep { // the arc a weapon leaves behind
  constructor(scene, color = [1, .36, .07], n = 72) {
    this.n = n; this.pts = []; this.on = 0; const p = new Float32Array(n * 6), k = new Float32Array(n * 4), ix = [];
    for (let i = 0; i < n - 1; i++) { const a = i * 2; ix.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
    const g = new T.BufferGeometry(); g.setAttribute('position', this.ap = new T.BufferAttribute(p, 3)); g.setAttribute('k', this.ak = new T.BufferAttribute(k, 2)); g.setIndex(ix); this.u = { C: { value: new T.Color(...color) }, A: { value: 0 }, uTime: shared.uTime };
    this.mesh = new T.Mesh(g, new T.ShaderMaterial({ transparent: true, depthWrite: false, side: T.DoubleSide, blending: T.AdditiveBlending, uniforms: this.u,
      vertexShader: 'attribute vec2 k;varying vec2 q;varying vec3 w;void main(){q=k;w=position;gl_Position=projectionMatrix*viewMatrix*vec4(position,1.);}',
      fragmentShader: `varying vec2 q;varying vec3 w;uniform vec3 C;uniform float A,uTime;float h(vec3 p){return fract(sin(dot(floor(p),vec3(12.9,78.2,37.7)))*43758.5);}
void main(){float e=smoothstep(0.,.8,q.y),t=q.x*q.x,edge=pow(q.y,6.);float n=.25+.75*h(vec3(q.y*26.,3.,1.));gl_FragColor=vec4((C*e*e*n*.62+vec3(1.,.62,.28)*edge*1.5)*t*q.x*A,1.);}` }));
    this.mesh.frustumCulled = false; this.mesh.renderOrder = 5; scene.add(this.mesh);
  }
  update(dt, a, b, on) {
    this.on += ((on ? 1 : 0) - this.on) * Math.min(1, dt * (on ? 40 : 9)); this.u.A.value = this.on; this.mesh.visible = this.on > .02;
    this.pts.unshift([a.x, a.y, a.z, b.x, b.y, b.z]); if (this.pts.length > 15) this.pts.pop(); if (!this.mesh.visible || this.pts.length < 3) return;
    for (let i = 0; i < this.n; i++) { const t = 1 - i / (this.n - 1), x = i / (this.n - 1) * (this.pts.length - 1), j = Math.min(this.pts.length - 2, x | 0), f = x - j, P = k => this.pts[Math.max(0, Math.min(this.pts.length - 1, k))], [p0, p1, p2, p3] = [P(j - 1), P(j), P(j + 1), P(j + 2)], q = p1.map((v, c) => v + .5 * f * (p2[c] - p0[c] + f * (2 * p0[c] - 5 * v + 4 * p2[c] - p3[c] + f * (3 * (v - p2[c]) + p3[c] - p0[c])))); this.ap.array.set(q, i * 6); this.ak.array.set([t, 0, t, 1], i * 4); }
    this.ap.needsUpdate = this.ak.needsUpdate = true;
  }
}

export class Mist { // low banks of fog between the trees
  constructor(scene, n = 34) {
    const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d');
    for (let i = 0; i < 60; i++) { const r = 14 + Math.random() * 26, a = Math.random() * 6.28, d = Math.random() * 30, px = 64 + Math.cos(a) * d, py = 64 + Math.sin(a) * d * .6, g = x.createRadialGradient(px, py, 0, px, py, r); g.addColorStop(0, 'rgba(255,255,255,.09)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 128, 128); }
    const map = new T.CanvasTexture(c); this.all = [];
    for (let i = 0; i < n; i++) { const m = new T.Sprite(new T.SpriteMaterial({ map, color: 0x5a6684, transparent: true, opacity: 0, depthWrite: false, fog: false })); m.position.set((Math.random() - .5) * 80, .5 + Math.random() * 1.3, (Math.random() - .5) * 80); m.scale.set(11 + Math.random() * 12, 3.4 + Math.random() * 2.6, 1); m.userData = { o: .05 + Math.random() * .08, s: .25 + Math.random() * .5 }; m.renderOrder = 4; scene.add(m); this.all.push(m); }
  }
  update(dt, at) { for (const m of this.all) { const p = m.position; p.x += m.userData.s * dt; for (const k of ['x', 'z']) { if (p[k] - at[k] > 40) p[k] -= 80; if (p[k] - at[k] < -40) p[k] += 80; } const d = Math.hypot(p.x - at.x, p.z - at.z); m.material.opacity = m.userData.o * Math.min(1, Math.max(0, (d - 5) / 8)) * Math.min(1, Math.max(0, (40 - d) / 10)); } }
}

export class Wave { // Kian's dark wave: a wall of shadow with one burning edge, pressed to the ground
  constructor(scene) {
    this.t = 9; const g = new T.PlaneGeometry(1, 1, 40, 8); this.u = { t: { value: 0 }, uTime: shared.uTime };
    this.mesh = new T.Mesh(g, new T.ShaderMaterial({ transparent: true, depthWrite: false, side: T.DoubleSide, blending: T.CustomBlending, blendSrc: T.OneFactor, blendDst: T.OneMinusSrcAlphaFactor, uniforms: this.u,
      vertexShader: `varying vec2 q;uniform float t,uTime;void main(){q=uv;float a=(uv.x-.5)*1.9,r=1.+t*10.;float y=uv.y*uv.y*(1.5+.9*sin(uv.x*23.+uTime*9.)*uv.y)*sin(min(t*4.,1.)*1.57)*(1.-t*.55);vec3 p=vec3(sin(a)*r,y,cos(a)*r-uv.y*.9);gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);}`,
      fragmentShader: `varying vec2 q;uniform float t,uTime;float h(vec2 p){return fract(sin(dot(p,vec2(12.9,78.2)))*43758.5);}float n(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y);}
void main(){float k=n(vec2(q.x*26.,q.y*4.-uTime*5.))*.6+n(vec2(q.x*70.,q.y*9.-uTime*8.))*.4;float a=smoothstep(1.,.25,q.y+k*.55)*smoothstep(0.,.12,q.x)*smoothstep(1.,.88,q.x)*(1.-smoothstep(.55,1.,t));float e=smoothstep(.16,0.,abs(q.y+k*.55-.62))*a*4.+smoothstep(.09,0.,q.y)*a*2.2;gl_FragColor=vec4(vec3(1.,.30,.05)*e*1.8,a*.94);}` }));
    this.mesh.visible = false; this.mesh.frustumCulled = false; this.mesh.renderOrder = 5; scene.add(this.mesh);
  }
  fire(p, yaw) { this.t = 0; this.mesh.position.copy(p); this.mesh.position.y += .05; this.mesh.rotation.y = yaw; this.hit = new Set(); }
  update(dt) { if (this.t > 1) { this.mesh.visible = false; return; } this.t += dt / .62; this.u.t.value = this.t; this.mesh.visible = true; }
  get reach() { return this.t <= 1 ? 1 + this.t * 10 : 0; }
}
