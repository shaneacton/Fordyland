export const name = 'A gem high over the tall wall';
export default async m => {
  await m.play('Ridge run', { x: 0, y: 4.4, z: 0, q: 73.5 }); // on top of the taller wall, the gem right above
  await m.wait(1);
  await m.pause();
};
