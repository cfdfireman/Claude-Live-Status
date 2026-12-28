import { expect, mock, test } from 'claude-code/testing'
import { limitsSvg } from '../draw'
import { setLanguage } from '../lang'
import { antigravity, geminiCli } from './gemini'
import { homesOf, stampIn, toldIn } from './hermes'
import { EVERY, QUIET, agoText, cardOf, modelText, otherAlt, otherHeight, otherSvg, roughly, setupIn, tokensText } from './index'
import { LONGEST, START, WHOLE, readOn } from './lines'
import { COLUMNS, questionOf, uriOf } from './question'

const SURFACES = ['terminal', 'desktop', 'vscode', 'mobile'] as const
const MIN = 60_000
const NOW = Date.parse('2026-12-28T12:00:00Z')
const ago = (ms: number): string => new Date(NOW - ms).toISOString()

// --- what the logs say ------------------------------------------------------

const read = (reader: { add: (x: any) => void; told: () => any }, lines: any[]) => {
  lines.forEach(reader.add)
  return reader.told()
}

test('an Antigravity transcript tells the model, the tokens, the time and whether the turn is over', () => {
  const asked = { type: 'USER_INPUT', status: 'DONE', created_at: ago(9 * MIN) }
  const calls = { type: 'PLANNER_RESPONSE', status: 'DONE', created_at: ago(8 * MIN), model: 'gemini-4-neon-high', input_tokens: 100, cache_read_tokens: 1000, output_tokens: 10, tool_calls: [{ name: 'x' }] }
  const ran = { type: 'GENERIC', status: 'DONE', created_at: ago(7 * MIN) }
  const says = { type: 'PLANNER_RESPONSE', status: 'DONE', created_at: ago(6 * MIN), model: 'gemini-4-neon-low', input_tokens: 5, output_tokens: 2 }
  expect(read(antigravity(), [])).toEqual({ model: '', turn: 'fertig', isMain: false })
  expect(read(antigravity(), [asked])).toEqual({ model: '', turn: 'läuft', isMain: true, lastAt: NOW - 9 * MIN })
  expect(read(antigravity(), [asked, calls]).turn).toBe('läuft')
  expect(read(antigravity(), [asked, calls, ran]).turn).toBe('läuft')
  expect(read(antigravity(), [asked, calls, ran, says, { type: 'SYSTEM_MESSAGE' }])).toEqual({
    model: 'gemini-4-neon-low', turn: 'fertig', isMain: true, lastAt: NOW - 6 * MIN, tokens: { in: 105, out: 12, cached: 1000 },
  })
  expect(read(antigravity(), [asked, { ...calls, status: 'CANCELED' }]).turn).toBe('fertig')
  expect(read(antigravity(), [asked, { ...calls, status: 'ERROR' }]).turn).toBe('fehler')
  expect(read(antigravity(), [asked, calls, { ...ran, status: 'CANCELED' }]).turn).toBe('fertig')
  // Nonsense changes nothing, and makes no number.
  expect(read(antigravity(), [undefined, 7, { created_at: 'soon', model: 3, input_tokens: -4, output_tokens: 1 }])).toEqual({ model: '', turn: 'fertig', isMain: false, tokens: { in: 0, out: 1, cached: 0 } })
})

test('a Gemini CLI session counts each message once, and what came from the cache apart', () => {
  const user = { id: 'u', type: 'user', timestamp: ago(5 * MIN) }
  const first = { id: 'a', type: 'gemini', timestamp: ago(4 * MIN), model: 'gemini-3-pro', toolCalls: [{ status: 'success' }], tokens: { input: 1000, cached: 600, output: 20, thoughts: 5, tool: 7, total: 1032 } }
  const second = { id: 'b', type: 'gemini', timestamp: ago(3 * MIN), tokens: { input: 50, cached: 80, output: 1 } }
  expect(read(geminiCli(), [{ sessionId: 's', kind: 'main', lastUpdated: ago(9 * MIN) }])).toEqual({ model: '', turn: 'fertig', isMain: true, lastAt: NOW - 9 * MIN })
  expect(read(geminiCli(), [user]).turn).toBe('läuft')
  expect(read(geminiCli(), [user, { ...first, tokens: null }, first]).turn).toBe('läuft')
  expect(read(geminiCli(), [user, { ...first, tokens: null }, first, first, second])).toEqual({
    model: 'gemini-3-pro', turn: 'fertig', isMain: true, lastAt: NOW - 3 * MIN, tokens: { in: 407, out: 26, cached: 680 },
  })
  expect(read(geminiCli(), [user, { ...first, toolCalls: [{ status: 'cancelled' }] }]).turn).toBe('fertig')
  expect(read(geminiCli(), [user, { type: 'error' }, { type: 'info' }]).turn).toBe('fehler')
  expect(read(geminiCli(), [{ kind: 'subagent' }]).isMain).toBe(false)
  // All at once, as a document or as an update, and a message without a name.
  expect(read(geminiCli(), [{ messages: [user, first] }]).tokens).toEqual({ in: 407, out: 25, cached: 600 })
  expect(read(geminiCli(), [{ $set: { lastUpdated: ago(MIN), messages: [{ type: 'gemini', tokens: { input: 3 } }] } }, undefined])).toEqual({ model: '', turn: 'fertig', isMain: true, lastAt: NOW - MIN, tokens: { in: 3, out: 0, cached: 0 } })
})

