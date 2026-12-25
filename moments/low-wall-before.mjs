export const name = 'Up against the low wall';
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1, x: 2.6, y: 4.6, z: 22.3, q: 0 });
  await m.wait(1);
  await m.press('w', 0.5);
  await m.wait(0.8);
};
