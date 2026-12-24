export const name = 'Through the first ghost door';
export default async m => {
  await m.play('Ghost doors');
  await m.wait(1);
  await m.press('x', 0.55);
  await m.wait(0.3);
  await m.press('w', 1.55);
  await m.wait(1.2);
};