// --- reading on -------------------------------------------------------------

// A file held as bytes; `asked` are the pieces read of it.
const fileOf = (bytes: Uint8Array) => {
  const asked: [number, number][] = []
  const $ = { fs: { read: async (_: string, { offset, length }: { offset: number; length: number }) => {
    asked.push([offset, length])
    return { base64: bytes.slice(offset, offset + length).toBase64() }
  } } } as any
  return { $, asked }
}
const utf8 = (s: string) => new TextEncoder().encode(s)

test('a log is read on from where it stopped, and a line half written waits', async () => {
  const lines: string[] = []
  const take = (l: string) => void lines.push(l)
  const whole = utf8('eins\n\nzwöi €\ndre')
  let place = await readOn(fileOf(whole).$, 'x', whole.length, START, take)
  expect(lines).toEqual(['eins', 'zwöi €'])
  const more = utf8('eins\n\nzwöi €\ndrei\n')
  const next = fileOf(more)
  place = await readOn(next.$, 'x', more.length, place, take)
  expect(lines).toEqual(['eins', 'zwöi €', 'drei'])
  expect(place).toEqual({ at: more.length, isCut: false })
  expect(next.asked.length).toBe(1)
  await readOn(next.$, 'x', more.length, place, take)
  expect(next.asked.length).toBe(1)
})

test('a long line is read in one larger piece, one too long is passed over', async () => {
  const lines: number[] = []
  const long = utf8(`${'ä'.repeat(700_000)}\nkurz\n`)
  await readOn(fileOf(long).$, 'x', long.length, START, l => void lines.push(l.length))
  expect(lines).toEqual([700_000, 4])

  lines.length = 0
  const longer = new Uint8Array(LONGEST + 2_000_000).fill(120)
  const end = utf8('\nkurz\n')
  const both = new Uint8Array(longer.length + end.length)
  both.set(longer)
  both.set(end, longer.length)
  const place = await readOn(fileOf(both).$, 'x', both.length, START, l => void lines.push(l.length))
  expect(lines).toEqual([4])
  expect(place.at).toBe(both.length)
})

test('of a very long log only the end is read, and that is told', async () => {
  const lines: string[] = []
  const asked: number[] = []
  const $ = { fs: { read: async (_: string, { offset }: { offset: number }) => {
    asked.push(offset)
    return { base64: utf8('est einer Zeile\nganz\n').toBase64() }
  } } } as any
  const place = await readOn($, 'x', WHOLE + 1, START, l => void lines.push(l))
  expect(asked[0]!).toBeGreaterThan(WHOLE - 1_048_577)
  expect(lines[0]).toBe('ganz')
  expect(place.isCut).toBe(true)
})

// --- Hermes -----------------------------------------------------------------

test('the folder of Hermes is the one named, then HERMES_HOME, then where it lives by itself', () => {
  const env = { hermes: ' ~\\h ', local: 'C:\\Users\\Me\\AppData\\Local', home: 'C:\\Users\\Me' }
  expect(homesOf('D:\\my hermes\\', env, true)).toEqual(['D:/my hermes'])
  expect(homesOf('', env, true)).toEqual(['C:/Users/Me/h'])
  expect(homesOf('', { ...env, hermes: '' }, true)).toEqual(['C:/Users/Me/AppData/Local/hermes', 'C:/Users/Me/.hermes'])
  expect(homesOf('', { home: '/home/me' }, false)).toEqual(['/home/me/.hermes'])
  expect(homesOf('/', {}, false)).toEqual(['/'])
  expect(homesOf('', {}, false)).toEqual([])
})

test('the database is opened read-only, and its log only where the index to it stands', () => {
  expect(uriOf('C:/my # home?/state.db', false)).toBe('file:///C:/my%20%23%20home%3F/state.db?mode=ro&immutable=1')
  expect(uriOf('/home/me/state.db', true)).toBe('file:///home/me/state.db?mode=ro&readonly_shm=1')
  const file = (name: string, size = 1, mtimeMs = 1) => ({ name, size, mtimeMs })
  expect(stampIn('h', [])).toBeUndefined()
  expect(stampIn('h', [file('state.db', 4, 5)])).toEqual({ path: 'h/state.db', hasLog: false, changedAt: 5, mark: '4 5  ' })
  expect(stampIn('h', [file('state.db'), file('state.db-wal', 9, 8), file('state.db-shm')])).toEqual({ path: 'h/state.db', hasLog: true, changedAt: 8, mark: '1 1 9 8' })
  expect(stampIn('h', [file('state.db'), file('state.db-wal', 9, 8)])!.hasLog).toBe(false)
  expect(stampIn('h', [file('state.db'), file('state.db-wal', 0, 8), file('state.db-shm')])!.hasLog).toBe(false)
})

