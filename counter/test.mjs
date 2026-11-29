// Runs the worker against an in-memory SQLite database that behaves like D1. No downloads needed (Node 22+).
import { DatabaseSync } from 'node:sqlite';
import { readFileSync } from 'node:fs';
import assert from 'node:assert/strict';
import worker from './src/worker.js';

const sqlite = new DatabaseSync(':memory:');
sqlite.exec(readFileSync(new URL('./schema.sql', import.meta.url), 'utf8'));
const DB = {
  prepare(sql) {
    let args = [];
    const q = {
      bind(...a) { args = a; return q; },
      async first() { return sqlite.prepare(sql).get(...args) ?? null; },
      async all() { return { results: sqlite.prepare(sql).all(...args) }; },
      async run() { sqlite.prepare(sql).run(...args); return {}; },
    };
    return q;
  },
};

const call = (path, body, method = body === undefined ? 'GET' : 'POST') =>
  worker.fetch(new Request('https://counter.test' + path, { method, body: typeof body === 'string' ? body : body && JSON.stringify(body) }), { DB });
const device = c => c.repeat(64);
const good = { device: device('a'), platform: 'windows', version: '2.0.0' };

assert.equal((await call('/v1/install', good)).status, 204);
assert.equal((await call('/v1/install', good)).status, 204, 'same device again is accepted');
assert.equal((await call('/v1/install', { ...good, device: device('b'), platform: 'android' })).status, 204);
for (const bad of [{ ...good, device: 'short' }, { ...good, platform: 'ios' }, { ...good, version: 'x' }, {}, 'not json'])
  assert.equal((await call('/v1/install', bad)).status, 400, JSON.stringify(bad));
assert.equal((await call('/v1/install', 'x'.repeat(600))).status, 413);

assert.deepEqual(await (await call('/v1/stats')).json(), { total: 2, windows: 1, android: 1 });
assert.equal((await (await call('/v1/badge')).json()).message, '2');
assert.equal((await call('/v1/other')).status, 404);
assert.equal((await call('/v1/install')).status, 404, 'GET does not add');
assert.deepEqual(sqlite.prepare('PRAGMA table_info(installs)').all().map(c => c.name), ['device', 'platform', 'version', 'first_day']);
console.log('counter: all tests passed');
