import { fmtDate } from './api.js';

export function matchRow(f) {
  const played = f.home.goals != null;
  return `<div class="match">
    <span class="side home"><span>${f.home.name}</span><img src="${f.home.flag}" alt=""></span>
    <span class="score ${played ? 'played' : ''}">${played ? `${f.home.goals} – ${f.away.goals}` : 'vs'}</span>
    <span class="side away"><img src="${f.away.flag}" alt=""><span>${f.away.name}</span></span>
    <span class="meta">${f.status === 'NS' ? fmtDate(f.kickoffUtc) : f.status}</span>
  </div>`;
}