test('Hermes is asked for no words, titles or keys, and what a version lacks is left empty', () => {
  const all = questionOf(['id', 'model', 'started_at', 'ended_at', 'last_activity_at', 'turn_started_at', 'input_tokens', 'output_tokens', 'cache_read_tokens'])
  for (const c of ['model', 'last_activity_at', 'turn_started_at', 'input_tokens', 'cache_read_tokens']) expect(all).toContain(`s.${c}`)
  const old = questionOf(['id', 'model', 'started_at'])
  for (const c of ['last_activity_at', 'turn_started_at', 'input_tokens', 'ended_at']) expect(old).not.toContain(c)
  for (const q of [all, old]) {
    expect(q).toMatch(/^SELECT /)
    for (const never of ['content', 'title', 'system_prompt', 'description', 'billing', 'user_id', ';']) expect(q).not.toContain(never)
  }
})

test('the row of a session says whether an answer is still to come', () => {
  const row = (...x: (string | number)[]) => `${x.join('\t')}\r\n`
  expect(toldIn(row('nous/hermes-4', 100.5, '', 99, 10, 20, 30, 'user'), true)).toEqual({ source: '', model: 'nous/hermes-4', lastAt: 100_500, turn: 'läuft', tokens: { in: 10, out: 20, cached: 30 } })
  expect(toldIn(row('m', 100, '', '', 1, 2, 3, 'user'), true)!.turn).toBe('fertig')
  expect(toldIn(row('m', 100, 101, 99, 1, 2, 3, 'user'), true)!.turn).toBe('fertig')
  for (const [last, turn] of [['user', 'läuft'], ['tool', 'läuft'], ['assistant+', 'läuft'], ['assistant', 'fertig'], ['system', 'fertig'], ['', 'fertig']])
    expect(toldIn(row('m', 100, '', '', 1, 2, 3, last!), false)!.turn).toBe(turn as any)
  expect(toldIn(row('m', 100, '', '', '', '', '', ''), false)).toEqual({ source: '', model: 'm', lastAt: 100_000, turn: 'fertig' })
  expect(toldIn('', true)).toBeUndefined()
})

// --- what a card says -------------------------------------------------------

test('settings are read whatever was stored', () => {
  expect(setupIn(undefined)).toEqual({ gemini: 'auto', hermes: 'auto', home: '' })
  expect(setupIn({ gemini: 'on', hermes: 'maybe', home: 5 })).toEqual({ gemini: 'on', hermes: 'auto', home: '' })
  expect(setupIn({ gemini: 'off', hermes: 'on', home: 'D:/h' })).toEqual({ gemini: 'off', hermes: 'on', home: 'D:/h' })
})

test('times, counts and models read well in both languages', () => {
  setLanguage('en')
  expect([0, 59_999, MIN, 59 * MIN, 60 * MIN, 24 * 60 * MIN, 49 * 60 * MIN].map(agoText)).toEqual(['just now', 'just now', '1 min ago', '59 min ago', '1 h ago', '1 d ago', '2 d ago'])
  expect([0, 999, 1000, 12_345, 99_960, 999_499, 999_500, 4_041_508, 206_138_290, 2_500_000_000].map(roughly)).toEqual(['0', '999', '1k', '12.3k', '100k', '999k', '1M', '4M', '206M', '2.5B'])
  expect(tokensText({ in: 1, out: 2, cached: 0 })).toBe('1 in · 2 out')
  expect(tokensText({ in: 1, out: 2, cached: 3 })).toBe('1 in · 2 out · 3 cached')
  setLanguage('de')
  expect([0, MIN, 60 * MIN, 48 * 60 * MIN].map(agoText)).toEqual(['gerade eben', 'vor 1 Min.', 'vor 1 Std.', 'vor 2 T.'])
  expect([12_345, 1_250_000, 2_500_000_000].map(roughly)).toEqual(['12,3k', '1,3M', '2,5 Mrd.'])
  expect(tokensText({ in: 1, out: 2, cached: 3 })).toBe('1 rein · 2 raus · 3 aus dem Cache')
  expect(modelText('gemini-4-neon-high')).toBe('Gemini 4 Neon High')
  expect(modelText('anthropic/claude-opus-5-6')).toBe('Opus 5.6')
  expect(modelText('NousResearch/Hermes-4-405B')).toBe('Hermes-4-405B')
})

