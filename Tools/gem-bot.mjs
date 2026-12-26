// Fetches every gem with the real keys: it stands on ground near one, runs and jumps for it, and has to stand on ground again
// with it, without falling. On the game's own clock (the link's "clock"), so a busy computer changes nothing.
//   film.mjs Tools/gem-bot.mjs --to <folder>      LEVELS="1 2" only those, GEM="tall wall" only gems with that in their name
// It says from where it was fetched and how far off that was: look whether a player gets to stand there.
const rad = Math.PI / 180, GRAVITY = 27.3;
const near = (v, g) => Math.hypot(v.x - g[0], v.z - g[2], v.q - g[3]);
async function fetch(f, level, gem, start, how) {
  const held = new Set();
  const set = async (k, on) => { if (on === held.has(k)) return; on ? held.add(k) : held.delete(k); await (on ? f.down(k) : f.up(k)); };
  const free = async () => { for (const k of [...held]) await set(k, false); };
  let w, was;
  const look = async () => { was = w; w = await f.ask('where'); return w; };
  const left = () => w.gemsLeft.find(o => o[4] === gem[4]);
  const steer = async (to, tight = 0.15) => {
    const lead = 0.06, v = k => was ? (w[k] - was[k]) * 60 * lead : 0;
    const dx = to[0] - w.x - v('x'), dz = to[2] - w.z - v('z'), dq = to[3] - w.q - v('q'), s = Math.sin(w.yaw * rad), c = Math.cos(w.yaw * rad);
    const ahead = dx * s + dz * c, right = dx * c - dz * s;
    await set('w', ahead > tight); await set('s', ahead < -tight); await set('d', right > tight); await set('a', right < -tight);
    await set('x', dq > tight); await set('z', dq < -tight);
  };
  await f.ask('put', start); await look(); // (the first answer may still be the old place)
  for (let n = 0; n < 40; n++) { await look(); if (n > 4 && (w.grounded || w.y < start.y - 7)) break; }
  for (let n = 0; n < 6; n++) await look();
  const lives = w.respawns, had = w.gems;
  if (!w.grounded || Math.hypot(w.x - start.x, w.z - start.z, w.q - start.q) > 0.4 || !left()) return null; // no ground there
  const stood = [w.x, w.y, w.z, w.q]; let t = 0, jumps = 0, air = 0, grab = null, idle = 0;
  for (; t < 200 && idle < 30; t++) {
    await look();
    if (w.respawns !== lives) { await free(); return 'fell'; }
    if (w.gems > had) { await free(); for (let n = 0; n < 25; n++) await look(); if (w.respawns !== lives) return 'fell after it'; return { stood, off: near({ x: stood[0], z: stood[2], q: stood[3] }, gem), jumps, secs: t / 60 }; }
    const g = left();
    if (!g && !grab) grab = [w.x, w.y, w.z, w.q];
    if (g) { gem = g; await steer(g); }
    else if (how.then === 'back') await steer(stood, 0.3);
    else if (how.then === 'on') await steer([grab[0] * 2 - stood[0], 0, grab[2] * 2 - stood[2], grab[3] * 2 - stood[3]], 0.3);
    else await steer([gem[0], 0, gem[2], gem[3]], 0.2);
    if (w.grounded && !grab && t > 40) idle++;
    if (grab) {
      // over a gap: the second jump, still to be had, brings you back up
      if (!w.grounded && jumps < 2 && was && w.y < was.y && w.y < Math.min(stood[1], gem[1] + 0.5) && how.save) { await set('space', false); await look(); await set('space', true); jumps = 2; for (let n = 0; n < 6; n++) await look(); }
      else await set('space', false);
      continue;
    }
    // up to it: its middle may be 1.35 over the feet; the feet are 0.1 under w.y
    const high = gem[1] - 1.3 - (w.y - 0.1), vy = was ? (w.y - was.y) * 60 : 0;
    if (w.grounded && jumps && air > 5) { jumps = 0; air = 0; await set('space', false); continue; }
    if (w.grounded && !jumps) { if (near(w, gem) < how.at) { await set('space', true); jumps = 1; air = 0; } }
    else if (jumps) {
      air++;
      const top = w.y - 0.1 + (vy > 0 ? vy * vy / 2 / GRAVITY : 0);
      if (jumps === 1 && air > 8 && vy < 1 && (gem[1] - 1.3 > top || (how.far && near(w, gem) > 0.8))) { await set('space', false); await look(); await set('space', true); jumps = 2; }
    }
  }
  await free(); return 'never got it';
}
export default async f => {
  await f.start({ width: 320, height: 180, packed: true });
  await f.ask('clock', { fps: 60 });
  const want = (process.env.LEVELS || '1 2 3 4 5 6 7 8 9 10 11').split(' '); let bad = 0, all = 0;
  for (const level of want) {
    await f.play(level, {}); for (let n = 0; n < 5; n++) await f.ask('where');
    const gems = (await f.ask('where')).gemsLeft.filter(g => !g[4].startsWith('worn') && (!process.env.GEM || g[4].includes(process.env.GEM)));
    for (const shown of gems) {
      all++;
      // where it hangs once you are near it: some keep to you
      const starts = [];
      for (const q of [0, 2, -2, 3.2, -3.2, 4.5, -4.5, 1, -1, 6, -6]) for (const r of [0, 2, 3.2, 4.5, 1, 6, 8]) for (let a = 0; a < (r ? 8 : 1); a++) {
        if (r && q && r > 3.3) continue;
        starts.push([r * Math.sin(a * 45 * rad), r * Math.cos(a * 45 * rad), q]);
      }
      if (shown[4].match(/^Gem/) && +level === 2) starts.splice(0, starts.length, ...[-3.4, -2.6, -4.4, -1.8, -5.5, -6.5, 3.4, 2.6, 4.4, 5.5, -1, 1, 0].map(q => [0, 0, q])); // it keeps to your x and z
      else if (+level === 10) { // round the spire
        const a = Math.atan2(shown[0], -shown[2]), r = Math.hypot(shown[0], shown[2]); starts.length = 0;
        for (const [u, q] of [[-3.2, 0], [3.2, 0], [0, -3.2], [0, 3.2], [0, 0], [-4.5, 0], [4.5, 0], [0, 4.5], [0, -4.5], [-2, 0], [2, 0], [0, 2], [0, -2], [-2.5, 2.5], [2.5, 2.5], [-2.5, -2.5], [2.5, -2.5], [6, 0], [-6, 0]])
          for (const at of [6.2, r]) starts.push([at * Math.sin(a + u / 6.2) - shown[0], -at * Math.cos(a + u / 6.2) - shown[2], q]);
      } else starts.sort((a, b) => Math.abs(Math.hypot(...a) - 3.4) - Math.abs(Math.hypot(...b) - 3.4)); // a good run at it first
      let got = null; const why = {}; let stands = 0;
      for (const s of starts) {
        const start = { x: shown[0] + s[0], y: shown[1] + 0.9, z: shown[2] + s[1], q: shown[3] + s[2] };
        for (const how of [{ at: 9, then: 'on' }, { at: 1.8, then: 'on', far: true }, { at: 9, then: 'back', far: true }, { at: 2.6, then: 'stay' }, { at: 0, then: 'on', save: true }, { at: 0, then: 'back', save: true }, { at: 0, then: 'stay' }]) {
          const r = await fetch(f, level, shown, start, how);
          if (r === null) break; // no ground there
          stands++;
          if (typeof r === 'string') { why[r] = (why[r] || 0) + 1; continue; }
          got = r; break;
        }
        if (got || stands > 30) break;
      }
      if (!got) bad++;
      const n = v => +v.toFixed(1);
      console.log(`${got ? 'ok ' : 'BAD'} ${level} ${shown[4]} [${shown.slice(0, 4).map(n)}]: ` + (got ? `from [${got.stood.map(n)}], ${n(got.off)} off, ${got.jumps} jumps, ${n(got.secs)} s` : JSON.stringify(why)) + (stands > 6 && got ? `  after ${stands} tries` : ''));
    }
  }
  await f.ask('clock', { fps: 0 });
  console.log(bad ? `${bad} OF ${all} GEMS NOT FETCHED` : `ALL ${all} GEMS FETCHED`);
};
