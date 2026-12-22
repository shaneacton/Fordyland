export const name = 'Standing in the first gold ring';
export default async m => {
  await m.play('Switchback isles', { checkpoint: 1 });
  await m.wait(1.2);
};
