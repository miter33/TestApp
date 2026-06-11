import { fetchJson } from './api.js';

export async function renderTeams(el) {
  const teams = await fetchJson('/api/teams');

  el.innerHTML = `
    <h2>Teams</h2>
    <div class="team-grid">${teams.map(t =>
      `<button class="team-card" data-id="${t.id}">
        <img src="${t.flag}" alt=""><span>${t.name}</span><small>${t.group}</small>
      </button>`).join('')}</div>
    <div id="squad"></div>`;

  el.querySelectorAll('.team-card').forEach(b =>
    b.addEventListener('click', () => showSquad(b.dataset.id, teams)));
}

async function showSquad(id, teams) {
  const box = document.getElementById('squad');
  box.innerHTML = '<p class="loading">Loading squad…</p>';
  try {
    const { players, metrics } = await fetchJson(`/api/teams/${id}/squad`);
    const team = teams.find(t => t.id == id);
    box.innerHTML = `
      <h3><img src="${team.flag}" alt="" style="height:24px;vertical-align:-4px"> ${team.name} · ${team.group}</h3>
      <div class="metrics">
        ${card('Squad size', metrics.squadSize)}
        ${card('Avg age', metrics.averageAge ?? '—')}
        ${card('Youngest', metrics.youngestAge ?? '—')}
        ${card('Oldest', metrics.oldestAge ?? '—')}
        ${Object.entries(metrics.positionCounts).map(([p, n]) => card(p, n)).join('')}
      </div>
      <table>
        <thead><tr><th>#</th><th>Player</th><th>Position</th><th>Age</th></tr></thead>
        <tbody>${players.map(p =>
          `<tr><td>${p.number ?? ''}</td><td>${p.name}</td><td>${p.position}</td><td>${p.age ?? ''}</td></tr>`).join('')}
        </tbody>
      </table>`;
    box.scrollIntoView({ behavior: 'smooth' });
  } catch {
    box.innerHTML = '<p class="empty">Squad unavailable.</p>';
  }
}

const card = (label, value) =>
  `<div class="metric"><b>${value}</b><span>${label}</span></div>`;
