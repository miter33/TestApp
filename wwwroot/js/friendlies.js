import { fetchJson } from './api.js';
import { matchRow } from './ui.js';

export async function renderFriendlies(el) {
  const [fixtures, teams] = await Promise.all([
    fetchJson('/api/fixtures/friendlies'),
    fetchJson('/api/teams').catch(() => []),
  ]);

  el.innerHTML = `
    <h2>Friendlies</h2>
    <select id="team-filter">
      <option value="">All teams</option>
      ${teams.map(t => `<option value="${t.id}">${t.name}</option>`).join('')}
    </select>
    <div id="friendly-list"></div>`;

  const list = el.querySelector('#friendly-list');
  const draw = id => {
    const fs = id ? fixtures.filter(f => f.home.id == id || f.away.id == id) : fixtures;
    list.innerHTML = fs.map(matchRow).join('') || '<p class="empty">No friendlies found.</p>';
  };
  el.querySelector('#team-filter').addEventListener('change', e => draw(e.target.value));
  draw('');
}
