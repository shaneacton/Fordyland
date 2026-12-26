export const name = 'A gem touched only in the side view';
export default async m => {
  await m.play('Bounce meadow', { x: 0, y: 4.2, z: 1.15, q: 0 }); // on the left it is still a step ahead of him
  await m.wait(0.45);
  await m.pause();
};
