export const name = 'The first arrow on the ridge';
export default async m => {
  await m.play('Ridge run');
  await m.wait(1.2);
};
