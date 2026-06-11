import { fetchJson } from './api.js';
import { matchRow } from './ui.js';

export async function renderSchedule(el) {
  const [fixtures, teams] = await Promise.all([
    fetchJson('/api/fixtures/worldcup'),
    fetchJson('/api/teams').catch(() => []),
  ]);

  const groupOf = Object.fromEntries(teams.map(t => [t.id, t.group]));
  const groupStage = fixtures.filter(f => f.round.startsWith('Group'));
  const knockout = fixtures.filter(f => !f.round.startsWith('Group'));

  const byGroup = {};
  for (const f of groupStage) (byGroup[groupOf[f.home.id] ?? 'TBC'] ??= []).push(f);
  const rounds = [...new Set(knockout.map(f => f.round))];

  el.innerHTML = `
    <h2>Group stage</h2>
    <div class="group-grid">${Object.keys(byGroup).sort().map(g =>
      `<section class="group"><h3>${g}</h3>${byGroup[g].map(matchRow).join('')}</section>`).join('')
      || '<p class="empty">No group fixtures yet.</p>'}</div>
    <h2>Knockout</h2>
    <div class="bracket">${rounds.map(r =>
      `<div class="round"><h3>${r}</h3>${knockout.filter(f => f.round === r).map(matchRow).join('')}</div>`).join('')
      || '<p class="empty">Knockout bracket not drawn yet.</p>'}</div>`;
}
