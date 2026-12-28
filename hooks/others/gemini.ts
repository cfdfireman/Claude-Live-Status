// Google's Gemini on this computer: what Gemini CLI and Antigravity write down of their own sessions.
//   Gemini CLI       ~/.gemini/tmp/<project>/chats/session-*.jsonl (.json up to 2025)
//   Antigravity      ~/.gemini/antigravity/brain/<id>/.system_generated/logs/transcript.jsonl
//   Antigravity CLI  ~/.gemini/antigravity-cli/brain/..., which Android Studio's agent uses too
// Only read, and only these files: never the settings or the sign-in beside them. Of a line nothing is kept but the model,
// the time, the counts and whether the turn is over; what was said in it is not. The Gemini desktop app writes down
// nothing of the kind.
import type { EngineInterface, FsEntry } from 'claude-code'

import type { Found, Told, Tokens } from '../../types'
import { osName } from '../system'
import { LONGEST, START, readOn } from './lines'
import type { Place } from './lines'

type Reader = { add: (line: any) => void; told: () => Omit<Told, 'source'> & { isMain: boolean } }

const count = (x: unknown): number => (typeof x === 'number' && Number.isFinite(x) && x > 0 ? x : 0)
const latest = (before: number | undefined, x: unknown): number | undefined => {
  const at = typeof x === 'string' ? Date.parse(x) : NaN
  return Number.isFinite(at) ? Math.max(before ?? 0, at) : before
}
const parsed = (text: string): any => {
  try {
    return JSON.parse(text)
  } catch {
    return undefined
  }
}

/** A transcript of Antigravity: one line for each step, the model's own with what it used. */
export const antigravity = (): Reader => {
  let model = ''
  let lastAt: number | undefined
  let turn: Told['turn'] = 'fertig'
  let isMain = false
  let tokens: Tokens | undefined
  return {
    add: line => {
      lastAt = latest(lastAt, line?.created_at)
      if (typeof line?.model === 'string' && line.model) model = line.model
      if (typeof line?.input_tokens === 'number' || typeof line?.output_tokens === 'number')
        // What came from the cache is not in `input_tokens` here.
        tokens = {
          in: (tokens?.in ?? 0) + count(line.input_tokens),
          out: (tokens?.out ?? 0) + count(line.output_tokens),
          cached: (tokens?.cached ?? 0) + count(line.cache_read_tokens),
        }
      if (line?.type === 'USER_INPUT') {
        isMain = true
        turn = 'läuft'
      } else if (line?.type === 'PLANNER_RESPONSE') {
        // The model's word without a call is the end of a turn.
        const hasCalls = Array.isArray(line.tool_calls) && line.tool_calls.length > 0
        turn = line.status === 'ERROR' || line.status === 'INVALID' ? 'fehler' : hasCalls && line.status !== 'CANCELED' ? 'läuft' : 'fertig'
      } else if (line?.type === 'GENERIC') turn = line.status === 'CANCELED' ? 'fertig' : 'läuft'
    },
    told: () => ({ model, turn, isMain, ...(lastAt !== undefined && { lastAt }), ...(tokens && { tokens }) }),
  }
}

/** A session of Gemini CLI: its messages, one of them written anew each time it changes. */
export const geminiCli = (): Reader => {
  let model = ''
  let lastAt: number | undefined
  let turn: Told['turn'] = 'fertig'
  let isMain = true
  // By message, so that one written twice counts once.
  const used = new Map<string, Tokens>()
  const message = (m: any): void => {
    lastAt = latest(lastAt, m?.timestamp)
    if (m?.type === 'user') turn = 'läuft'
    else if (m?.type === 'error') turn = 'fehler'
    else if (m?.type === 'gemini') {
      if (typeof m.model === 'string' && m.model) model = m.model
      const calls: any[] = Array.isArray(m.toolCalls) ? m.toolCalls : []
      turn = calls.length > 0 && !calls.every(c => c?.status === 'cancelled') ? 'läuft' : 'fertig'
      const t = m.tokens
      if (t && typeof t === 'object') {
        // Here the input holds what came from the cache, and what was thought is not in the output.
        const cached = count(t.cached)
        used.set(String(m.id ?? used.size), { in: Math.max(0, count(t.input) - cached) + count(t.tool), out: count(t.output) + count(t.thoughts), cached })
      }
    }
  }
  const add = (line: any): void => {
    const about = line?.$set ?? line
    if (about?.kind) isMain = about.kind !== 'subagent'
    if (Array.isArray(about?.messages)) about.messages.forEach(message)
    else if (line?.type) message(line)
    lastAt = latest(lastAt, about?.lastUpdated)
  }
  return {
    add,
    told: () => {
      const sum = (key: keyof Tokens): number => [...used.values()].reduce((n, t) => n + t[key], 0)
      return { model, turn, isMain, ...(lastAt !== undefined && { lastAt }), ...(used.size > 0 && { tokens: { in: sum('in'), out: sum('out'), cached: sum('cached') } }) }
    },
  }
}

