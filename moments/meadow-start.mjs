export const name = 'The start of Bounce meadow';
export default async m => {
  await m.play('Bounce meadow');
  await m.wait(7.5);              // until the level's name is gone
};
