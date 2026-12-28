// The one part of the Hermes card the plugin's own tests cannot reach: that a real database is read, while Hermes writes to
// it and after it has ended, and that nothing in its folder is changed by that.
//   node --test tools/sqlite.test.mjs      (Node 24 or later; elsewhere than on Windows with sqlite3 installed)
import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, rmSync, statSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { DatabaseSync } from 'node:sqlite'
import { after, test } from 'node:test'
import { fileURLToPath } from 'node:url'
import { COLUMNS, questionOf, uriOf } from '../hooks/others/question.ts'

const script = fileURLToPath(new URL('../hooks/others/sqlite.ps1', import.meta.url))
const base = mkdtempSync(join(tmpdir(), 'live-status-sqlite-'))
after(() => rmSync(base, { recursive: true, force: true }))

const ask = (path, hasLog, sql) => {
  const uri = uriOf(path.replaceAll('\\', '/'), hasLog)
  const run = process.platform === 'win32'
    ? spawnSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', script], { encoding: 'utf8', env: { ...process.env, LIVE_STATUS_DB: uri, LIVE_STATUS_SQL: sql } })
    : spawnSync('sqlite3', ['-batch', '-init', '/dev/null', '-readonly', '-separator', '\t', uri, sql], { encoding: 'utf8' })
  return { code: run.status, row: run.stdout.trimEnd(), error: run.stderr }
}
// The index is locked while Hermes runs: there its size and time have to do.
const stateOf = dir => readdirSync(dir).map(f => {
  const { size, mtimeMs } = statSync(join(dir, f))
  let sum = ''
  try {
    sum = createHash('md5').update(readFileSync(join(dir, f))).digest('hex')
  } catch {}
  return [f, size, mtimeMs, sum].join(' ')
})
const home = name => {
  const dir = join(base, name)
  mkdirSync(dir)
  const db = new DatabaseSync(join(dir, 'state.db'))
  db.exec('PRAGMA journal_mode=WAL')
  return { dir, path: join(dir, 'state.db'), db }
}
const NEW = `CREATE TABLE sessions (id TEXT PRIMARY KEY, model TEXT, title TEXT, started_at REAL NOT NULL, ended_at REAL, last_activity_at REAL, turn_started_at REAL, input_tokens INTEGER, output_tokens INTEGER, cache_read_tokens INTEGER);
CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, content TEXT, tool_calls TEXT, timestamp REAL)`

test('a database in use, and one closed, are read without a trace', () => {
  const { dir, path, db } = home('my hermes ä #1')
  db.exec(`${NEW};
    INSERT INTO sessions VALUES ('old', 'x', 'secret', 1, 2, 3, NULL, 1, 1, 1), ('new', 'nous/hermes-ü', 'secret', 100, NULL, 200.25, 150, 1200, 340, 5);
    INSERT INTO messages VALUES (1, 'new', 'user', 'secret', NULL, 199), (2, 'new', 'assistant', 'secret', '[{}]', 200)`)
  const seen = hasLog => {
    const before = stateOf(dir)
    const columns = ask(path, hasLog, COLUMNS)
    assert.equal(columns.code, 0, columns.error)
    const { row, error } = ask(path, hasLog, questionOf(columns.row.split(',')))
    assert.deepEqual(stateOf(dir), before)
    assert.equal(error, '')
    return row
  }
  assert.equal(seen(true), 'nous/hermes-ü\t200.25\t\t150.0\t1200\t340\t5\tassistant+')
  // What is not finished yet is not seen, and holds nothing up.
  db.exec("BEGIN IMMEDIATE; UPDATE sessions SET last_activity_at = 300 WHERE id = 'new'")
  assert.match(seen(true), /\t200\.25\t/)
  db.exec('COMMIT')
  assert.match(seen(true), /\t300\.0\t/)
  // Ended without a goodbye, the log and its index stay behind.
  const left = join(base, 'left')
  mkdirSync(left)
  for (const f of ['state.db', 'state.db-wal']) copyFileSync(join(dir, f), join(left, f))
  db.close()
  assert.match(seen(false), /\t300\.0\t/)
  const before = stateOf(left)
  ask(join(left, 'state.db'), false, COLUMNS)
  assert.deepEqual(stateOf(left), before)
})

test('an older database is read with the columns it has', () => {
  const { path, db } = home('old')
  db.exec(`CREATE TABLE sessions (id TEXT PRIMARY KEY, model TEXT, started_at REAL NOT NULL);
    CREATE TABLE messages (id INTEGER PRIMARY KEY, session_id TEXT, role TEXT, tool_calls TEXT, timestamp REAL);
    INSERT INTO sessions VALUES ('a', 'm1', 100), ('b', 'm2', 50); INSERT INTO messages VALUES (1, 'b', 'user', NULL, 400)`)
  db.close()
  assert.equal(ask(path, false, questionOf(ask(path, false, COLUMNS).row.split(','))).row, 'm2\t400.0\t\t\t\t\t\tuser')
})

test('nothing can be written, and nothing is made where there is no database', () => {
  const { path, db } = home('locked')
  db.exec(NEW)
  for (const sql of ["INSERT INTO sessions (id, started_at) VALUES ('x', 1)", 'DROP TABLE messages']) {
    const { code, error } = ask(path, true, sql)
    assert.notEqual(code, 0)
    assert.match(error, /readonly/)
  }
  db.close()
  assert.notEqual(ask(join(base, 'none.db'), false, 'SELECT 1').code, 0)
  assert.ok(!readdirSync(base).includes('none.db'))
})
