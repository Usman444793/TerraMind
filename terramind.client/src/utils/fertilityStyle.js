export function getFertilityPillClass(fertilityClass = '') {
  const f = fertilityClass.toLowerCase();
  if (f.includes('optimal')) return 'pill pill-emerald';
  if (f.includes('moderate')) return 'pill pill-amber';
  return 'pill pill-crimson';
}
