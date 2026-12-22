export const name = 'Mid-jump on the shuttle';
export default async m => {
  await m.play('The shuttle');
  await m.wait(2.5);              // land at the start, so the jump goes off the ground
  await m.down('space');
  await m.wait(0.12);             // just off the ground: stretched, with dust behind it
  await m.pause();
};
