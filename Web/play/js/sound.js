// All sound was composed in code by the game's own SoundForge and saved as small MP3 files.
const names = ['city', 'palace', 'boss', 'wind', 'step', 'step2', 'step3', 'swing', 'swing_heavy', 'dodge', 'hit', 'hit_heavy', 'parry', 'hurt', 'tell', 'fall', 'kindle', 'revive', 'awaken', 'fire', 'ui_accept'];
let ctx, master; const buf = {}, raw = {}, loops = {};
export const loadSounds = tell => Promise.all(names.map(async n => { try { const r = await fetch(`./sound/${n}.mp3`); if (r.ok) { raw[n] = await r.arrayBuffer(); tell(raw[n].byteLength); } } catch { /* the game plays without sound */ } }));
export async function start(volume) {
  try { ctx = new (self.AudioContext || self.webkitAudioContext)(); await ctx.resume(); } catch { return; }
  master = ctx.createGain(); master.gain.value = volume; const c = ctx.createDynamicsCompressor(); master.connect(c); c.connect(ctx.destination);
  await Promise.all(Object.keys(raw).map(async n => { try { buf[n] = await ctx.decodeAudioData(raw[n]); } catch { /* skip */ } })); loop('wind', .5);
}
export const setVolume = v => { if (master) master.gain.value = v; };
export const quiet = on => { if (ctx) on ? ctx.suspend() : ctx.resume(); };
export function play(n, { gain = 1, rate = 1, at = null, ear = null } = {}) {
  if (!ctx || !buf[n]) return; const s = ctx.createBufferSource(), g = ctx.createGain(); s.buffer = buf[n]; s.playbackRate.value = rate * (.95 + Math.random() * .1);
  let v = gain, pan = 0; if (at && ear) { const dx = at.x - ear.p.x, dz = at.z - ear.p.z, d = Math.hypot(dx, dz); v *= 1 / (1 + (d / 7) ** 2); pan = d > .5 ? (dx * ear.r.x + dz * ear.r.z) / d * .7 : 0; if (v < .01) return; }
  g.gain.value = v; const p = ctx.createStereoPanner(); p.pan.value = Math.max(-1, Math.min(1, pan)); s.connect(g); g.connect(p); p.connect(master); s.start();
}
export function loop(n, gain, fade = 2.5) {
  if (!ctx || !buf[n]) return; let l = loops[n];
  if (!l) { if (!gain) return; const s = ctx.createBufferSource(), g = ctx.createGain(); s.buffer = buf[n]; s.loop = true; g.gain.value = 0; s.connect(g); g.connect(master); s.start(); l = loops[n] = { g, v: 0 }; }
  if (l.v === gain) return; l.v = gain; l.g.gain.cancelScheduledValues(ctx.currentTime); l.g.gain.setTargetAtTime(gain, ctx.currentTime, fade / 3);
}
