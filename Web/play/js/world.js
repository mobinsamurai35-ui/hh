// The Gardens district: loads the city that the game's own builder made, and holds the "dead or alive" look of everything.
import * as T from 'three';

export const lit = Array.from({ length: 5 }, () => new T.Vector4(0, 0, 0, -9)); // x, y, z, radius of returned life
export const shared = {
  uLit: { value: lit }, uTime: { value: 0 }, uLampMap: { value: null }, uFog: { value: new T.Color(.0105, .0135, .0225) },
  uWarm: { value: new T.Color(.105, .034, .014) }, uDense: { value: .0125 }, uPal: { value: new T.Vector3(0, .25, -1).normalize() }, uLampK: { value: 2.3 },
};
const RECT = { x: -240, z: -370, w: 400, h: 380 };

const COMMON = `
uniform vec4 uLit[5]; uniform float uTime, uDense, uLampK; uniform sampler2D uLampMap; uniform vec3 uFog, uWarm, uPal;
float h21(vec2 p){p=fract(p*vec2(123.34,345.45));p+=dot(p,p+34.345);return fract(p.x*p.y);}
float n2(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h21(i),h21(i+vec2(1,0)),f.x),mix(h21(i+vec2(0,1)),h21(i+1.),f.x),f.y);}
float n3(vec3 p){return mix(n2(p.xy+floor(p.z)*17.3),n2(p.xy+(floor(p.z)+1.)*17.3),smoothstep(0.,1.,fract(p.z)));}
vec2 life(vec3 p){float n=(n2(p.xz*.42)*.65+n2(p.xz*1.7+p.y)*.35-.5)*6.,a=0.,e=0.;for(int i=0;i<5;i++){float k=uLit[i].w-distance(p.xz,uLit[i].xz)+n*step(0.,uLit[i].w);a=max(a,smoothstep(0.,3.,k));}for(int i=0;i<5;i++){float k=uLit[i].w-distance(p.xz,uLit[i].xz)+n;e=max(e,smoothstep(-.6,0.,k)*smoothstep(2.2,.2,k)*uLit[i].y);}return vec2(a,e*(1.-a*.4));}
float lampAt(vec3 p){vec2 u=(p.xz-vec2(${RECT.x}.,${RECT.z}.))/vec2(${RECT.w}.,${RECT.h}.);return texture2D(uLampMap,u).r*exp(-max(p.y-4.6,0.)*.38);}
vec3 airy(vec3 c,vec3 w){vec3 V=w-cameraPosition;float d=length(V);V/=max(d,.001);float low=exp(-max(w.y,0.)*.16);float f=1.-exp(-d*uDense*(.13+1.1*low));
 float k=pow(max(dot(V,uPal),0.),5.);vec3 f0=uFog*(1.+.5*n2(w.xz*.02+uTime*.03))+uWarm*k;return mix(c,f0,clamp(f,0.,1.));}
`;

