export const name = 'A waddler with a gem on its head';
export default async m => {
  await m.play('Bounce meadow', { x: 0, y: 4.4, z: 9.6, q: 0 });
  await m.wait(1.2);
  await m.pause();
};
