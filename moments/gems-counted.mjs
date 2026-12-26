export const name = 'The gems are counted at the balloon';
export default async m => {
  await m.play('Bounce meadow');
  await m.screen('Level complete');
};
