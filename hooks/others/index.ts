// The cards of Gemini and Hermes: when they show, what they say, and the settings behind them.
import { atom, read, update } from 'claude-code'
import type { EngineInterface } from 'claude-code'

import type { Found, Mode, OtherId, Setup, Told, Tokens } from '../../types'
import { DOT, DOT_W, PAD, RED, cardHead, chip, chipWidth, fit, modelName, slab, svg, text, widthOf } from '../draw'
import type { Pair } from '../draw'
import { tr } from '../lang'
import { lookForGemini } from './gemini'
import { lookForHermes } from './hermes'

export const OTHERS: OtherId[] = ['gemini', 'hermes']
export const NAME: Record<OtherId, string> = { gemini: 'Gemini', hermes: 'Hermes' }
// As words the colors of the icon are too pale on a light card.
const WORD: Record<OtherId, Pair> = { gemini: ['#6a5fd8', '#aba4ff'], hermes: ['#1f8a5b', '#5fcb98'] }

const others = atom({ plugin: 'live-status', key: 'others' } as const, {})
const AUTO: Setup = { gemini: 'auto', hermes: 'auto', home: '' }
const setup = atom({ plugin: 'live-status', key: 'setup' } as const, AUTO)
const KEY = 'others'

// --- the settings -----------------------------------------------------------

const modeIn = (x: unknown): Mode => (x === 'on' || x === 'off' ? x : 'auto')
export const setupIn = (kept: any): Setup => ({ gemini: modeIn(kept?.gemini), hermes: modeIn(kept?.hermes), home: typeof kept?.home === 'string' ? kept.home : '' })

export async function loadOthers($: EngineInterface): Promise<void> {
  const kept = setupIn(await $.store.get(KEY))
  await update($, setup, () => kept)
}

const HELP = '/live-status gemini on|off|auto, /live-status hermes on|off|auto, /live-status hermes folder <path>|auto'
const modeText = (mode: Mode): string =>
  ({ on: tr('always shown', 'immer da'), off: tr('hidden', 'ausgeblendet'), auto: tr('shown when it is set up here', 'da, sobald es hier eingerichtet ist') })[mode]