/** Gives a three.js material the district's life, lamp light and air. */
export function enchant(m, kind = '', own = {}) {
  m.onBeforeCompile = s => {
    Object.assign(s.uniforms, shared, own);
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vW;uniform float uTime;')
      .replace('#include <begin_vertex>', '#include <begin_vertex>\n' + (kind === 'leaf' ? 'transformed.xyz+=vec3(sin(uTime*1.3+position.x*.7+position.y),.35*sin(uTime*1.9+position.z),cos(uTime*1.1+position.z*.8))*.055;' : ''))
      .replace('#include <fog_vertex>', '#include <fog_vertex>\nvW=(modelMatrix*vec4(transformed,1.)).xyz;');
    let f = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec3 vW;' + COMMON + (own.uGone ? 'uniform float uGone;uniform vec3 uGlow,uHurt;' : '') + (own.uWall ? 'uniform sampler2D uWall;uniform vec2 uWallS;' : ''));
    f = f.replace('#include <map_fragment>', `vec2 lf=life(vW);
      ${kind === 'leaf' ? 'if(lf.x<.35+.5*n2(vW.xy*3.1+vW.z*2.))discard;' : kind === 'dry' ? 'if(lf.x>.4)discard;' : ''}
      #include <map_fragment>
      ${own.uWall ? 'diffuseColor.rgb*=mix(vec3(1.),2.*texture2D(uWall,vMapUv*uWallS).rgb,1.);' : ''}
      ${kind === 'grass' ? 'float gl=dot(diffuseColor.rgb,vec3(.33));diffuseColor.rgb=mix(vec3(gl)*vec3(.95,.90,1.0)*(.55+.9*n2(vW.xz*.33)),diffuseColor.rgb*(.7+.6*n2(vW.xz*.6)),lf.x);' : ''}
      ${kind === 'hair' ? 'float sa=h21(vec2(floor(vMapUv.x*150.),3.)),sb=n2(vec2(vMapUv.x*46.,vMapUv.y*2.5));if(diffuseColor.a<.40+.42*sa*smoothstep(.15,1.,vMapUv.y))discard;diffuseColor.rgb*=.30+.95*sa*sb;' : ''}
      ${own.uGone ? 'float gn=n3(vW*7.)*.6+n3(vW*19.)*.4;if(gn<uGone)discard;' : ''}`);
    if (own.uGone) f = f.replace('#include <normal_fragment_maps>', '#include <normal_fragment_maps>\nfloat nv=dot(normal,normalize(vViewPosition));if(nv<-.12)normal=-normal;' + (kind === 'hair' ? 'normal=normalize(normal+(vec3(sa,sb,h21(vec2(sa,9.)))-.5)*1.05);' : ''));
    f = f.replace('#include <emissivemap_fragment>', `#include <emissivemap_fragment>
      ${kind === 'glow' ? 'totalEmissiveRadiance*=mix(.015,1.,lf.x);' : kind === 'window' ? 'totalEmissiveRadiance*=mix(.07,1.,lf.x);' : ''}`);
    f = f.replace('#include <opaque_fragment>', `
      vec3 wn=inverseTransformDirection(normal,viewMatrix);
      outgoingLight+=diffuseColor.rgb*vec3(1.,.53,.21)*lampAt(vW)*lf.x*uLampK*(.42+.58*max(wn.y,0.));
      ${own.uGone ? `float rim=pow(1.-min(abs(dot(normalize(vViewPosition),normal)),1.),3.2);outgoingLight+=vec3(.16,.23,.42)*rim*(.35+.65*max(wn.y+.35,0.))*${kind === 'hair' ? '.16' : '.55'}+uHurt*(.05+rim*1.6);
      outgoingLight+=uGlow*smoothstep(.10,0.,gn-uGone)*step(.001,uGone)*5.;` : 'outgoingLight+=vec3(1.,.36,.07)*lf.y*(.4+1.6*n2(vW.xz*5.+vW.y*4.))*1.6;'}
      #include <opaque_fragment>`);
    f = f.replace('#include <fog_fragment>', 'gl_FragColor.rgb=airy(gl_FragColor.rgb,vW);');
    s.fragmentShader = f;
  };
  m.customProgramCacheKey = () => 'lamplit-' + kind + (own.uGone ? '-body' : '') + (own.uWall ? '-wall' : '');
  return m;
}

