export const name = 'Just over the low wall';
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1, x: 2.6, y: 4.6, z: 22.2, q: 0 });
  await m.wait(1);
  m.down('w');
  await m.press('space', 0.35);
  await m.wait(0.15);
  m.up('w');
  await m.wait(0.3);
  await m.press('s', 0.5);
  await m.wait(0.6);
};
