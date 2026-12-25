export const name = 'Wall kicks on the spire';
export default async m => {
  // the floor of the shaft: angle 238, 6.2 from the middle
  await m.play('The spire', { x: -5.26, y: 17.2, z: 3.29, q: 5.6 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(1);
};