const bytes = async (url, tell) => {
  const r = await fetch(url); if (!r.ok) throw new Error(url + ' ' + r.status);
  const b = await r.arrayBuffer(); tell(b.byteLength);
  const h = new Uint8Array(b, 0, 2);
  if (h[0] !== 0x1f || h[1] !== 0x8b) return b;
  return new Response(new Blob([b]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer();
};

export async function buildWorld(scene, tell) {
  const [buf, info, pal, hts, stone] = await Promise.all([bytes('./world/world.bin', tell), fetch('./world/world.json').then(r => r.json()),
    bytes('./world/palace.bin', tell), bytes('./world/heights.bin', tell), fetch('./world/stone.txt').then(r => r.text())]);
  makeLampMap(info.lamps);
  const load = new T.TextureLoader(), had = {};
  const pick = (q, colour) => {
    const key = q.f + q.x + q.y + colour; if (had[key]) return had[key];
    return had[key] = load.loadAsync('./tex/' + q.f.replaceAll(' ', '_') + '.jpg').then(t => {
      t.wrapS = t.wrapT = T.RepeatWrapping; t.colorSpace = colour ? T.SRGBColorSpace : T.NoColorSpace; t.anisotropy = 8; t.repeat.set(q.x, q.y);
      tell(120000); return t;
    });
  };
  const mats = {};
  await Promise.all(info.mats.map(async m => {
    const x = new T.MeshStandardMaterial({ metalness: m.m * .35, roughness: 1 - m.s * .75, envMapIntensity: .55 }); x.color.setRGB(...m.c); const own = {};
    if (m.base) x.map = await pick(m.base, true);
    if (m.bump) { x.normalMap = await pick(m.bump, false); x.normalScale.set(1.1, 1.1); }
    let kind = '';
    if (m.glow) { x.emissiveMap = await pick(m.glow, true); x.emissive.setRGB(1, 1, 1); x.emissiveIntensity = m.n === 'Shop Window' ? 1.5 : 1.9; kind = 'window';
      if (m.wall) { own.uWall = { value: await pick(m.wall, true) }; own.uWallS = { value: new T.Vector2(m.wall.x, m.wall.y) }; } }
    else if (m.g) { x.emissive = x.color.clone(); x.emissiveIntensity = m.g * .9; kind = 'glow'; }
    if (/^Leaves/.test(m.n)) { kind = m.n === 'Leaves Dead' ? 'dry' : 'leaf'; x.side = T.DoubleSide; x.color.multiplyScalar(1.25); x.roughness = .7; }
    if (m.n === 'Grass') { kind = 'grass'; x.color.setRGB(.13, .30, .13); }
    if (m.n === 'City Road') { x.roughness = .48; x.color.multiplyScalar(.8); x.envMapIntensity = .9; }
    if (m.n === 'Puddle') { x.roughness = .04; x.color.setRGB(.006, .008, .012); x.envMapIntensity = 1.6; }
    if (m.n === 'Water') { x.roughness = .06; x.metalness = 0; x.color.setRGB(.006, .012, .02); x.emissiveIntensity = 0; x.envMapIntensity = 1.5; kind = ''; }
    if (m.n === 'Plaster') x.color.multiplyScalar(.42); if (m.n === 'Beacon') x.emissiveIntensity *= .5;
    mats[m.n] = enchant(x, kind, own); x.name = m.n;
  }));
  const dv = new DataView(buf); let o = 0;
  const i32 = () => { o += 4; return dv.getInt32(o - 4, true); }, f32 = () => { o += 4; return dv.getFloat32(o - 4, true); };
  const ground = new Ground(-150, -292, 226, 156, .25), group = new T.Group(); scene.add(group);
  for (let n = i32(), k = 0; k < n; k++) {
    const len = dv.getUint8(o++), key = new TextDecoder().decode(new Uint8Array(buf, o, len)); o += len;
    const s = f32(), q = f32(), vc = i32(), p = new Float32Array(vc * 3), uv = new Float32Array(vc * 2);
    for (let i = 0; i < vc; i++) { p[i * 3] = dv.getInt16(o, true) / s; p[i * 3 + 1] = dv.getInt16(o + 2, true) / s; p[i * 3 + 2] = -dv.getInt16(o + 4, true) / s; o += 6; }
    for (let i = 0; i < vc * 2; i++, o += 2) uv[i] = dv.getInt16(o, true) / q;
    const tc = i32(), ix = new Uint32Array(tc);
    for (let i = 0; i < tc; i += 3, o += 12) { ix[i] = dv.getInt32(o + 4, true); ix[i + 1] = dv.getInt32(o, true); ix[i + 2] = dv.getInt32(o + 8, true); }
    const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(p, 3)); g.setAttribute('uv', new T.BufferAttribute(uv, 2)); g.setIndex(new T.BufferAttribute(ix, 1));
    g.computeVertexNormals();
    const name = key.slice(2), near = key[0] !== 'f'; if (/Leaves (G|O|A)/.test(name)) round(g);
    if (/Pavement|Plaza|Grass|City Road/.test(name)) ground.add(p, ix, name === 'Grass');
    const me = new T.Mesh(g, near ? mats[name] : dusk(mats, name)); me.receiveShadow = true; me.castShadow = near && !/Road|White|Yellow|Puddle|Water|Pavement|Grass|Plaza|Leaves|Skyline/.test(name); me.name = key;
    group.add(me); if (key[0] === 'n' && /^Leaves (G|O|A)/.test(name)) { mats[name].color.multiplyScalar(.45); group.add(foliage(g, mats[name], touch ? 9000 : 30000)); }
  }
  const palace = makePalace(scene, pal, hts, stone);
  const walls = info.walls.map(([x, z, hx, hz, yaw, top]) => ({ x, z: -z, hx, hz, c: Math.cos(yaw * Math.PI / 180), s: Math.sin(yaw * Math.PI / 180), top, r: Math.hypot(hx, hz) }));
  return { mats, walls, lamps: info.lamps.map(l => new T.Vector3(l[0], l[1], -l[2])), ground, palace, stone, group };
}

const touch = matchMedia('(pointer: coarse)').matches;
let sprig = null;
/** One twig with eleven leaves, drawn once; its alpha cuts the cards. */
function twig() {
  if (sprig) return sprig; const c = document.createElement('canvas'); c.width = c.height = 128; const x = c.getContext('2d'); x.strokeStyle = '#6b5a45'; x.lineWidth = 2.4; x.beginPath(); x.moveTo(64, 126); x.quadraticCurveTo(58, 70, 66, 14); x.stroke();
  for (let i = 0; i < 11; i++) { const t = i / 10, y = 112 - t * 96, side = i % 2 ? 1 : -1, l = 30 - t * 8; x.save(); x.translate(62 + Math.sin(t * 3) * 2, y); x.rotate(i === 10 ? 0 : side * (1.05 - t * .35)); const v = 175 + (i * 47 % 70), g = x.createLinearGradient(-8, 0, 8, 0); g.addColorStop(0, `rgb(${v},${v},${v})`); g.addColorStop(.5, `rgb(${v * .8 | 0},${v * .8 | 0},${v * .8 | 0})`); g.addColorStop(1, `rgb(${Math.min(255, v + 20)},${Math.min(255, v + 20)},${v})`); x.fillStyle = g; x.beginPath(); x.moveTo(0, 0); x.bezierCurveTo(-l * .42, -l * .35, -l * .30, -l * .8, 0, -l); x.bezierCurveTo(l * .30, -l * .8, l * .42, -l * .35, 0, 0); x.fill(); x.restore(); }
  sprig = new T.CanvasTexture(c); sprig.colorSpace = T.SRGBColorSpace; sprig.anisotropy = 4; return sprig;
}
/** Leaves on the outside of each crown, so that a tree reads as a tree and not as a smooth mass. */
function foliage(src, mat, n) {
  const p = src.attributes.position, no = src.attributes.normal, ix = src.index.array, tris = ix.length / 3, sum = new Float32Array(tris), A = new T.Vector3(), B = new T.Vector3(), C = new T.Vector3(), N = new T.Vector3(), U = new T.Vector3(), V = new T.Vector3(); let all = 0;
  for (let i = 0; i < tris; i++) { A.fromBufferAttribute(p, ix[i * 3]); B.fromBufferAttribute(p, ix[i * 3 + 1]); C.fromBufferAttribute(p, ix[i * 3 + 2]); all += B.sub(A).cross(C.sub(A)).length(); sum[i] = all; }
  let s = 5; const r = () => (s = s * 16807 % 2147483647) / 2147483647, P = new Float32Array(n * 12), M = new Float32Array(n * 12), W = new Float32Array(n * 8), K = new Float32Array(n * 12), I = new Uint32Array(n * 6);
  for (let k = 0; k < n; k++) {
    let lo = 0, hi = tris - 1; const at = r() * all; while (lo < hi) { const m = lo + hi >> 1; if (sum[m] < at) lo = m + 1; else hi = m; } let a = r(), b = r(); if (a + b > 1) { a = 1 - a; b = 1 - b; } const [i0, i1, i2] = [ix[lo * 3], ix[lo * 3 + 1], ix[lo * 3 + 2]];
    A.fromBufferAttribute(p, i0); B.fromBufferAttribute(p, i1); C.fromBufferAttribute(p, i2); A.addScaledVector(B.sub(A), a).addScaledVector(C.sub(A.clone().addScaledVector(B, -a)), b); N.fromBufferAttribute(no, i0);
    V.set(N.x + r() * 1.5 - .75, N.y * .8 + r() * 1.3 - .75, N.z + r() * 1.5 - .75).normalize(); U.set(r() - .5, r() - .5, r() - .5).cross(V).normalize(); const z = .20 + r() * .20, tone = .55 + r() * .8, warm = r();
    for (let q = 0; q < 4; q++) { const u = q % 2, v = q >> 1, o = (k * 4 + q) * 3; for (let c = 0; c < 3; c++) P[o + c] = A.getComponent(c) - V.getComponent(c) * .10 + U.getComponent(c) * (u - .5) * z * 1.5 + V.getComponent(c) * v * z * 1.7; M.set([N.x, N.y, N.z], o); K.set([tone * (1 + warm * .25), tone, tone * (1 - warm * .3)], o); W.set([u, v], (k * 4 + q) * 2); } I.set([0, 1, 2, 1, 3, 2].map(v => v + k * 4), k * 6);
  }
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(P, 3)); g.setAttribute('normal', new T.BufferAttribute(M, 3)); g.setAttribute('uv', new T.BufferAttribute(W, 2)); g.setAttribute('color', new T.BufferAttribute(K, 3)); g.setIndex(new T.BufferAttribute(I, 1));
  const m = new T.MeshStandardMaterial({ map: twig(), alphaTest: .45, side: T.DoubleSide, vertexColors: true, roughness: .62, envMapIntensity: .5 }); m.color.copy(mat.color).multiplyScalar(3.1); const me = new T.Mesh(g, enchant(m, 'leaf')); me.receiveShadow = true; me.name = 'leaves'; return me;
}

