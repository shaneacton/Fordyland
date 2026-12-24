export const name = 'The first gap on the right';
// The far end of the wall island, past its waddler (z 26.6), where the way goes on over a gap in the side view.
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1, x: 0, y: 4.6, z: 27.9, q: 0 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(0.5);
};