test('a card says at work only while there are signs of it, and never a number it does not have', () => {
  setLanguage('en')
  const told = { source: 'Gemini CLI', model: 'gemini-3-pro', lastAt: NOW, turn: 'läuft' as const }
  const at = (more: object, ms = 0) => cardOf('gemini', { isThere: true, told: { ...told, ...more } }, NOW + ms)
  expect(at({}, QUIET - 1).state).toBe('work')
  expect(at({}, QUIET)).toEqual({ id: 'gemini', name: 'Gemini', source: 'Gemini CLI', state: 'quiet', word: 'no recent activity', main: 'Gemini 3 Pro', ago: '10 min ago', tokens: '' })
  expect(at({ turn: 'fertig' }).word).toBe('idle')
  expect(at({ turn: 'fehler' }).state).toBe('bad')
  // A clock a little behind makes no time to come.
  expect(at({}, -MIN).ago).toBe('just now')
  expect(at({ lastAt: undefined, model: '' })).toEqual({ id: 'gemini', name: 'Gemini', source: 'Gemini CLI', state: 'quiet', word: 'no recent activity', main: 'Model not known', ago: '', tokens: '' })
  expect(cardOf('hermes', undefined, NOW).main).toBe('Not found on this computer')
  expect(cardOf('hermes', { isThere: true }, NOW).main).toBe('No session yet')
  expect(cardOf('hermes', { isThere: true, isUnreadable: true }, NOW).main).toBe('Its sessions cannot be read')

  const bare = at({ turn: 'fertig' })
  const full = at({ tokens: { in: 1, out: 2, cached: 3 } })
  expect(otherHeight(full)).toBeGreaterThan(otherHeight(bare))
  expect(otherSvg(300, bare)).not.toContain('Tokens')
  expect(otherAlt(full)).toBe('Gemini (Gemini CLI): working. Gemini 3 Pro. last activity just now. tokens of this session: 1 in · 2 out · 3 cached')
  // Every state at every width is a sound drawing, and text from a log stays text.
  const hostile = { source: '<b>\u0007', model: '<script>&' }
  for (const W of [240, 340, 900])
    for (const c of [bare, full, at({ turn: 'fehler' }), at({ ...hostile }), cardOf('hermes', undefined, NOW)]) {
      const drawn = otherSvg(W, c)
      expect(drawn).not.toMatch(/NaN|undefined|Infinity|<b>|<script>|\u0007/)
      expect(drawn).toContain(c.id === 'gemini' ? '#8f8cf4' : '#5fbf8f')
    }
  // Claude's own card gets its color only beside another's.
  expect(limitsSvg(300, [], false)).not.toContain('#D97757')
  expect(limitsSvg(300, [], false, null, '#D97757')).toContain('#D97757')
  setLanguage('de')
})

// --- in the panel -----------------------------------------------------------

// `size` makes a file seem longer than its text, which then stands at its end.
type Files = Record<string, { text: string; at: number; size?: number }>
type World = { files: Files; platform?: string; env?: Record<string, string>; answers?: Record<string, () => any>; store?: Record<string, unknown>; isTicking?: boolean }

const HOME = 'C:/Users/Me'
// On Windows the kit puts the drive before a path of another system.
const slashed = (p: string): string => p.replace(/\\/g, '/').replace(/^[A-Z]:(?=\/(home|data)\/)/, '')

const panel = async ($: any, on: any, world: World) => {
  const clock = { at: NOW }
  const store: Record<string, unknown> = world.store ?? { language: 'en' }
  const { files } = world
  const touched = new Set<string>()
  const ran: any[] = []
  const logged: string[] = []
  const env: Record<string, string> = world.env ?? { USERPROFILE: 'C:\\Users\\Me', LOCALAPPDATA: 'C:\\Users\\Me\\AppData\\Local', HOME: '/home/me' }
  const statOf = (p: string) => {
    const f = files[p]
    if (f) return { kind: 'file', size: f.size ?? utf8(f.text).length, mtimeMs: f.at, isLink: false, version: 1 }
    return Object.keys(files).some(x => x.startsWith(`${p}/`)) ? { kind: 'dir', size: 0, mtimeMs: 0, isLink: false, version: 1 } : undefined
  }
  const ticking = world.isTicking ? mock.clock(on, { now: NOW }) : undefined
  if (!ticking) {
    on('clock.every', () => ({ value: undefined }))
    on('clock.now', () => ({ value: clock.at }))
  }
  on('store.get', (_: unknown, e: any) => ({ value: store[e.key] }))
  on('store.set', (_: unknown, e: any) => {
    store[e.key] = e.value
    return { value: undefined }
  })
  on('store.keys', () => ({ value: Object.keys(store) }))
  on('command.register', () => ({ value: { command: 'live-status' } }))
  on('ui.open', () => ({ value: { isPlaced: true } }))
  on('ui.panes', () => ({ value: [{ id: 'live-status' }] }))
  on('ui.log', (_: unknown, e: any) => {
    logged.push(JSON.stringify(e))
    return { value: undefined }
  })
  on('session.usage', () => ({ value: { startedAt: 0, context: { window: 1, percent: 1, tokens: 1 }, rateLimits: [{ kind: 'five_hour', percentUsed: 30 }] } }))
  on('session.model', () => ({ value: 'claude-opus-5-6' }))
  on('session.info', () => ({ value: { platform: world.platform ?? 'windows' } }))
  on('session.start', (_: unknown, e: any) => ({ cwd: e.cwd }))
  on('turn.start', (_: unknown, e: any) => ({ turnId: e.turnId }))
  on('env.get', (_: unknown, e: any) => ({ value: env[e.name] }))
  on('process.hookEnv', () => ({ value: { CLAUDE_PLUGIN_ROOT: 'D:/mod' } }))
  on('process.run', (_: unknown, e: any) => {
    ran.push(e)
    const sql = e.init?.env?.LIVE_STATUS_SQL ?? e.env?.LIVE_STATUS_SQL ?? e.argv.at(-1)
    const said = world.answers?.[sql === COLUMNS ? 'columns' : 'row']?.() ?? { exitCode: 1, stderr: 'no such table' }
    return { value: { exitCode: 0, stdout: '', stderr: '', ...said } }
  })
  on('fs.list', (_: unknown, e: any) => {
    const dir = slashed(e.path)
    const names = new Set(Object.keys(files).filter(p => p.startsWith(`${dir}/`)).map(p => p.slice(dir.length + 1).split('/')[0]!))
    if (!names.size) throw new Error(`${dir} failed: ENOENT`)
    return { value: [...names].map(name => ({ name, ...statOf(`${dir}/${name}`)! })) }
  })
  on('fs.stat', (_: unknown, e: any) => {
    const stat = statOf(slashed(e.path))
    if (!stat) throw new Error(`${e.path} failed: ENOENT`)
    return { value: stat }
  })
  on('fs.read', (_: unknown, e: any) => {
    const path = slashed(e.path)
    const f = files[path]
    if (!f) throw new Error(`${path} failed: ENOENT`)
    touched.add(path)
    const { as, offset = 0, length = 4_194_304 } = { ...e, ...e.options }
    if (as !== 'bytes') return { value: f.text }
    const text = utf8(f.text)
    const before = (f.size ?? text.length) - text.length
    const piece = new Uint8Array(Math.min(length, before + text.length - offset)).fill(120)
    piece.set(text.slice(Math.max(0, offset - before), offset + length - before), Math.max(0, before - offset))
    return { value: { base64: piece.toBase64() } }
  })
  await $.session.start({ cwd: 'D:/x', surface: 'desktop', isInteractive: true })
  const draw = async (surface: string, columns = 45): Promise<string> => {
    const ui = await $.ui.mount({ plugin: 'live-status', component: 'Pane', requestId: 'live-status', surface, props: { title: 'x', isFocused: false, bodyColumns: columns, placement: 'dock', scroll: { offset: 0, bodyRows: 40 }, view: {} } })
    const tree = JSON.stringify(await ui.drawn())
    await ui.unmount()
    return tree
  }
  const say = async (args: string): Promise<string> => (await $.command.run({ command: 'live-status', args })).text
  return { clock, store, touched, ran, logged, ticking, draw, say, files }
}