/** Far buildings sit in the same darkness as the air around them. */
function dusk(mats, name) { const k = 'far ' + name; if (mats[k]) return mats[k]; const m = mats[name].clone(); m.color.multiplyScalar(/Plaster|Pavement|Plaza|Roof|Brick/.test(name) ? .34 : .7); return mats[k] = enchant(m, m.emissiveMap ? 'window' : ''); }

/** Leaf clumps shade as one round mass instead of as separate faces. */
function round(g) {
  const p = g.attributes.position, n = g.attributes.normal, at = new Map(), key = i => `${Math.round(p.getX(i) * 40)},${Math.round(p.getY(i) * 40)},${Math.round(p.getZ(i) * 40)}`;
  for (let i = 0; i < p.count; i++) { const k = key(i), a = at.get(k) || [0, 0, 0]; a[0] += n.getX(i); a[1] += n.getY(i); a[2] += n.getZ(i); at.set(k, a); }
  for (let i = 0; i < p.count; i++) { const a = at.get(key(i)), l = Math.hypot(...a) || 1; n.setXYZ(i, a[0] / l, a[1] / l, a[2] / l); }
}

function makeLampMap(lamps) {
  const N = 512, d = new Float32Array(N * N);
  for (const [x, , zu] of lamps) {
    const z = -zu, cx = (x - RECT.x) / RECT.w * N, cz = (z - RECT.z) / RECT.h * N, r = 26;
    for (let j = Math.max(0, cz - r | 0); j < Math.min(N, cz + r); j++) for (let i = Math.max(0, cx - r | 0); i < Math.min(N, cx + r); i++) {
      const m = Math.hypot((i + .5 - cx) * RECT.w / N, (j + .5 - cz) * RECT.h / N), k = 1 / (1 + (m / 4.2) ** 2); d[j * N + i] += k * k * Math.max(0, 1 - m / 19);
    }
  }
  const h = new Uint16Array(N * N); d.forEach((v, i) => h[i] = T.DataUtils.toHalfFloat(v));
  const t = new T.DataTexture(h, N, N, T.RedFormat, T.HalfFloatType); t.minFilter = t.magFilter = T.LinearFilter; t.needsUpdate = true; shared.uLampMap.value = t;
}

