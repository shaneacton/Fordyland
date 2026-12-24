export const name = 'A ghost door shut behind you';
export default async m => {
  await m.play('Ghost doors');
  await m.wait(1);
  await m.press('x', 0.55);
  await m.wait(0.3);
  await m.press('w', 1.55);
  await m.press('z', 0.55);
  await m.wait(1.2);
};