const log = (...lines: object[]): string => lines.map(l => `${JSON.stringify(l)}\n`).join('')
const AGY = `${HOME}/.gemini/antigravity-cli`
const talk = (id: string, at: number, ...lines: object[]): Files => ({
  [`${AGY}/conversations/${id}.db`]: { text: 'x', at },
  [`${AGY}/brain/${id}/.system_generated/logs/transcript.jsonl`]: { text: log(...lines), at },
})
const SECRETS: Files = {
  [`${HOME}/.gemini/oauth_creds.json`]: { text: 'TOP-SECRET', at: 1 },
  [`${HOME}/.gemini/settings.json`]: { text: '{"apiKey":"TOP-SECRET"}', at: 1 },
  [`${HOME}/.gemini/google_accounts.json`]: { text: 'TOP-SECRET', at: 1 },
  [`${HOME}/AppData/Local/hermes/.env`]: { text: 'KEY=TOP-SECRET', at: 1 },
  [`${HOME}/AppData/Local/hermes/auth.json`]: { text: 'TOP-SECRET', at: 1 },
  [`${HOME}/AppData/Local/hermes/config.yaml`]: { text: 'api_key: TOP-SECRET', at: 1 },
}
const DB = `${HOME}/AppData/Local/hermes/state.db`
const COLS = 'id,model,started_at,ended_at,input_tokens,output_tokens,cache_read_tokens,last_activity_at,turn_started_at'
const hermesSays = (row: string) => ({ columns: () => ({ stdout: `${COLS}\r\n` }), row: () => ({ stdout: row }) })