/** Height of the walkable ground, drawn once into a grid from the real pavement and road shapes. */
class Ground {
  constructor(x, z, w, h, s) { Object.assign(this, { x, z, s, nx: w / s | 0, nz: h / s | 0 }); this.y = new Float32Array(this.nx * this.nz); this.grass = new Uint8Array(this.nx * this.nz); }
  add(p, ix, grass) {
    for (let t = 0; t < ix.length; t += 3) {
      const [a, b, c] = [ix[t] * 3, ix[t + 1] * 3, ix[t + 2] * 3], y = Math.max(p[a + 1], p[b + 1], p[c + 1]); if (y > .6 || y < -.02 || Math.abs(p[a + 1] - p[b + 1]) + Math.abs(p[a + 1] - p[c + 1]) > .05) continue;
      const X = [p[a], p[b], p[c]].map(v => (v - this.x) / this.s), Z = [p[a + 2], p[b + 2], p[c + 2]].map(v => (v - this.z) / this.s);
      const D = (X[1] - X[0]) * (Z[2] - Z[0]) - (X[2] - X[0]) * (Z[1] - Z[0]); if (Math.abs(D) < 1e-6) continue;
      for (let j = Math.max(0, Math.min(...Z) | 0); j <= Math.min(this.nz - 1, Math.max(...Z)); j++) for (let i = Math.max(0, Math.min(...X) | 0); i <= Math.min(this.nx - 1, Math.max(...X)); i++) {
        const u = ((i + .5 - X[0]) * (Z[2] - Z[0]) - (X[2] - X[0]) * (j + .5 - Z[0])) / D, v = ((X[1] - X[0]) * (j + .5 - Z[0]) - (i + .5 - X[0]) * (Z[1] - Z[0])) / D;
        if (u >= -.001 && v >= -.001 && u + v <= 1.001) { const k = j * this.nx + i; if (y >= this.y[k]) { this.y[k] = y; this.grass[k] = grass ? 255 : 0; } }
      }
    }
  }
  at(x, z) { const i = (x - this.x) / this.s | 0, j = (z - this.z) / this.s | 0; return i < 0 || j < 0 || i >= this.nx || j >= this.nz ? 0 : this.y[j * this.nx + i]; }
}

