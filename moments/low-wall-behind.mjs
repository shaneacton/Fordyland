export const name = 'Just over the low wall';
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1 });
  await m.wait(1);
  await m.press('w', 0.8);
  m.down('w');
  await m.press('space', 0.35);
  await m.wait(0.15);
  m.up('w');
  await m.wait(0.3);
  await m.press('s', 0.5);
  await m.wait(0.6);
};
