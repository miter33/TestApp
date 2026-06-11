import { renderOverview } from './overview.js';
import { renderSchedule } from './schedule.js';
import { renderFriendlies } from './friendlies.js';
import { renderTeams } from './teams.js';
import { renderNews } from './news.js';
import { hideBanner } from './api.js';

const routes = {
  overview: renderOverview,
  schedule: renderSchedule,
  friendlies: renderFriendlies,
  teams: renderTeams,
  news: renderNews,
};

async function navigate() {
  const tab = location.hash.replace('#', '') || 'overview';
  document.querySelectorAll('#tabs a')
    .forEach(a => a.classList.toggle('active', a.hash === `#${tab}`));
  hideBanner();
  const view = document.getElementById('view');
  view.innerHTML = '<p class="loading">Loading…</p>';
  try { await (routes[tab] ?? routes.overview)(view); }
  catch { view.innerHTML = '<p class="empty">No data to show right now.</p>'; }
}

window.addEventListener('hashchange', navigate);
navigate();