const STONE_HEAD = '#define float2 vec2\n#define float3 vec3\n#define float4 vec4\n#define frac fract\n#define lerp mix\n#define saturate(x) clamp(x,0.,1.)\n#define ddx dFdx\n#define ddy dFdy\n';

function makePalace(scene, buf, hts, stone) {
  const dv = new DataView(buf); let o = 0; const s = dv.getFloat32(0, true), n = dv.getInt32(4, true); o = 8;
  const p = new Float32Array(n * 3), no = new Float32Array(n * 3), co = new Float32Array(n * 4);
  for (let i = 0; i < n; i++, o += 6) { p[i * 3] = dv.getInt16(o, true) / s; p[i * 3 + 1] = dv.getInt16(o + 2, true) / s; p[i * 3 + 2] = -dv.getInt16(o + 4, true) / s; }
  for (let i = 0; i < n; i++, o += 4) { no[i * 3] = dv.getInt8(o) / 127; no[i * 3 + 1] = dv.getInt8(o + 1) / 127; no[i * 3 + 2] = -dv.getInt8(o + 2) / 127; }
  for (let i = 0; i < n * 4; i++) co[i] = dv.getUint8(o++) / 255;
  const ni = dv.getInt32(o, true); o += 4; const ix = new Uint32Array(ni); for (let i = 0; i < ni; i++, o += 4) ix[i] = dv.getInt32(o, true);
  const u16 = new Uint16Array(hts), hf = new Uint16Array(u16.length); u16.forEach((v, i) => hf[i] = T.DataUtils.toHalfFloat(v / 100 - 20));
  const hm = new T.DataTexture(hf, 256, 256, T.RedFormat, T.HalfFloatType); hm.minFilter = hm.magFilter = T.LinearFilter; hm.needsUpdate = true;
  const g = new T.BufferGeometry(); g.setAttribute('position', new T.BufferAttribute(p, 3)); g.setAttribute('normal', new T.BufferAttribute(no, 3)); g.setAttribute('tint', new T.BufferAttribute(co, 4)); g.setIndex(new T.BufferAttribute(ix, 1));
  const V = (...a) => ({ value: new T.Vector3(...a) }), un = { HM: { value: hm }, H: V(.020, .017, .024), U: V(.055, .078, .16), K: V(.020, .026, .050), G: V(2.7, .42, .055), D: V(-.62, .42, .66), F: V(-4, 230, .16) };
  const m = new T.ShaderMaterial({ side: T.DoubleSide, glslVersion: T.GLSL3, uniforms: un,
    vertexShader: 'in vec4 tint;out vec4 c;out vec3 n,w;void main(){c=tint;n=normal;vec4 q=modelMatrix*vec4(position,1.);w=q.xyz;gl_Position=projectionMatrix*viewMatrix*q;}',
    fragmentShader: STONE_HEAD + stone + `in vec4 c;in vec3 n,w;out highp vec4 pc_o;uniform vec3 H,U,K,G,D,F;uniform sampler2D HM;
float clr(vec3 a){vec2 u=(a.xz-vec2(-280.,-285.))/560.;float i=step(0.,u.x)*step(u.x,1.)*step(0.,u.y)*step(u.y,1.);return a.y-textureLod(HM,u,0.).r*i;}
float shd(vec3 a,vec3 d){float l=1.,t=4.;for(int k=0;k<14;k++){l=min(l,.5+clr(a+d*t)*9./t);t*=1.34;}return smoothstep(0.,1.,clamp(l,0.,1.));}
float hol(vec3 a,vec3 m){float o=0.;for(int k=0;k<8;k++){float g=float(k)*2.39996,r=2.5+3.2*float(k);vec3 q=a+m*1.5+vec3(cos(g),0.,sin(g))*r;o+=clamp(.55+clr(q+vec3(0.,r*.55,0.))/(r*1.5),0.,1.);}return o*.125;}
void main(){vec3 m=normalize(n+vec3(0.,1e-4,0.));vec3 W=vec3(w.x,w.y,-w.z);m.z=-m.z;vec3 at=W-vec3(-20.,-14.,700.);float fine=clamp(1.6-length(fwidth(W))*1.1,0.,1.);vec3 b=stoneBlocks(at,m,fine),raw=m;m=stoneNormal(W,m,b.x+.9*stoneFbm(at*.13));if(dot(m,raw)<0.)m=raw;
vec3 d=normalize(vec3(D.x,D.y,-D.z));float op=hol(at,raw),cl=shd(at+raw*1.2,d);vec3 l=U*clamp(dot(m,d),0.,1.)*cl+K*(.62+.38*m.y)*(.22+.78*op*op);vec3 o=stoneColor(at,raw,c.rgb,b,fine)*l*(1.-.45*b.y);
float u=clamp((w.y-F.x)/F.y,0.,1.),bank=stoneFbm(vec3(W.x*.006,W.y*.022,W.z*.006)),h=clamp(mix(.78,F.z,u*u*(3.-2.*u))+(bank-.5)*.75*(1.-u),0.,1.);o=mix(o,H,h);
float sp=c.a<.4?.55+.9*stoneNoise(at*.5):.72+.56*stoneNoise(at*.35+5.);o+=G*c.a*sp*(1.-.5*b.y)*(1.-.8*h);pc_o=vec4(o,1.);}` });
  const mesh = new T.Mesh(g, m); mesh.position.set(-20, -14, -700); scene.add(mesh);
  // The smoke that climbs to the crown.
  const smoke = new T.MeshBasicMaterial({ color: 0x030204, transparent: true, opacity: .5, fog: false, depthWrite: false });
  for (let i = 0; i < 18; i++) {
    const a = (i * 7919 + 13) % 997 / 997, b = (i * 3571 + 77) % 991 / 991, from = new T.Vector3((a * 2 - 1) * 330, 26 + 22 * b, -330 - 160 * b), top = new T.Vector3(-20, 394, -868), pts = [];
    for (let k = 0; k < 22; k++) { const t = k / 21, q = from.clone().lerp(top, t * t * (.4 + .6 * t)); q.y = from.y + (top.y - from.y) * (1 - (1 - t) ** 1.25); const w = Math.sin(t * Math.PI) * 9; q.x += Math.sin(i * 1.7 + t * 7) * w; q.z += Math.cos(i * 1.7 + t * 6) * w; pts.push(q); }
    scene.add(new T.Mesh(new T.TubeGeometry(new T.CatmullRomCurve3(pts), 60, .55, 5), smoke));
  }
  return { mesh, uniforms: un };
}

