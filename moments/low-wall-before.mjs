export const name = 'Up against the low wall';
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 1 });
  await m.wait(1);
  await m.press('w', 1.2);
  await m.wait(0.8);
};
