export const name = 'Jumping a wall on the shuttle';
export default async m => {
  const until = (axis, past) => m.until(async () => past((await m.ask('where'))[axis]));
  await m.play('The shuttle');
  await m.wait(1);
  m.down('z'); await until('q', q => q < -1.5); m.press('space', 0.28);
  await until('q', q => q < -5.7); m.press('space', 0.28);
  await until('q', q => q < -9.2); m.up('z');
  await m.wait(0.3);
  m.down('w'); await until('z', z => z > 2.9); m.press('space', 0.28);
  await until('z', z => z > 6.6); m.up('w');
  await m.wait(0.5);
  m.down('x'); await until('q', q => q > -8); // the first wall of the ride stands at q -7.4
  await m.press('space', 0.22);
  await m.pause();
  m.up('x');
};