export function makeSky(scene, stone) {
  const u = { a: { value: new T.Color(.0065, .0095, .021) }, b: shared.uFog, t: shared.uTime, w: { value: new T.Color(.20, .055, .018) } };
  const d = new T.Mesh(new T.SphereGeometry(1800, 48, 32), new T.ShaderMaterial({ side: T.BackSide, depthWrite: false, glslVersion: T.GLSL3, uniforms: u,
    vertexShader: 'out vec3 v;void main(){v=normalize(position);gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
    fragmentShader: STONE_HEAD + stone + `in vec3 v;out highp vec4 pc_o;uniform vec3 a,b,w;uniform float t;
void main(){vec3 d=normalize(v);float h=pow(clamp(d.y,0.,1.),.5);vec3 c=mix(b,a,h);vec2 q=d.xz/(max(d.y,0.)+.16);vec3 p=vec3(q*1.15+vec2(t*.004,0.),3.+t*.003);
float f=stoneFbm(p+1.6*stoneFbm(p*.8+4.)),e=stoneFbm(vec3(q*4.1,9.)+f*2.),cl=smoothstep(.44,.68,f*.8+e*.22)*smoothstep(-.02,.10,d.y);
float k=max(dot(d,normalize(vec3(-.03,.36,-1.))),0.);vec3 em=w*(pow(k,7.)*.36+pow(k,40.)*.75);vec3 moon=vec3(.10,.14,.24)*pow(max(dot(d,normalize(vec3(.62,.62,-.35))),0.),10.);
vec3 lit=mix(b*1.5,b*.30,smoothstep(.42,.72,f))+em*(1.25-f)*1.3+moon*(1.1-f)*1.6;c=mix(c+em*.5+moon,lit,cl*.92);pc_o=vec4(c,1.);}` }));
  d.renderOrder = -9; d.frustumCulled = false; scene.add(d); return d;
}

