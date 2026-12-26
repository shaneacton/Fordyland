export const name = 'The gem past the low wall on the ridge';
export default async m => {
  await m.play('Ridge run', { x: 0, y: 1.3, z: 0, q: 50.2 }); // on top of the wall, where the owner stood and could not reach it
  await m.wait(1);
  await m.pause();
};
