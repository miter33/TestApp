import { fetchJson, fmtDate } from './api.js';
import { matchRow } from './ui.js';

export async function renderOverview(el) {
  const [fixtures, news] = await Promise.all([
    fetchJson('/api/fixtures/worldcup').catch(() => null),
    fetchJson('/api/news').catch(() => []),
  ]);

  const next = fixtures?.find(f => f.status === 'NS' && new Date(f.kickoffUtc) > Date.now());
  const today = (fixtures ?? []).filter(f =>
    new Date(f.kickoffUtc).toDateString() === new Date().toDateString());

  el.innerHTML = `
    ${next ? hero(next) : '<section class="hero"><h2>World Cup 2026</h2><p class="label">No upcoming fixture data</p></section>'}
    <div class="cols">
      <section><h3>Today's matches</h3>
        ${today.map(matchRow).join('') || '<p class="empty">No matches today.</p>'}</section>
      <section><h3>Top headlines</h3>
        ${news.slice(0, 5).map(n =>
          `<a class="news-row" href="${n.link}" target="_blank" rel="noopener">${n.title}<span class="src">${n.source}</span></a>`)
          .join('') || '<p class="empty">No news available.</p>'}</section>
    </div>`;

  if (next) startCountdown(el.querySelector('#countdown'), new Date(next.kickoffUtc));
}

function hero(f) {
  return `<section class="hero">
    <p class="label">Next match — ${f.round}</p>
    <div class="hero-teams">
      <span><img src="${f.home.flag}" alt="">${f.home.name}</span><b>vs</b>
      <span><img src="${f.away.flag}" alt="">${f.away.name}</span>
    </div>
    <p>${fmtDate(f.kickoffUtc)} · ${f.venue}</p>
    <div id="countdown"></div>
  </section>`;
}

function startCountdown(node, when) {
  const tick = () => {
    const s = Math.max(0, Math.floor((when - Date.now()) / 1000));
    node.textContent =
      `${Math.floor(s / 86400)}d ${Math.floor(s % 86400 / 3600)}h ${Math.floor(s % 3600 / 60)}m ${s % 60}s`;
  };
  tick();
  setInterval(tick, 1000);
}
