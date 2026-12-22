export const name = 'The first waddler, up close';
export default async m => {
  await m.play('Bounce meadow');
  await m.wait(1);
  m.down('w');
  await m.wait(0.75);
  await m.press('space', 0.25);
  await m.wait(0.45);
  m.up('w');
  await m.wait(0.9);
};