type Log = { path: string; source: string; changedAt: number; size?: number; make: () => Reader }
type Known = { place: Place; size: number; changedAt: number; reader: Reader }
// What was read of each log so far.
const known = new Map<string, Known>()

// So many of the newest logs are looked into for the last one a person talks in: an agent's own come between.
const MOST = 8

async function look($: EngineInterface, log: Log): Promise<ReturnType<Reader['told']> | undefined> {
  try {
    const { size, mtimeMs } = log.size === undefined ? await $.fs.stat(log.path) : { size: log.size, mtimeMs: log.changedAt }
    let own = known.get(log.path)
    if (!own || size < own.place.at) {
      own = { place: START, size: -1, changedAt: -1, reader: log.make() }
      known.set(log.path, own)
    }
    if (size !== own.size || mtimeMs !== own.changedAt) {
      const { reader } = own
      if (log.path.endsWith('.json')) {
        // One whole document, written anew each time.
        if (size <= LONGEST) reader.add(parsed(await $.fs.read(log.path)))
      } else own.place = await readOn($, log.path, size, own.place, line => reader.add(parsed(line)))
      own.size = size
      own.changedAt = mtimeMs
    }
    const { tokens, ...told } = own.reader.told()
    // With the beginning left out the sum would be wrong: better none.
    return own.place.isCut || !tokens ? told : { ...told, tokens }
  } catch {
    // Gone, or not to be read just now.
    return undefined
  }
}

async function list($: EngineInterface, path: string): Promise<FsEntry[]> {
  return $.fs.list(path).catch(() => [])
}

const ANTIGRAVITY = [['antigravity-cli', 'Antigravity CLI'], ['antigravity', 'Antigravity']] as const

/** The folder all of them write to, or nothing where the home folder is not known. */
async function folderOf($: EngineInterface): Promise<string | undefined> {
  const own = await $.env.get('GEMINI_CLI_HOME')
  const home = own || ((await osName($)) === 'win32' ? await $.env.get('USERPROFILE') : await $.env.get('HOME'))
  return home ? `${home.replace(/\\/g, '/').replace(/\/+$/, '')}/.gemini` : undefined
}

/** Whether one of them is set up here, and what the newest session says of itself. */
export async function lookForGemini($: EngineInterface): Promise<Found> {
  const folder = await folderOf($)
  if (!folder) return { isThere: false }
  const names = new Set((await list($, folder)).map(x => x.name))
  const logs: Log[] = []
  for (const [dir, source] of ANTIGRAVITY) {
    if (!names.has(dir)) continue
    // A session's database changes with each step, and one listing tells the times of them all.
    const changed = new Map<string, number>()
    for (const { name, mtimeMs } of await list($, `${folder}/${dir}/conversations`)) {
      const id = /^([\w-]+)\.(?:db|db-wal|pb)$/.exec(name)?.[1]
      if (id) changed.set(id, Math.max(changed.get(id) ?? 0, mtimeMs))
    }
    for (const [id, changedAt] of changed) logs.push({ path: `${folder}/${dir}/brain/${id}/.system_generated/logs/transcript.jsonl`, source, changedAt, make: antigravity })
  }
  if (names.has('tmp'))
    for (const project of await list($, `${folder}/tmp`)) {
      if (project.kind !== 'dir') continue
      const chats = `${folder}/tmp/${project.name}/chats`
      for (const { name, size, mtimeMs } of await list($, chats))
        if (/^session-.*\.jsonl?$/.test(name)) logs.push({ path: `${chats}/${name}`, source: 'Gemini CLI', changedAt: mtimeMs, size, make: geminiCli })
    }
  const isThere = names.has('settings.json') || names.has('tmp') || ANTIGRAVITY.some(([dir]) => names.has(dir))
  const newest = logs.sort((a, b) => b.changedAt - a.changedAt).slice(0, MOST)
  for (const path of known.keys()) if (!newest.some(x => x.path === path)) known.delete(path)

  let agents: Told | undefined
  for (const log of newest) {
    const own = await look($, log)
    if (!own) continue
    const { isMain, ...told } = own
    if (isMain) return { isThere, told: { ...told, source: log.source } }
    agents ??= { ...told, source: log.source }
  }
  return { isThere, ...(agents && { told: agents }) }
}
