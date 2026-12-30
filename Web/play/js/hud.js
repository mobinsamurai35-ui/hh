// The interface: Persian text, thin bars, titles, prompts, menus and the touch controls.
import * as T from 'three';
import { setVolume } from './sound.js';
import { Forge } from './forge.js';
const $ = id => document.getElementById(id), fa = n => Math.round(n).toLocaleString('fa'), put = (id, t) => { $(id).textContent = t; };

export class Hud {
  constructor(G) {
    this.G = G; this.ghost = 100; this.v = new T.Vector3(); $('go').onclick = () => G.begin(); $('resume').onclick = () => G.resume(); $('again').onclick = () => { G.reset(false); G.resume(); }; $('stay').onclick = () => { $('end').hidden = true; G.resume(); }; $('anew').onclick = () => { $('end').hidden = true; G.reset(false); G.resume(); };
    $('sens').oninput = e => { G.sens = +e.target.value; this.keep(); }; $('vol').oninput = e => { G.vol = +e.target.value; setVolume(G.vol); this.keep(); }; $('full').onclick = () => { try { document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen()?.catch?.(() => { }); } catch { /* not allowed here */ } };
    try { const s = JSON.parse(localStorage.getItem('lamplit-play') || '{}'); if (s.sens) { G.sens = $('sens').value = s.sens; } if (s.vol !== undefined) { G.vol = $('vol').value = s.vol; } } catch { /* fine without */ } G.sens = +$('sens').value; G.vol = +$('vol').value;
  }
  keep() { try { localStorage.setItem('lamplit-play', JSON.stringify({ sens: this.G.sens, vol: this.G.vol })); } catch { /* fine without */ } }
  progress(k) { $('fill').style.width = k * 100 + '%'; put('pct', `آماده می‌شود، ${fa(k * 100)}٪`); }
  ready() { $('load').hidden = true; $('go').hidden = false; $('go').focus?.({ preventScroll: true }); document.body.classList.add('ready'); }
  fail(e) { put('pct', 'این مرورگر نتوانست بازی را باز کند. با کرومِ به‌روز روی کامپیوتر امتحان کن. (' + (e?.message || e) + ')'); }
  starting() { $('go').disabled = true; put('go', 'یک لحظه...'); }
  playing() { $('menu').hidden = true; $('hud').hidden = false; }
  pause(on) { $('pause').hidden = !on; }
  title(a, b) { put('t1', a); put('t2', b); const e = $('title'); e.classList.remove('on'); void e.offsetWidth; e.classList.add('on'); }
  say(who, line) { put('who', who); $('who').hidden = !who; put('line', line); const e = $('say'); e.classList.add('on'); clearTimeout(this.sayT); this.sayT = setTimeout(() => e.classList.remove('on'), 2600 + line.length * 55); }
  count(n) { [...$('lamps').children].forEach((e, i) => e.classList.toggle('lit', i < n)); }
  prompt(t, k = 0, no = false) { const e = $('prompt'); e.classList.toggle('on', !!t); if (t) { put('ptext', t); $('pbar').style.transform = `scaleX(${k})`; e.classList.toggle('no', no); } $('b-use')?.classList.toggle('on', !!t && !no); }
  boss(f) { this.foe = f; this.bg = 1; $('boss').classList.toggle('on', !!f); if (f) put('bname', f.k.name); }
  hurt(n) { this.G.grade.uniforms.uHurt.value = Math.min(1.2, .5 + n * .02); }
  heal() { } edge() { this.G.shake(.08); $('vit').classList.add('glint'); setTimeout(() => $('vit').classList.remove('glint'), 220); }
  need() { const e = $('vit'); e.classList.remove('need'); void e.offsetWidth; e.classList.add('need'); }
  freed() { $('form').hidden = false; const b = $('b-form'); if (b) b.hidden = false; }
  died() { $('dead').classList.add('on'); } back() { $('dead').classList.remove('on'); }
  end() { const G = this.G, m = Math.floor(G.clock / 60), s = Math.floor(G.clock % 60); put('etime', `${fa(m)} دقیقه و ${fa(s)} ثانیه`); put('edead', G.deaths ? `${fa(G.deaths)} بار` : 'هیچ'); G.mode = 'pause'; document.exitPointerLock?.(); $('end').hidden = false; }
  update(dt) {
    const G = this.G, P = G.player; if (!P || G.mode === 'title') return; const w = (id, v) => { $(id).style.transform = `scaleX(${Math.max(0, Math.min(1, v))})`; }; if (!this.forge && G.forgeText) { try { this.forge = new Forge(G.forgeText); } catch (e) { console.error(e); G.forgeText = null; } } if (this.forge) { this.forge.wear(P.form); this.forge.power = P.light > 90 ? 1.2 : .6; this.forge.update(dt, P.light / 100, P.hp / 100, P.st / 100, this.foe ? Math.max(0, this.foe.hp / this.foe.k.hp) : null); } if (this.fm !== P.form) { this.fm = P.form; put('nm', P.form === 'toll' ? 'تول‌واردن' : 'کیان'); } if (this.sn !== P.sips) { this.sn = P.sips; put('sips', fa(P.sips)); }
    const W = innerWidth, H = innerHeight, v = this.v, place = (e, p, y, m = 44) => { v.set(p.x, y, p.z).project(G.cam); let x = v.x, z = v.y; const back = v.z > 1; if (back) { x = -x; z = -1; } const sx = Math.max(m, Math.min(W - m, (x * .5 + .5) * W)), sy = Math.max(m + 110 * (m > 0), Math.min(H - m - 120, (.5 - z * .5) * H)); e.style.transform = `translate(${sx}px,${sy}px)`; };
    let near = null, nd = 1e9; if (G.boss?.alive && G.boss.asleep) { near = G.boss.p; nd = near.distanceTo(P.p); } else if (!G.boss) for (const l of G.lampSet) if (!l.lit) { const d = l.p.distanceTo(P.p); if (d < nd) { nd = d; near = l.p; } } const mk = $('mark'); mk.hidden = !near || nd < 5 || !!G.cine; if (near) { place(mk, near, 5.6); put('dist', fa(nd) + ' متر'); }
    const L = $('lock'); L.hidden = !G.locked || !!G.cine; if (G.locked) { const c = G.locked.chest(); place(L, c, c.y, 0); }
    G.foes.forEach(f => { if (f.seen > 0) f.seen -= dt; }); const F = G.locked && !G.locked.k.boss ? G.locked : G.foes.find(f => f.seen > 0 && f.alive && !f.k.boss), e = $('foe'); e.hidden = !F; if (F) { place(e, F.p, F.chest().y + .95 * (F.kind === 'brute' ? 1.35 : 1), 0); w('fhp', F.hp / F.k.hp); }
  }
  touch() {
    const G = this.G; document.body.classList.add('touch'); const S = $('stick'), K = $('knob'); let id = null, ox = 0, oy = 0, lid = null, lx = 0, ly = 0;
    S.addEventListener('touchstart', e => { const t = e.changedTouches[0]; id = t.identifier; const r = S.getBoundingClientRect(); ox = r.left + r.width / 2; oy = r.top + r.height / 2; e.preventDefault(); }, { passive: false });
    const move = e => { for (const t of e.changedTouches) { if (t.identifier === id) { let x = (t.clientX - ox) / 52, y = (t.clientY - oy) / 52; const m = Math.hypot(x, y); if (m > 1) { x /= m; y /= m; } G.tx = x; G.ty = -y; G.keys.sprint = m > 1.55; K.style.transform = `translate(${x * 38}px,${y * 38}px)`; } if (t.identifier === lid) { G.look((t.clientX - lx) * 2.1, (t.clientY - ly) * 2.1); lx = t.clientX; ly = t.clientY; } } if (G.mode === 'play') e.preventDefault(); };
    const end = e => { for (const t of e.changedTouches) { if (t.identifier === id) { id = null; G.tx = G.ty = 0; G.keys.sprint = false; K.style.transform = ''; } if (t.identifier === lid) lid = null; } }; $('view').addEventListener('touchstart', e => { const t = e.changedTouches[0]; if (lid === null) { lid = t.identifier; lx = t.clientX; ly = t.clientY; } }, { passive: true }); addEventListener('touchmove', move, { passive: false }); addEventListener('touchend', end); addEventListener('touchcancel', end);
    for (const [b, k] of [['b-light', 'light'], ['b-heavy', 'heavy'], ['b-dodge', 'dodge'], ['b-cast', 'cast'], ['b-sip', 'sip'], ['b-form', 'form']]) $(b).addEventListener('touchstart', e => { G.player.ask(k); e.preventDefault(); }, { passive: false });
    for (const [b, k] of [['b-guard', 'guard'], ['b-use', 'use']]) { $(b).addEventListener('touchstart', e => { G.keys[k] = true; e.preventDefault(); }, { passive: false }); for (const v of ['touchend', 'touchcancel']) $(b).addEventListener(v, () => { G.keys[k] = false; }); } $('b-lock').addEventListener('touchstart', e => { G.lock(); e.preventDefault(); }, { passive: false }); $('b-pause').addEventListener('click', () => G.pause());
  }
}
