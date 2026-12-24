export const name = 'Leaping the first side-view gap';
export default async m => {
  await m.play('Switchback isles', { checkpoint: 1 });
  await m.wait(0.8);
  m.down('x');
  await m.wait(0.42);
  await m.press('space', 0.3);
  await m.wait(0.1);
  m.up('x');
};
