export const name = 'Bounce caps on the spire';
export default async m => {
  await m.play('The spire', { checkpoint: 4 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(1);
};