/** Carries out `gemini …` or `hermes …` and answers it; nothing where the words are about neither. */
export async function setOthers($: EngineInterface, args: string): Promise<string | undefined> {
  const [, word = '', rest = ''] = /^(gemini|hermes)(?:\s+(.*))?$/is.exec(args.trim()) ?? []
  if (!word) return undefined
  const id = word.toLowerCase() as OtherId
  const wish = rest.trim()
  const [, folder] = /^folder(?:\s+(.*))?$/is.exec(wish) ?? []
  const before = await read($, setup)
  const isFolder = id === 'hermes' && /^folder\b/i.test(wish)
  if (!wish || (isFolder && !folder))
    return `${NAME[id]}: ${modeText(before[id])}.${id === 'hermes' ? ` ${tr('Folder', 'Ordner')}: ${before.home || tr('found by itself', 'wird selbst gefunden')}.` : ''}\n${HELP}`
  let next: Setup
  if (isFolder) {
    const path = folder!.trim().replace(/^(["'])(.*)\1$/, '$2')
    // The engine opens nothing over a network, and this plugin asks for no password.
    if (/^([a-z][a-z0-9+.-]+:\/\/|[\\/]{2}|[^\s\\/]+@)/i.test(path)) return tr('Only a folder on this computer can be read, not an address.', 'Nur ein Ordner auf diesem Computer lässt sich lesen, keine Adresse.')
    if (!/^auto$/i.test(path) && !/^(~|[a-z]:[\\/]|\/)/i.test(path)) return tr('Please name the whole path of the folder.', 'Bitte den vollständigen Pfad des Ordners angeben.')
    next = { ...before, home: /^auto$/i.test(path) ? '' : path }
  } else {
    const mode = wish.toLowerCase()
    if (mode !== 'on' && mode !== 'off' && mode !== 'auto') return `${tr('Unknown setting. Possible are', 'Unbekannte Einstellung. Möglich sind')}: ${HELP}`
    next = { ...before, [id]: mode }
  }
  await $.store.set(KEY, next)
  await update($, setup, () => next)
  await lookAround($)
  if (!isFolder) return `${NAME[id]}: ${modeText(next[id])}.`
  const isThere = (await read($, others)).hermes?.isThere
  const at = next.home ? `Hermes: ${next.home}.` : tr('Hermes: the folder is found by itself.', 'Hermes: Der Ordner wird selbst gefunden.')
  return isThere || next.hermes === 'off' ? at : `${at} ${tr('There is no Hermes there yet.', 'Dort ist noch kein Hermes.')}`
}

// --- looking ----------------------------------------------------------------

/** How often it is looked for something new. */
export const EVERY = 10_000
let looking: Promise<void> | undefined

/** Looks what the tools wrote since the last time. A card that is off costs nothing. */
export async function lookAround($: EngineInterface): Promise<void> {
  // Not beside a look under way, but after it: a setting may have changed meanwhile.
  while (looking) await looking
  looking = (async () => {
    const { gemini, hermes, home } = await read($, setup)
    const miss = (): Found => ({ isThere: false })
    const next = {
      ...(gemini !== 'off' && { gemini: await lookForGemini($).catch(miss) }),
      ...(hermes !== 'off' && { hermes: await lookForHermes($, home).catch(miss) }),
    }
    if (JSON.stringify(next) !== JSON.stringify(await read($, others))) await update($, others, () => next)
  })().catch(() => undefined)
  try {
    await looking
  } finally {
    looking = undefined
  }
}

/** The look on the clock's beat: skipped while one is still under way. */
export function lookAgain($: EngineInterface): void {
  if (!looking) void lookAround($)
}

// --- what a card says -------------------------------------------------------

/** After this long without a word an unfinished turn is not said to be at work any more. */
export const QUIET = 600_000

const MINUTE = 60_000
export const agoText = (ms: number): string => {
  const min = Math.floor(ms / MINUTE)
  if (min < 1) return tr('just now', 'gerade eben')
  if (min < 60) return tr(`${min} min ago`, `vor ${min} Min.`)
  const h = Math.floor(min / 60)
  return h < 24 ? tr(`${h} h ago`, `vor ${h} Std.`) : tr(`${Math.floor(h / 24)} d ago`, `vor ${Math.floor(h / 24)} T.`)
}

/** A count in three figures or so. */
export const roughly = (n: number): string => {
  const short = (x: number): string => String(x < 99.95 ? Math.round(x * 10) / 10 : Math.round(x)).replace('.', tr('.', ','))
  if (n < 1000) return String(Math.round(n))
  if (n < 999_500) return tr(`${short(n / 1000)}k`, `${short(n / 1000)} Tsd.`)
  return n < 999_500_000 ? tr(`${short(n / 1e6)}M`, `${short(n / 1e6)} Mio.`) : tr(`${short(n / 1e9)}B`, `${short(n / 1e9)} Mrd.`)
}

export const tokensText = (t: Tokens): string =>
  [`${roughly(t.in)} ${tr('in', 'rein')}`, `${roughly(t.out)} ${tr('out', 'raus')}`, t.cached > 0 && `${roughly(t.cached)} ${tr('cached', 'aus dem Cache')}`].filter(Boolean).join(' · ')

/** A model as a person calls it: without its provider, and Google's in words. */
export const modelText = (id: string): string => {
  const bare = id.slice(id.lastIndexOf('/') + 1)
  return /^gemini-/i.test(bare) ? bare.split('-').map(x => x.charAt(0).toUpperCase() + x.slice(1)).join(' ') : modelName(bare)
}

const clean = (s: string): string => s.replace(/[\s\p{Cc}\p{Cf}\p{Cs}\p{Co}\p{Cn}]+/gu, ' ').trim().slice(0, 80)

export type Card = {
  id: OtherId
  name: string
  source: string
  state: 'work' | 'idle' | 'quiet' | 'bad' | 'none'
  // The state in a word, then what the lines beneath the head say.
  word: string
  main: string
  ago: string
  tokens: string
}

/** What the card of a tool says at this moment. */
export const cardOf = (id: OtherId, found: Found | undefined, at: number): Card => {
  const told: Told | undefined = found?.told
  const card = { id, name: NAME[id], source: clean(told?.source ?? ''), ago: '', tokens: '' }
  if (!told) {
    const main = found?.isUnreadable
      ? tr('Its sessions cannot be read', 'Die Sitzungen lassen sich nicht lesen')
      : found?.isThere
        ? tr('No session yet', 'Noch keine Sitzung')
        : tr('Not found on this computer', 'Auf diesem Computer nicht gefunden')
    return { ...card, state: 'none', word: '', main }
  }
  const silence = told.lastAt === undefined ? Infinity : Math.max(0, at - told.lastAt)
  const state = told.turn === 'fehler' ? 'bad' : told.turn === 'fertig' ? 'idle' : silence < QUIET ? 'work' : 'quiet'
  return {
    ...card,
    state,
    word: { work: tr('working', 'arbeitet'), idle: tr('idle', 'bereit'), quiet: tr('no recent activity', 'länger still'), bad: tr('stopped with an error', 'mit Fehler beendet') }[state],
    main: clean(modelText(told.model)) || tr('Model not known', 'Modell nicht bekannt'),
    ago: Number.isFinite(silence) ? agoText(silence) : '',
    tokens: told.tokens ? tokensText(told.tokens) : '',
  }
}

/** The cards that are to show, by the settings and by what was found. */
export async function othersNow($: EngineInterface, at: number): Promise<Card[]> {
  const modes = await read($, setup)
  const found = await read($, others)
  return OTHERS.filter(id => modes[id] === 'on' || (modes[id] === 'auto' && found[id]?.isThere)).map(id => cardOf(id, found[id], at))
}

export const otherHeight = (c: Card): number => (c.tokens ? 80 : 60)

export const otherAlt = (c: Card): string =>
  [[c.name, c.source && `(${c.source})`, c.word && `: ${c.word}`].filter(Boolean).join(' ').replace(' :', ':'), c.main, c.ago && `${tr('last activity', 'zuletzt aktiv')} ${c.ago}`, c.tokens && `${tr('tokens of this session', 'Tokens dieser Sitzung')}: ${c.tokens}`].filter(Boolean).join('. ')

/** Head with the state, the model and when it last did something, and what the session used so far. */
export const otherSvg = (W: number, c: Card): string => {
  const H = otherHeight(c)
  const isPill = c.state === 'work' || c.state === 'bad'
  const taken = isPill ? chipWidth(c.word, c.state === 'work') : widthOf(c.word, 12)
  const from = PAD + DOT_W + widthOf(c.name, 15) * 1.05 + 9
  const bar = W - 2 * PAD
  return svg(
    W,
    H,
    { a: WORD[c.id], bad: RED },
    `${slab(W, H, { top: true, bottom: true })}${cardHead(W - PAD, c.name, fit(c.source, 12, W - PAD - taken - 10 - from), '', '', DOT[c.id])}
${isPill ? chip(W - PAD, 10, c.word, c.state === 'work' ? 'a' : 'bad', c.state === 'work') : text(W - PAD, 24, c.word, { size: 12, cls: 'm', end: true })}
${text(PAD, 47, fit(c.main, 13, bar - widthOf(c.ago, 12) - 10), { size: 13, weight: 600, cls: c.state === 'none' ? 's' : 't' })}${text(W - PAD, 47, c.ago, { size: 12, cls: 'm', end: true })}
${c.tokens ? text(PAD, 67, fit(`Tokens: ${c.tokens}`, 12, bar), { size: 12, cls: 's' }) : ''}`,
  )
}
