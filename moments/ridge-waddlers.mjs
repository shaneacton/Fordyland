export const name = 'Waddlers on the ridge';
export default async m => {
  await m.play('Ridge run', { checkpoint: 2 });
  await m.wait(3.5);
};
