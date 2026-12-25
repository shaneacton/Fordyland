// Comes down on every waddler and walker of a level at the front, the middle and the back of its head, at full speed with
// the direction held, without and with Space, and says where the bounce lands: it has to be on ground every time.
// In the game's own time (the link's "clock"), so a busy computer changes nothing.
// export default squash([{ level, checkpoint, z, q, top }], held): one entry for each waddler (z, q: where it walks; x: the
// one nearest to that x, when two walk at the same z); side: true for a walker along q. A script for Squench's film.mjs.
const FPS = 60, HEAD = 1.05, ABOVE = 3.4;
export const squash = (list, held, offs = [-0.75, -0.5, -0.25, 0, 0.25, 0.5, 0.75]) => async f => {
  await f.start({ width: 320, height: 180, packed: true });
  await f.ask('clock', { fps: FPS });
  let allBad = 0, thin = 0;
  for (const e of list) {
    const top = e.top == null ? 4 : e.top, key = e.side ? 'x' : 'w', ax = e.side ? 'q' : 'z', res = [];
    let run = held ? 5.3 : 1.95, aside = 0, at = e.side ? e.q : e.x || 0; // how far it goes while it comes down, and where the waddler is by then (W leans to the
    // middle of the way, where the camera looks: 'aside'): learnt as it tries
    const pick = w => w.waddlers.filter(o => e.side ? Math.abs(o[3] - e.q) < 3 && Math.abs(o[1] - top) < 0.6 : Math.abs(o[2] - e.z) < 0.4)
                                .sort((a, b) => e.side ? Math.abs(a[3] - e.q) - Math.abs(b[3] - e.q) : Math.abs(a[0] - (e.x || 0)) - Math.abs(b[0] - (e.x || 0)))[0];
    for (const off of offs) for (let again = 0; again < 4; again++) {
      const from = e.side ? { x: 0, z: e.z, q: at + off - run } : { x: at - aside, z: e.z + off - run, q: e.q };
      f.down(key); if (held) f.down('space');
      await f.play(e.level, { ...from, y: top + HEAD + ABOVE, checkpoint: e.checkpoint || 0 });
      let w = await f.ask('where'), hit = null, end = null, prev = w.y, last = pick(w), reached = null, sideways = 0; const d = w.respawns;
      for (let n = 0; n < 240 && !end; n++) {
        const o = hit ? null : pick(w); if (o) last = o;
        const before = w[ax]; w = await f.ask('where');
        if (w.finished) { end = hit == null ? 'missed' : 'ok'; break; } // into the balloon
        if (w.respawns === d && Math.abs(w[ax] - before) > 1) { end = 'missed'; hit = null; break; } // still being put there
        if (!hit && w.respawns === d && w.y > prev + 0.03 && n > 5) {
          hit = w[ax]; if (last) { at = e.side ? last[3] : last[0]; run += (hit - (e.side ? last[3] : last[2]) - off) * -1; }
        }
        prev = w.y;
        if (w.respawns !== d || w.y < top - 1.5) end = hit == null ? 'missed' : 'BAD';
        else if (w.grounded && n > 5) end = hit == null ? 'missed' : 'ok';
        if (hit == null && reached == null && last && w.y < top + HEAD + 0.25) { reached = w[ax]; sideways = w.x - from.x; at = e.side ? last[3] : last[0]; }
      }
      if (reached != null) { aside = sideways; if (hit == null) run = reached - from[ax]; }
      f.up(key); if (held) f.up('space');
      const past = last ? (hit - (e.side ? last[3] : last[2])) : 0;
      if (hit == null || Math.abs(past - off) > 0.2 && again < 3) { if (again === 3) { res.push(`${off} ${end}`); thin++; } continue; }
      if (end !== 'ok') allBad++;
      res.push(`${past.toFixed(2)}${end === 'ok' ? ' > ' : ' FALLS '}${(w[ax] - hit + past).toFixed(1)}`);
      break;
    }
    console.log(`${res.some(r => /FALLS/.test(r)) ? 'BAD' : 'ok '} ${e.level} ${ax} ${e.side ? e.q : e.z}${e.side ? '' : ' q ' + e.q}${held ? ' with Space' : ''}: ${res.join('  ')}`);
  }
  console.log(`${allBad ? allBad + ' BOUNCES INTO THE DEEP' : 'EVERY BOUNCE LANDS ON GROUND'}${thin ? ', ' + thin + ' spots never hit' : ''}`);
};