/** Real blades around the camera, only where the park has lawn. They stand grey while the district is dead. */
export function makeGrass(scene, ground, n = 26000) {
  const t = new T.DataTexture(ground.grass, ground.nx, ground.nz, T.RedFormat); t.unpackAlignment = 1; t.minFilter = t.magFilter = T.LinearFilter; t.needsUpdate = true;
  const g = new T.InstancedBufferGeometry(), p = [], ix = []; for (let b = 0; b < 4; b++) { const a = b * 1.7, dx = Math.cos(a), dz = Math.sin(a), o = p.length / 4, ox = Math.cos(b * 2.4) * .10 * b, oz = Math.sin(b * 2.4) * .10 * b; for (let k = 0; k < 3; k++) { const h = k / 3, w = .017 * (1 - h * .7); p.push(ox - dx * w, h, oz - dz * w, b, ox + dx * w, h, oz + dz * w, b); } p.push(ox, 1, oz, b); ix.push(o, o + 1, o + 2, o + 1, o + 3, o + 2, o + 2, o + 3, o + 4, o + 3, o + 5, o + 4, o + 4, o + 5, o + 6); }
  g.setAttribute('position', new T.Float32BufferAttribute(p, 4)); g.setIndex(ix); const s = new Float32Array(n * 4); for (let i = 0; i < n; i++) s.set([Math.random() * 44, Math.random() * 44, Math.random(), Math.random()], i * 4); g.setAttribute('seed', new T.InstancedBufferAttribute(s, 4)); g.instanceCount = n;
  const u = { ...shared, uMask: { value: t }, uAt: { value: new T.Vector3() }, uKeeper: { value: new T.Vector3() }, uGlowAt: { value: new T.Vector3() }, uGlowK: { value: 1 } };
  const m = new T.ShaderMaterial({ side: T.DoubleSide, uniforms: u, vertexShader: `precision highp float;attribute vec4 seed;uniform sampler2D uMask;uniform vec3 uAt,uKeeper;varying vec3 w;varying float k,r;${COMMON.replace('uniform float uTime', 'uniform highp float uTime')}
void main(){vec2 c=mod(seed.xy-uAt.xz,44.)-22.+uAt.xz;vec2 u=(c-vec2(${ground.x.toFixed(1)},${ground.z.toFixed(1)}))/vec2(${(ground.nx * ground.s).toFixed(1)},${(ground.nz * ground.s).toFixed(1)});float g=texture2D(uMask,u).r;float d=distance(c,uAt.xz);float a=life(vec3(c.x,.2,c.y)).x;
float patch_=smoothstep(.25,.7,n2(c*.33));float h=(.10+.20*seed.z)*(.45+.75*patch_)*mix(.75,1.15,a)*step(.6,g)*smoothstep(21.,13.,d);vec3 p=vec3(position.x,position.y*h,position.z);float s=sin(seed.w*6.28),q=cos(seed.w*6.28);p.xz=mat2(q,-s,s,q)*p.xz;
float bend=position.y*position.y;p.xz+=bend*h*(vec2(sin(uTime*1.4+c.x*.5+c.y*.3),cos(uTime*1.1+c.y*.6))*.22+vec2(seed.z-.5,seed.w-.5)*mix(1.5,.8,a));vec2 away=c-uKeeper.xz;float f=smoothstep(.75,.1,length(away));p.xz+=normalize(away+.001)*f*bend*.16;p.y*=1.-f*.6;
w=vec3(c.x+p.x,.155+p.y,c.y+p.z);k=position.y;r=seed.z;gl_Position=h<.02?vec4(2.,2.,2.,1.):projectionMatrix*viewMatrix*vec4(w,1.);}`,
    fragmentShader: `precision highp float;varying vec3 w;varying float k,r;uniform vec3 uGlowAt;uniform float uGlowK;${COMMON}
void main(){vec2 l=life(w);vec3 dead=mix(vec3(.060,.058,.066),vec3(.125,.112,.105),r),live=mix(vec3(.030,.085,.030),vec3(.10,.19,.045),r);vec3 c=mix(dead,live,l.x)*(.25+.95*k);vec3 li=vec3(.42,.50,.72)+vec3(1.,.53,.21)*lampAt(w)*l.x*uLampK*1.3;float d=distance(w,uGlowAt);li+=vec3(1.,.50,.18)*uGlowK*3.2/(1.+d*d*.55);c=c*li+vec3(1.,.36,.07)*l.y*k*1.8;gl_FragColor=vec4(airy(c,w),1.);}` });
  const me = new T.Mesh(g, m); me.frustumCulled = false; scene.add(me); return { me, u };
}
