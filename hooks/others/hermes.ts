// Hermes Agent by Nous Research: the newest session in its own database, state.db in its home folder.
// Opened read-only, and in such a way that not even the files beside it are written. Asked for are the model, the times, the
// counts and who spoke last; never what was said, and never .env, auth.json or what config.yaml holds.
import type { EngineInterface, FsEntry } from 'claude-code'

import type { Found, Told } from '../../types'
import { osName } from '../system'
import { COLUMNS, questionOf, uriOf } from './question'

type Stamp = { path: string; changedAt: number; mark: string; hasLog: boolean }

const slashed = (path: string): string => path.replace(/\\/g, '/').replace(/(?<=[^/:])\/+$/, '')

/** The folders Hermes may live in, the likeliest first. One the person named, or HERMES_HOME, is the only one. */
export const homesOf = (named: string, env: { hermes?: string; local?: string; home?: string }, isWindows: boolean): string[] => {
  const own = named || env.hermes?.trim()
  if (own) return [slashed(env.home ? own.replace(/^~(?=$|[\\/])/, () => env.home!) : own)]
  return [isWindows && env.local && `${env.local}/hermes`, env.home && `${env.home}/.hermes`].filter((x): x is string => !!x).map(slashed)
}

/** The one row, its values set apart by tabs. */
export const toldIn = (row: string, hasTurns: boolean): Told | undefined => {
  const [model = '', at = '', ended = '', turn = '', input = '', output = '', cached = '', last = ''] = row.replace(/[\r\n]+$/, '').split('\t')
  if (!(Number(at) > 0)) return undefined
  // Older versions do not say when a turn began: there the one who spoke last tells whether an answer is still to come.
  const isAtWork = !ended && (hasTurns ? turn !== '' : last !== '' && last !== 'assistant' && last !== 'system')
  return {
    source: '',
    model,
    lastAt: Math.round(Number(at) * 1000),
    turn: isAtWork ? 'läuft' : 'fertig',
    ...((input !== '' || output !== '') && { tokens: { in: Number(input), out: Number(output), cached: Number(cached) } }),
  }
}

async function ask($: EngineInterface, db: Stamp, question: string): Promise<string> {
  const uri = uriOf(db.path, db.hasLog)
  const isWindows = (await osName($)) === 'win32'
  const { CLAUDE_PLUGIN_ROOT: root } = isWindows ? await $.process.hookEnv() : {}
  // Windows brings SQLite along as a library only.
  const run = isWindows
    ? await $.process.run(['powershell.exe', '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', `${root}/hooks/others/sqlite.ps1`], { timeoutMs: 20_000, env: { LIVE_STATUS_DB: uri, LIVE_STATUS_SQL: question } })
    : await $.process.run(['sqlite3', '-batch', '-init', '/dev/null', '-readonly', '-separator', '\t', uri, question], { timeoutMs: 20_000 })
  if (run.exitCode !== 0) throw new Error(`sqlite: ${run.stderr.trim().slice(0, 200)}`)
  return run.stdout
}

/** The database in a folder, by the listing of that folder: which state it is in, and whether its log is in use. */
export const stampIn = (home: string, entries: readonly Pick<FsEntry, 'name' | 'size' | 'mtimeMs'>[]): Stamp | undefined => {
  const of = (name: string) => entries.find(x => x.name === name)
  const file = of('state.db')
  if (!file) return undefined
  const log = of('state.db-wal')
  // Without the index that belongs to the log SQLite would make one: then the file alone has to do.
  const hasLog = log !== undefined && log.size > 0 && of('state.db-shm') !== undefined
  return { path: `${home}/state.db`, hasLog, changedAt: Math.max(file.mtimeMs, log?.mtimeMs ?? 0), mark: [file.size, file.mtimeMs, log?.size, log?.mtimeMs].join(' ') }
}

async function list($: EngineInterface, path: string): Promise<FsEntry[]> {
  return $.fs.list(path).catch(() => [])
}

// Each question starts a program: not more often than this, and only once something has changed.
const PAUSE = 20_000
let last: { path: string; mark: string; at: number; columns: string[]; found: Found } | undefined

/** Whether Hermes is set up here, and what its newest session says of itself. */
export async function lookForHermes($: EngineInterface, named: string): Promise<Found> {
  const isWindows = (await osName($)) === 'win32'
  const env = {
    hermes: await $.env.get('HERMES_HOME'),
    local: isWindows ? await $.env.get('LOCALAPPDATA') : undefined,
    home: isWindows ? await $.env.get('USERPROFILE') : await $.env.get('HOME'),
  }
  for (const home of homesOf(named, env, isWindows)) {
    const entries = await list($, home)
    const dbs = [{ profile: '', stamp: stampIn(home, entries) }]
    if (entries.some(x => x.name === 'profiles'))
      for (const { name, kind } of (await list($, `${home}/profiles`)).slice(0, 40))
        if (kind === 'dir') dbs.push({ profile: name, stamp: stampIn(`${home}/profiles/${name}`, await list($, `${home}/profiles/${name}`)) })
    const newest = dbs.flatMap(({ profile, stamp }) => (stamp ? [{ profile, stamp }] : [])).sort((a, b) => b.stamp.changedAt - a.stamp.changedAt)[0]
    if (!newest) {
      // Set up, but without a session so far.
      if (entries.some(x => x.name === 'config.yaml')) return { isThere: true }
      continue
    }
    const { profile, stamp } = newest
    const at = await $.clock.now()
    const own = last?.path === stamp.path ? last : undefined
    if (own && (own.mark === stamp.mark || at - own.at < PAUSE)) return own.found
    let columns = own?.columns ?? []
    try {
      if (!columns.length) columns = (await ask($, stamp, COLUMNS)).trim().split(',').filter(Boolean)
      const told = columns.length ? toldIn(await ask($, stamp, questionOf(columns)), columns.includes('turn_started_at')) : undefined
      last = { path: stamp.path, mark: stamp.mark, at, columns, found: { isThere: true, ...(told && { told: { ...told, source: profile } }) } }
    } catch (error) {
      $.ui.log(`Hermes: ${String(error)}`, { to: 'debug' })
      // The columns are asked for anew: an update may have changed them. What was read before stays.
      last = { path: stamp.path, mark: '', at, columns: [], found: own?.found.told ? own.found : { isThere: true, isUnreadable: true } }
    }
    return last.found
  }
  return { isThere: false }
}
