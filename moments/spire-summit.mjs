export const name = 'The summit of the spire';
export default async m => {
  await m.play('The spire', { goal: 5 });
  await m.until(async () => (await m.ask('where')).grounded);
  await m.wait(1);
};
