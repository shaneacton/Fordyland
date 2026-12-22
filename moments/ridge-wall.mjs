export const name = 'The tall wall on the ridge';
export default async m => {
  await m.play('Ridge run', { checkpoint: 1 });
  await m.wait(1.2);
  m.down('x');
  await m.wait(0.25);
  m.up('x');
  await m.wait(0.6);
};