test('with neither tool set up the panel is as it was, on every surface', async ($, on) => {
  const p = await panel($, on, { files: { [`${HOME}/.gemini/config/config.json`]: { text: '{}', at: 1 } } })
  for (const surface of SURFACES) {
    const tree = await p.draw(surface)
    expect(tree).toContain('Usage limits')
    expect(tree).not.toMatch(/Gemini|Hermes|#8f8cf4|#5fbf8f/)
    // Neither is Claude marked as one of several.
    expect(tree).not.toMatch(surface === 'desktop' ? /<circle cx=\\"18.5\\"/ : /"● "/)
  }
  expect(p.ran.filter(x => JSON.stringify(x).includes('sqlite')).length).toBe(0)
})

test("the newest session a person talks in shows, not an agent's of its own, and follows its log", async ($, on) => {
  const at = (ms: number) => ({ created_at: ago(ms) })
  const p = await panel($, on, {
    files: {
      ...talk('main', NOW - 2 * MIN, { type: 'USER_INPUT', ...at(5 * MIN), content: 'PRIVATE WORDS' }, { type: 'PLANNER_RESPONSE', ...at(2 * MIN), model: 'gemini-4-neon-high', input_tokens: 1500, output_tokens: 20, cache_read_tokens: 3_000_000, tool_calls: [{}] }),
      ...talk('agent', NOW - MIN, { type: 'PLANNER_RESPONSE', ...at(MIN), model: 'gemini-4-image', input_tokens: 1, output_tokens: 1 }),
      [`${AGY}/conversations/gone.db`]: { text: 'x', at: NOW },
      [`${AGY}/conversations/gone.db-shm`]: { text: 'x', at: NOW },
      ...SECRETS,
    },
    store: { language: 'en', others: { gemini: 'auto', hermes: 'off' } },
  })
  for (const surface of SURFACES) {
    const tree = await p.draw(surface)
    for (const word of ['Antigravity CLI', 'working', 'Gemini 4 Neon High', '2 min ago', '1.5k in · 20 out · 3M cached', '#8f8cf4', '#D97757']) expect(tree).toContain(word)
    expect(tree).not.toMatch(/PRIVATE|SECRET|Hermes|Image/)
  }
  // The turn ends.
  const path = `${AGY}/brain/main/.system_generated/logs/transcript.jsonl`
  p.files[path] = { text: p.files[path]!.text + log({ type: 'PLANNER_RESPONSE', ...at(0), model: 'gemini-4-neon-high', input_tokens: 500, output_tokens: 5 }), at: NOW }
  await p.say('gemini on')
  const after = await p.draw('desktop')
  for (const word of ['idle', 'just now', '2k in · 25 out']) expect(after).toContain(word)
  // Replaced by a shorter one, the log is read from the start.
  p.files[path] = { text: log({ type: 'USER_INPUT', ...at(0) }, { type: 'PLANNER_RESPONSE', ...at(0), model: 'm', input_tokens: 7, output_tokens: 8 }), at: NOW + 1 }
  await p.say('gemini auto')
  expect(await p.draw('desktop')).toContain('7 in · 8 out')
  for (const read of p.touched) expect(read).toMatch(/transcript\.jsonl$|roadmap\.json$|fahrplan\.json$/)
})

test('sessions of Gemini CLI show, new and old kind, and a folder of its own is followed', async ($, on) => {
  const chats = 'D:/cli/.gemini/tmp/proj/chats'
  const p = await panel($, on, {
    env: { GEMINI_CLI_HOME: 'D:\\cli\\' },
    files: {
      'D:/cli/.gemini/tmp/bin/rg.exe': { text: 'x', at: 1 },
      'D:/cli/.gemini/tmp/note.txt': { text: 'x', at: 1 },
      [`${chats}/session-old.json`]: { text: JSON.stringify({ kind: 'main', messages: [{ id: 'a', type: 'gemini', timestamp: ago(3 * MIN), model: 'gemini-2.5-pro', tokens: { input: 5, output: 6 } }] }), at: NOW - 3 * MIN },
      // Cut off, and an agent's own: neither is the session to show.
      [`${chats}/session-agent.jsonl`]: { text: log({ kind: 'subagent' }), at: NOW - MIN },
      [`${chats}/logs.json`]: { text: '[]', at: NOW },
    },
  })
  let tree = await p.draw('terminal')
  for (const word of ['Gemini CLI', 'Gemini 2.5 Pro', '5 in · 6 out', 'idle']) expect(tree).toContain(word)
  p.files[`${chats}/session-new.jsonl`] = { text: log({ sessionId: 's', projectHash: 'h', kind: 'main' }, { id: 'u', type: 'user', timestamp: ago(MIN) }), at: NOW }
  await p.say('gemini auto')
  tree = await p.draw('terminal')
  expect(tree).toContain('working')
  expect(tree).toContain('Model not known')
  expect(tree).not.toContain('Tokens')
})

test('where only agents wrote, the newest of them shows, and without a session the card says so', async ($, on) => {
  const p = await panel($, on, { files: { ...talk('agent', NOW, { type: 'PLANNER_RESPONSE', created_at: ago(0), model: 'gemini-x' }), ...talk('older', NOW - 5, { type: 'PLANNER_RESPONSE', created_at: ago(5), model: 'gemini-y' }) } })
  expect(await p.draw('desktop')).toContain('Gemini X')
  for (const f of Object.keys(p.files)) delete p.files[f]
  p.files[`${HOME}/.gemini/settings.json`] = { text: '{}', at: 1 }
  await p.say('gemini auto')
  expect(await p.draw('desktop')).toContain('No session yet')
})

test('Hermes is asked through the library of Windows, and only again once something changed', async ($, on) => {
  let row = `anthropic/claude-opus-5-6\t${(NOW - 3 * MIN) / 1000}\t\t${(NOW - 4 * MIN) / 1000}\t1200\t340\t0\ttool\r\n`
  const p = await panel($, on, { files: { [DB]: { text: 'db', at: 5 }, ...SECRETS }, answers: { columns: hermesSays('').columns, row: () => ({ stdout: row }) } })
  for (const surface of SURFACES) {
    const tree = await p.draw(surface)
    for (const word of ['Hermes', 'working', 'Opus 5.6', '3 min ago', '1.2k in · 340 out', '#5fbf8f', '#D97757']) expect(tree).toContain(word)
    expect(tree).not.toContain('SECRET')
  }
  const asked = () => p.ran.filter(x => JSON.stringify(x).includes('sqlite.ps1'))
  expect(asked().length).toBe(2)
  expect(JSON.stringify(asked())).toContain('immutable=1')
  // Unchanged it is not asked again; changed, only after a pause.
  p.clock.at += MIN
  await p.say('hermes auto')
  expect(asked().length).toBe(2)
  p.files[DB] = { text: 'db2', at: 6 }
  row = `m\t${p.clock.at / 1000}\t\t\t1300\t350\t9\tassistant`
  await p.say('hermes auto')
  expect(asked().length).toBe(3)
  expect(await p.draw('desktop')).toContain('1.3k in · 350 out · 9 cached')
  p.files[DB] = { text: 'db33', at: 7 }
  p.clock.at += 5000
  await p.say('hermes auto')
  expect(asked().length).toBe(3)
  // A fault keeps what was known, and says so in the debug log alone.
  p.clock.at += MIN
  row = undefined as any
  await p.say('hermes auto')
  expect(await p.draw('desktop')).toContain('350 out')
  for (const read of p.touched) expect(read).not.toMatch(/hermes|\.env|auth/)
})

test('elsewhere sqlite3 is asked, the newest profile shows, and a database it cannot read is said to be so', async ($, on) => {
  const home = '/home/me/.hermes'
  let isBroken = false
  const p = await panel($, on, {
    platform: 'macos',
    files: { [`${home}/state.db`]: { text: 'a', at: 1 }, [`${home}/profiles/work/state.db`]: { text: 'b', at: 2 }, [`${home}/profiles/work/state.db-wal`]: { text: 'c', at: 9 }, [`${home}/profiles/work/state.db-shm`]: { text: 'c', at: 9 }, [`${home}/profiles/x.txt`]: { text: '', at: 99 } },
    answers: { columns: () => (isBroken ? { exitCode: 1, stderr: 'file is not a database' } : { stdout: COLS }), row: hermesSays(`h\t${NOW / 1000}\t\t\t1\t2\t3\tuser\n`).row },
  })
  const tree = await p.draw('desktop')
  expect(tree).toContain('Hermes (work): idle')
  const mine = JSON.stringify(p.ran.filter(x => JSON.stringify(x).includes('sqlite3')))
  expect(mine).toContain('-readonly')
  expect(mine).toContain('/profiles/work/state.db?mode=ro&readonly_shm=1')

  isBroken = true
  p.files['/data/h/state.db'] = { text: 'zz', at: 3 }
  await p.say('hermes folder /data/h')
  expect(await p.draw('desktop')).toContain('Its sessions cannot be read')
  expect(p.logged.join()).toContain('file is not a database')
})

test('a database without a session yet, or without its tables, makes no numbers', async ($, on) => {
  const p = await panel($, on, { files: { [DB]: { text: 'db', at: 5 } }, answers: { columns: () => ({ stdout: '\n' }) } })
  expect(await p.draw('desktop')).toContain('No session yet')
})

test('each card can be forced on, off or left to itself, and the folder of Hermes be set, for good', async ($, on) => {
  const p = await panel($, on, { files: { ...talk('main', NOW, { type: 'USER_INPUT', created_at: ago(0) }), 'D:/my hermes/config.yaml': { text: 'x', at: 1 } } })
  expect(await p.draw('desktop')).toContain('Antigravity CLI')
  expect(await p.say('gemini off')).toBe('Gemini: hidden.')
  expect(await p.draw('desktop')).not.toMatch(/Gemini|#D97757"/)
  expect(await p.say(' HERMES  On ')).toBe('Hermes: always shown.')
  for (const surface of SURFACES) expect(await p.draw(surface)).toContain('Not found on this computer')
  expect(await p.say('hermes folder "D:\\my hermes"')).toBe('Hermes: D:\\my hermes.')
  expect(await p.draw('desktop')).toContain('No session yet')
  expect(await p.say('hermes auto')).toBe('Hermes: shown when it is set up here.')
  expect(p.store.others).toEqual({ gemini: 'off', hermes: 'auto', home: 'D:\\my hermes' })
  expect(await p.say('hermes')).toContain('Folder: D:\\my hermes.')
  expect(await p.say('hermes folder')).toContain('/live-status hermes folder <path>|auto')
  expect(await p.say('hermes folder D:/none')).toBe('Hermes: D:/none. There is no Hermes there yet.')
  expect(await p.say('hermes folder auto')).toBe('Hermes: the folder is found by itself. There is no Hermes there yet.')
  expect(await p.say('hermes')).toContain('found by itself')
  expect(await p.say('gemini')).toContain('Gemini: hidden.')
  // What cannot be is refused, and changes nothing.
  const before = JSON.stringify(p.store.others)
  for (const no of ['https://box:9119', 'ssh://box', 'me@box:/h', '\\\\nas\\h', '//nas/h']) expect(await p.say(`hermes folder ${no}`)).toContain('Only a folder on this computer')
  expect(await p.say('hermes folder here/h')).toContain('whole path')
  for (const no of ['gemini perhaps', 'gemini folder D:/x', 'hermes D:/x']) expect(await p.say(no)).toContain('Unknown setting')
  expect(JSON.stringify(p.store.others)).toBe(before)
  // The other words of the command mean what they did.
  expect(await p.say('klingon')).toContain('Unknown language')
})

test('the cards can be moved like the others, and speak German too', async ($, on) => {
  const p = await panel($, on, { store: { language: 'de' }, files: { ...talk('main', NOW, { type: 'USER_INPUT', created_at: ago(0) }, { type: 'PLANNER_RESPONSE', created_at: ago(0), model: 'gemini-4', input_tokens: 1500, output_tokens: 2, tool_calls: [{}] }), [DB]: { text: 'db', at: 5 } }, answers: hermesSays(`h\t${(NOW - 11 * MIN) / 1000}\t\t1\t1\t2\t3\tuser`) })
  for (const surface of SURFACES) {
    const tree = await p.draw(surface)
    for (const word of ['arbeitet', 'gerade eben', '1,5k rein · 2 raus', 'länger still', 'vor 11 Min.', '3 aus dem Cache']) expect(tree).toContain(word)
    for (const word of ['working', 'just now', 'cached', 'recent']) expect(tree).not.toContain(word)
    expect(tree.indexOf('Gemini')).toBeLessThan(tree.indexOf('Hermes'))
  }
  const ui = await ($ as any).ui.mount({ plugin: 'live-status', component: 'Pane', requestId: 'live-status', surface: 'desktop', props: { title: 'x', isFocused: false, bodyColumns: 45, placement: 'dock', scroll: { offset: 0, bodyRows: 40 }, view: {} } })
  await ui.press({ key: 'up-hermes' })
  await ui.press({ key: 'up-hermes' })
  await ui.unmount()
  expect((p.store.order as string[]).filter(x => ['agents', 'gemini', 'hermes'].includes(x))).toEqual(['hermes', 'agents', 'gemini'])
  const tree = await p.draw('desktop')
  expect(tree.indexOf('card-hermes')).toBeLessThan(tree.indexOf('card-agents'))
  expect(tree).toContain('Hermes: nach unten')
})

test('a session still being written as a document shows what is known of it, and is read once it is whole', async ($, on) => {
  const path = `${HOME}/.gemini/tmp/p/chats/session-1.json`
  const p = await panel($, on, { files: { [path]: { text: '{"messages": [', at: NOW } } })
  expect(await p.draw('desktop')).toContain('Model not known')
  p.files[path] = { text: JSON.stringify({ messages: [{ type: 'gemini', model: 'gemini-3', timestamp: ago(0) }] }), at: NOW + 1 }
  await p.say('gemini auto')
  expect(await p.draw('desktop')).toContain('Gemini 3')
  // One too large for a single read is left alone.
  p.files[path] = { text: '{}', at: NOW + 2, size: LONGEST + 1 }
  await p.say('gemini auto')
  expect(await p.draw('desktop')).toContain('Gemini 3')
})

test('of a log too long to be read whole the state shows, but no sum of tokens', async ($, on) => {
  const files = talk('main', NOW, { type: 'USER_INPUT', created_at: ago(MIN) }, { type: 'PLANNER_RESPONSE', created_at: ago(0), model: 'gemini-4', input_tokens: 11, output_tokens: 22 })
  const path = Object.keys(files).find(x => x.endsWith('.jsonl'))!
  files[path] = { ...files[path]!, text: `\n${files[path]!.text}`, size: WHOLE + 5_000_000 }
  const p = await panel($, on, { files })
  const tree = await p.draw('desktop')
  for (const word of ['Gemini 4', 'idle', 'just now']) expect(tree).toContain(word)
  expect(tree).not.toContain('Tokens')
})

test('the cards follow by themselves as time goes on', async ($, on) => {
  const p = await panel($, on, { isTicking: true, files: {} })
  expect(await p.draw('desktop')).not.toContain('Antigravity')
  Object.assign(p.files, talk('main', NOW, { type: 'USER_INPUT', created_at: ago(0) }))
  await p.ticking!.advance(EVERY)
  const tree = await p.draw('desktop')
  expect(tree).toContain('Antigravity CLI')
  expect(tree).toContain('working')
  // With no further sign it is not said to be at work for ever.
  await p.ticking!.advance(QUIET)
  expect(await p.draw('desktop')).toContain('no recent activity')
})

test('at the usual width of the panel the tokens stand there whole, in both languages', () => {
  const told = { source: 'Antigravity CLI', model: 'gemini-3-pro', turn: 'fertig', isMain: true, lastAt: NOW, tokens: { in: 888_800, out: 888_800, cached: 888_800_000 } } as any
  for (const language of ['en', 'de'] as const) {
    setLanguage(language)
    const card = cardOf('gemini', { isThere: true, told }, NOW)
    expect(otherSvg(352, card)).toContain(`Tokens: ${card.tokens}`)
  }
})
