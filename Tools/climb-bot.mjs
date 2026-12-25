// Climbs The spire with the real keys, stretch by stretch: proof that every one can be done, and a feel for how hard it is.
// It runs on the game's own clock (the link's "clock"), so a busy computer changes nothing.
//   film.mjs Tools/climb-bot.mjs --to <folder>      BOT="2 5" only those stretches, TRIES=3, TRACE=1 where it was all along
// A place is [angle round the spire, height of its ground, q], as in Spire.cs.
const rad = Math.PI / 180, WAY = 6.2;
export function bot(f) {
  const held = new Set(), log = [], trace = [];
  let a = 0, w = null, before = null;
  const set = async (k, on) => { if (on === held.has(k)) return; on ? held.add(k) : held.delete(k); await (on ? f.down(k) : f.up(k)); };
  const free = async () => { for (const k of [...held]) await set(k, false); };
  const look = async () => {
    before = w; const v = await f.ask('where'); let b = Math.atan2(v.x, -v.z) / rad;
    while (b < a - 180) b += 360; while (b > a + 180) b -= 360;
    a = b; w = { ...v, a, u: a * rad * WAY, r: Math.hypot(v.x, v.z), g: v.y - 0.15 };
    if (process.env.TRACE && !(trace.length && w.t - trace[trace.length - 1].t < 0.1)) trace.push({ t: w.t, s: `${w.t.toFixed(1)}: a${a.toFixed(0)} g${w.g.toFixed(1)} q${w.q.toFixed(1)} r${w.r.toFixed(1)} ${w.grounded ? '_' : '^'} ${[...held].join('')}` });
    return w;
  };
  const wait = async s => { const t = (w || await look()).t; while ((await look()).t < t + s); };
  const steer = async (to, tight = 0.2) => {
    const dt = before && w.t > before.t ? w.t - before.t : 1, du = (to[0] - w.a) * rad * WAY - (before ? (w.u - before.u) / dt * 0.05 : 0), dq = to[2] - w.q - (before ? (w.q - before.q) / dt * 0.05 : 0), dr = (to[3] || WAY) - w.r;
    await set('d', du > tight); await set('a', du < -tight); await set('x', dq > tight); await set('z', dq < -tight);
    await set('w', dr < -0.4); await set('s', dr > 0.4);
    return Math.hypot(du, dq);
  };
  const say = (why, to) => { log.push(`${why}${to ? ` (to ${to.map(n => +n.toFixed(1))})` : ''}: a ${w.a.toFixed(0)} ground ${w.g.toFixed(1)} q ${w.q.toFixed(1)} r ${w.r.toFixed(1)}`); return false; };
  const walk = async (to, secs = 3) => { const t = (await look()).t; while (w.t < t + secs) { await look(); if (await steer(to, 0.15) < 0.25 && w.grounded && Math.hypot(w.u - before.u, w.q - before.q) < 0.03) break; } await free(); };
  // one jump, or two when the way up is high, onto 'to'; from: walk there first
  const hop = async (to, from) => {
    if (from) await walk(from); else await look();
    const lives = w.respawns, t = w.t, two = to[1] - w.g > 1.2; let pressed = 1, was = w;
    await set('space', true);
    for (;;) {
      was = w; await look();
      if (w.respawns > lives) { w = was; await free(); return say('fell', to); }
      if (!two || pressed === 2) await steer(to);
      if (pressed === 1 && two && w.t > t + 0.2 && w.y <= was.y) { await set('space', false); await wait(0.03); await set('space', true); pressed = 2; }
      if (w.grounded && w.t > t + 0.25) { if (Math.abs(w.g - to[1]) < 0.35) break; if (w.t > t + 0.5) { await free(); return say('landed elsewhere', to); } }
      if (w.t > t + 4) { await free(); return say('took too long', to); }
    }
    await set('space', false); for (const u = w.t; w.t < u + 0.4;) { await look(); if (await steer(to) < 0.3) break; }
    await free(); return true;
  };
  // up between two walls: 'one' and 'two' push into them, until you stand at 'top'; 'over' leads off the end
  const tap = !!process.env.TAP; // only tapping Space gives lower kicks: that must do too
  const kick = async (one, two, top, over, secs = 9) => {
    const pos = () => one === 'x' || one === 'z' ? w.q : w.u; let side = one, kicks = 0; const t = (await look()).t, lives = w.respawns, passed = w.checkpoint;
    await set(side, true); await set('space', true); await wait(0.25); await set('space', false);
    while (w.t < t + secs && w.respawns === lives) {
      await look();
      if (w.grounded && w.g > top - 0.3 || w.checkpoint > passed) { await free(); log.push(`${kicks} kicks, ${(w.t - t).toFixed(1)} s`); return true; }
      if (w.y > top + 0.3) { await set(over === one ? two : one, false); await set(over, true); continue; }
      if (!w.grounded && before && w.t > before.t && Math.abs(pos() - before.u0) < 0.005) {
        await set('space', false); await wait(0.02); await set('space', true); await wait(0.03); kicks++;
        await set(side, false); side = side === one ? two : one; await set(side, true); await wait(tap ? 0.09 : 0.15); if (tap) await set('space', false); w.u0 = 1e9; continue;
      }
      if (w.grounded && w.t > t + 0.6) { await set('space', true); await wait(0.2); await set('space', false); }
      w.u0 = pos();
    }
    await free(); return say(`${kicks} kicks and not up`);
  };
  const start = async (n, angle) => { await f.ask('clock', { fps: 60 }); await f.play('The spire', n ? { checkpoint: n } : {}); a = angle; w = before = null; await look(); a = w.a; await wait(0.7); };
  return { f, set, free, look, wait, steer, walk, hop, kick, say, start, log, trace, get w() { return w; } };
}
const all = async (b, list) => { for (const [to, from] of list) if (!await b.hop(to, from)) return false; return true; };
export const stretches = {
  1: async b => { await b.start(0, 0); return all(b, [[[34, 5.1, 0], [17, 4, 0]], [[72, 6.2, 0], [44, 5, 0]], [[112, 7.3, 0], [82, 6, 0]], [[112, 8.2, 5], [112, 7, 1.8]], [[155, 9.3, 5], [126, 8, 5]], [[195, 10.4, 5], [165, 9, 5]], [[238, 11.5, 5], [205, 10, 5]]]); },
  2: async b => { await b.start(1, 238);
    return await all(b, [[[238, 12.6, 9.8], [238, 11, 7.1]], [[238, 13.8, 13.4], [238, 12, 10.7]], [[238, 15.3, 10.6], [238, 13, 12.6]], [[238, 16.9, 7.7], [238, 15, 9.5]]]) && (await b.walk([238, 17, 5.6]), b.kick('z', 'x', 22.9, 'z')); },
  3: async b => { await b.start(2, 238); if (!await b.hop([290, 23.4, 3], [250, 23, 3])) return false;
    const lives = b.w.respawns, t = b.w.t, walls = [4.3, 8.3, 12.3]; let was; await b.set('x', true);
    while (b.w.t < t + 9 && b.w.q < 16.4) { was = b.w; await b.look(); if (b.w.respawns > lives) { b.log.push(`carried to q ${was.q.toFixed(1)} ground ${was.g.toFixed(1)} a ${was.a.toFixed(0)} r ${was.r.toFixed(1)}, then fell`); await b.free(); return false; }
      if (b.w.q > walls[0]) { walls.shift(); await b.set('space', true); await b.wait(0.2); await b.set('space', false); } }
    await b.free(); b.say(`carried ${(b.w.t - t).toFixed(1)} s`); return b.hop([436, 31, 17], [397, 30, 16.5]); },
  4: async b => { await b.start(3, 436 - 360); return await b.hop([114, 32, 17.6], [88, 31, 17.6]) && b.kick('d', 'a', 38.6, 'd'); },
  5: async b => { await b.start(4, 146); const lives = b.w.respawns;
    for (const [from, cap, to] of [[[153, 38, 17.6], [176, 0, 17.6], [212, 42, 17.6]], [[212, 42, 18.2], [212, 0, 21.7], [212, 45.6, 25.8]], [[222, 45, 26.4], [247, 0, 26.4], null], [null, [281, 0, 26.4], [328, 52.4, 26.2]]]) {
      if (from) { await b.walk(from); await b.set('space', true); }
      let t = b.w.t, y = 1e9, up = false;
      while (b.w.t < t + 2.5 && !up) { await b.look(); await b.steer(cap); if (b.w.t > t + 0.2) await b.set('space', false); up = b.w.t > t + 0.25 && b.w.y > y + 0.1; y = b.w.y; }
      if (!up) { await b.free(); return b.say('not thrown by the cap', cap); }
      if (!to) continue;
      for (t = b.w.t; b.w.t < t + 3;) { await b.look(); await b.steer(to); if (b.w.respawns > lives || b.w.grounded && Math.abs(b.w.g - to[1]) < 0.4) break; }
      await b.free(); if (Math.abs(b.w.g - to[1]) > 0.4) return b.say('thrown, but elsewhere', to);
    }
    return true; },
  6: async b => { await b.start(5, 328);
    if (!await all(b, [[[366, 53.5, 26], [342, 52, 26]], [[400, 54.6, 25.4], [374, 53, 26]], [[400, 55.6, 22], [400, 54, 24.9]], [[434, 56.7, 22], [408, 55, 22]], [[468, 57.8, 22], [442, 56, 22]], [[502, 58.9, 22.4], [476, 57, 22]], [[502, 60.1, 26], [502, 58, 22.9]], [[536, 61.2, 26], [510, 59, 26]], [[536, 62.4, 26, 4.4]]])) return false;
    await b.set('w', true); const t = b.w.t; while (b.w.t < t + 4 && !b.w.finished) await b.look(); await b.free(); return b.w.finished || b.say('no balloon'); },
};
export default async f => {
  await f.start({ width: 960, height: 540, packed: true });
  let up = 0; const want = (process.env.BOT || '1 2 3 4 5 6').split(' '), tries = +process.env.TRIES || 3;
  for (const n of want) { let done = 0; for (let go = 1; go <= tries; go++) {
    const b = bot(f), t = Date.now(); let ok; try { ok = await stretches[n](b); } catch (e) { ok = e.stack.slice(0, 300); } await b.free();
    if (ok === true) done++;
    console.log(`stretch ${n} try ${go}: ${ok === true ? 'UP' : ok || 'no'} (${((Date.now() - t) / 1000).toFixed(1)} s) ${b.log.join(' | ')}`);
    if (ok !== true && process.env.TRACE) { console.log('   ' + b.trace.slice(-45).map(x => x.s).join('\n   ')); break; }
  } if (done) up++; }
  await f.ask('clock', { fps: 0 }); console.log(up === want.length ? 'ALL UP' : `ONLY ${up} OF ${want.length} UP`);
};
