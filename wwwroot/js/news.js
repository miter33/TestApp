import { fetchJson, fmtDate } from './api.js';

export async function renderNews(el) {
  const news = await fetchJson('/api/news');
  el.innerHTML = `
    <h2>News</h2>
    ${news.map(n =>
      `<a class="news-row" href="${n.link}" target="_blank" rel="noopener">
        <span>${n.title}</span><span class="src">${n.source} · ${fmtDate(n.published)}</span>
      </a>`).join('') || '<p class="empty">No news available.</p>'}`;
}
