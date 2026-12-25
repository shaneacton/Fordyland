export const name = 'Under the stars, near the top of the spire';
export default async m => {
  await m.play('The spire', { checkpoint: 5 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(1);
};
