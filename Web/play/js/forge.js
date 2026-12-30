// The forged interface: emblem, three bars and the boss bar are one piece of metal, drawn by the game's own LampForge file.
const linear = x => [1, 3, 5].map(i => { const v = parseInt(x.slice(i, i + 2), 16) / 255; return v < .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; });
const LOOK = { kian: [8, '#1a0f04', '#c98f3e', '#ffe7b8'], toll: [4, '#240a02', '#ff7420', '#ffdc9a'], boss: [4, '#240a02', '#ff7420', '#ffdc9a'] };
for (const k in LOOK) LOOK[k] = { id: LOOK[k][0], c: LOOK[k].slice(1).map(linear) };
const BOX = { vit: [-190, -165, 560, 195], boss: [-490, -110, 490, 110] };

export class Forge {
  constructor(source) {
    this.gl = document.createElement('canvas'); const g = this.g = this.gl.getContext('webgl2', { alpha: true, premultipliedAlpha: true, antialias: false }); this.now = this.was = LOOK.kian; this.change = 1; this.power = .6; this.T = 7;
    this.parts = { vit: { cv: document.getElementById('cv'), v: [1, 1, 1], w: [1, 1, 1] }, boss: { cv: document.getElementById('cb'), v: [1], w: [1] } }; for (const k in this.parts) this.parts[k].x = this.parts[k].cv.getContext('2d');
    const sh = (t, s) => { const o = g.createShader(t); g.shaderSource(o, s); g.compileShader(o); if (!g.getShaderParameter(o, g.COMPILE_STATUS)) throw new Error(g.getShaderInfoLog(o)); return o; }, p = g.createProgram();
    g.attachShader(p, sh(g.VERTEX_SHADER, '#version 300 es\nin vec2 a;out vec2 v;uniform vec4 box;void main(){v=mix(box.xy,box.zw,a);gl_Position=vec4(a*2.-1.,0,1);}'));
    g.attachShader(p, sh(g.FRAGMENT_SHADER, source.trim() + `
in vec2 v;out vec4 o;uniform float shape,idA,idB,change,t,power;uniform vec2 size;uniform vec4 fill;uniform vec3 trail,dA,bA,aA,dB,bB,aB;
void main(){vec4 c=forge(v,shape,size,fill,trail,idA,idB,change,t,dA,bA,aA,dB,bB,aB,power);o=vec4(pow(max(c.rgb,0.),vec3(1./2.2)),c.a);}`));
    g.linkProgram(p); if (!g.getProgramParameter(p, g.LINK_STATUS)) throw new Error(g.getProgramInfoLog(p)); g.useProgram(p);
    const b = g.createBuffer(); g.bindBuffer(g.ARRAY_BUFFER, b); g.bufferData(g.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), g.STATIC_DRAW); const L = g.getAttribLocation(p, 'a'); g.enableVertexAttribArray(L); g.vertexAttribPointer(L, 2, g.FLOAT, false, 0, 0);
    this.U = {}; for (const n of ['box', 'shape', 'idA', 'idB', 'change', 't', 'power', 'size', 'fill', 'trail', 'dA', 'bA', 'aA', 'dB', 'bB', 'aB']) this.U[n] = g.getUniformLocation(p, n);
  }
  wear(name) { if (LOOK[name] === this.now) return; this.was = this.now; this.now = LOOK[name]; this.change = 0; }   // The metal burns over from one being to the next.
  update(dt, light, hp, st, boss) {
    this.T += dt; this.change = Math.min(1, this.change + dt / 1.5); this.n = (this.n || 0) + 1; const ease = (p, i, v) => { p.v[i] += (v - p.v[i]) * Math.min(1, dt * 12); p.w[i] = p.v[i] > p.w[i] ? p.v[i] : p.w[i] + (p.v[i] - p.w[i]) * Math.min(1, dt * 1.7); }, V = this.parts.vit; ease(V, 0, light); ease(V, 1, hp); ease(V, 2, st);
    if (boss !== null) ease(this.parts.boss, 0, boss); else this.parts.boss.v[0] = this.parts.boss.w[0] = 1; if (this.n % 2) this.paint('vit', V); else if (boss !== null) this.paint('boss', this.parts.boss);
  }
  paint(k, p) {
    const { g, U } = this, boss = k === 'boss', q = Math.min(1.5, devicePixelRatio || 1), w = Math.round(p.cv.clientWidth * q), h = Math.round(p.cv.clientHeight * q); if (w < 4 || h < 4) return; if (p.cv.width !== w || p.cv.height !== h) { p.cv.width = w; p.cv.height = h; } if (this.gl.width < w || this.gl.height < h) { this.gl.width = Math.max(this.gl.width, w); this.gl.height = Math.max(this.gl.height, h); }
    const a = boss ? LOOK.boss : this.was, b = boss ? LOOK.boss : this.now; g.viewport(0, 0, w, h); g.scissor(0, 0, w, h); g.enable(g.SCISSOR_TEST); g.clearColor(0, 0, 0, 0); g.clear(g.COLOR_BUFFER_BIT);
    g.uniform4f(U.box, ...BOX[k]); g.uniform1f(U.shape, boss ? 1 : 0); g.uniform2f(U.size, boss ? 760 : 0, 0); if (boss) { g.uniform4f(U.fill, p.v[0], p.v[0], 1, 0); g.uniform3f(U.trail, p.w[0], p.w[0], 1); } else { g.uniform4f(U.fill, ...p.v.map(v => Math.max(0, v)), 0); g.uniform3f(U.trail, ...p.w.map(v => Math.max(0, v))); }
    g.uniform1f(U.idA, a.id); g.uniform1f(U.idB, b.id); g.uniform1f(U.change, boss ? 1 : this.change); g.uniform1f(U.t, this.T); g.uniform1f(U.power, boss ? .8 : this.power); ['dA', 'bA', 'aA'].forEach((n, i) => g.uniform3f(U[n], ...a.c[i])); ['dB', 'bB', 'aB'].forEach((n, i) => g.uniform3f(U[n], ...b.c[i]));
    g.drawArrays(g.TRIANGLE_STRIP, 0, 4); p.x.clearRect(0, 0, w, h); p.x.drawImage(this.gl, 0, this.gl.height - h, w, h, 0, 0, w, h);
  }
}
