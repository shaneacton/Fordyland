export const name = 'At the goal';
export default async m => {
  await m.play('Bounce meadow', { checkpoint: 3 });
  await m.wait(4.6); // the message is gone, and the waddler is off to the side
};
