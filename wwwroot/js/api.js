export async function fetchJson(path) {
  const res = await fetch(path);
  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    showBanner(body.reason ?? 'Live data unavailable');
    throw new Error('unavailable');
  }
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json();
}

export function showBanner(msg) {
  const b = document.getElementById('banner');
  b.textContent = `⚠ ${msg}`;
  b.hidden = false;
}

export function hideBanner() {
  document.getElementById('banner').hidden = true;
}

export const fmtDate = iso =>
  new Date(iso).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
