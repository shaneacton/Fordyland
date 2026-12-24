export const name = 'The first gap on the right';
// Runs over the wall island to its far end, where the way goes on over a gap in the side view. By where the cube is
// (the link's "where"), so it jumps the wall and the waddler at the same spots every time.
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1 });
  await m.wait(1);
  const jumps = [22.4, 25.2];
  m.down('w');
  await m.until(async () => {
    const { z } = await m.ask('where');
    if (jumps.length && z >= jumps[0]) { jumps.shift(); m.press('space', 0.28); }
    return z > 27.7;
  });
  m.up('w');
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(0.5);
};
