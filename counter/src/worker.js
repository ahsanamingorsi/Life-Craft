// Life Craft install counter (Cloudflare Worker + D1).
// Stores one row per device: a hashed device code, the platform, the app version and the date.
// It never reads or stores names, content or IP addresses.

const PLATFORMS = ['windows', 'android'];
const MAX_BODY = 512;
// A safety net against someone sending made-up devices in bulk.
const MAX_NEW_PER_DAY = 2000;

const json = (data, status = 200, extra = {}) =>
  new Response(JSON.stringify(data), { status, headers: { 'content-type': 'application/json; charset=utf-8', ...extra } });

const publicHeaders = { 'access-control-allow-origin': '*', 'cache-control': 'public, max-age=300' };

async function totals(db) {
  const { results } = await db.prepare('SELECT platform, COUNT(*) AS n FROM installs GROUP BY platform').all();
  const out = { total: 0, windows: 0, android: 0 };
  for (const row of results) {
    if (!PLATFORMS.includes(row.platform)) continue;
    out[row.platform] = row.n;
    out.total += row.n;
  }
  return out;
}

async function addInstall(request, db) {
  const text = await request.text();
  if (text.length > MAX_BODY) return json({ error: 'too large' }, 413);
  let body;
  try { body = JSON.parse(text); } catch { return json({ error: 'bad json' }, 400); }

  const { device, platform, version } = body ?? {};
  if (typeof device !== 'string' || !/^[0-9a-f]{64}$/.test(device)) return json({ error: 'bad device' }, 400);
  if (!PLATFORMS.includes(platform)) return json({ error: 'bad platform' }, 400);
  if (typeof version !== 'string' || !/^\d{1,3}\.\d{1,3}\.\d{1,3}$/.test(version)) return json({ error: 'bad version' }, 400);

  const day = new Date().toISOString().slice(0, 10);
  const known = await db.prepare('SELECT 1 AS x FROM installs WHERE device = ?').bind(device).first();
  if (known) return new Response(null, { status: 204 });

  const today = await db.prepare('SELECT COUNT(*) AS n FROM installs WHERE first_day = ?').bind(day).first();
  if (today.n >= MAX_NEW_PER_DAY) return json({ error: 'try later' }, 429);

  await db.prepare('INSERT OR IGNORE INTO installs (device, platform, version, first_day) VALUES (?, ?, ?, ?)')
    .bind(device, platform, version, day).run();
  return new Response(null, { status: 204 });
}

export default {
  async fetch(request, env) {
    const { pathname } = new URL(request.url);
    try {
      if (pathname === '/v1/install' && request.method === 'POST') return await addInstall(request, env.DB);
      if (pathname === '/v1/stats' && request.method === 'GET') return json(await totals(env.DB), 200, publicHeaders);
      // For a README badge through https://img.shields.io/endpoint
      if (pathname === '/v1/badge' && request.method === 'GET') {
        const t = await totals(env.DB);
        return json({ schemaVersion: 1, label: 'installs', message: String(t.total), color: 'blue' }, 200, publicHeaders);
      }
      return json({ error: 'not found' }, 404);
    } catch {
      return json({ error: 'server error' }, 500);
    }
  },
};
