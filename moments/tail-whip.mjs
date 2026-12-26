export const name = 'A tail whip at the first waddler';
export default async m => {
  await m.play('Bounce meadow', { x: 0, y: 4.4, z: 11.3, q: 0 });
  await m.wait(0.7);
  await m.press('e', 0.05);      // it flies off, he is spinning
  await m.wait(0.08);
  await m.pause();
};
