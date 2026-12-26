export const name = 'Between two walls of rock';
export default async m => {
  // the edge of the first gap in Bounce meadow's side view: drop in, push into the rock and kick from side to side
  await m.play('Bounce meadow', { x: 0, y: 5.2, z: 0, q: 6.5 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(0.5);
};
