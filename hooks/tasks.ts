// The task tools of Claude Code: one call for each task, where the desktop app's list and the todo tool send the whole list.
// Pure functions.
import type { Agent, Row, Step } from '../types'
import { GREEN, CLAY as HANDS_ON, PAD, TEXT_X, fit, rail, slab, svg, text } from './draw'
import { tr } from './lang'

const oneLine = (s: unknown): string => {
  const line = String(s ?? '').replace(/\s+/g, ' ').trim()
  return line.length > 120 ? `${line.slice(0, 119)}…` : line
}

/** The task a call is about. A new one has its number only in the answer. */
export const taskIdIn = (tool: string, input: any, result: any): string | undefined => {
  const id = tool === 'TaskCreate' ? result?.task?.id : tool === 'TaskUpdate' ? (input?.taskId ?? result?.taskId) : undefined
  return id === undefined || id === null || id === '' ? undefined : String(id)
}

/** The list after a call that went through. A list that does not hold the task stays the very same. */
export const withTask = (steps: Step[], tool: string, input: any, result: any): Step[] => {
  const id = taskIdIn(tool, input, result)
  if (id === undefined || result?.success === false) return steps
  if (tool === 'TaskCreate') return [...steps.filter(x => x.id !== id), { id, content: oneLine(result?.task?.subject ?? input?.subject), status: 'pending' as const }].slice(-40)
  if (!steps.some(x => x.id === id)) return steps
  const { status, subject } = input ?? {}
  if (status === 'deleted') return steps.filter(x => x.id !== id)
  const isKnown = status === 'pending' || status === 'in_progress' || status === 'completed'
  return steps.map(x => (x.id === id ? { ...x, ...(isKnown && { status }), ...(subject && { content: oneLine(subject) }) } : x))
}

/** The rows with each agent right beneath the one that started it, and how deep it stands. One whose parent is gone stands alone. */
export const nested = (rows: Row[], agents: Agent[]): Row[] => {
  const parentOf = new Map(agents.map(a => [a.id, a.parentId]))
  const has = new Set(rows.map(x => x.id))
  const seen = new Set<string>()
  const under = (parent: Row | undefined, depth: number): Row[] =>
    rows
      .filter(x => {
        const id = parentOf.get(x.id)
        return !seen.has(x.id) && (parent ? id === parent.id : id === undefined || !has.has(id) || id === x.id)
      })
      .flatMap(x => {
        seen.add(x.id)
        return [parent ? { ...x, depth, under: parent.name } : x, ...under(x, depth + 1)]
      })
  const all = under(undefined, 0)
  return [...all, ...rows.filter(x => !seen.has(x.id))]
}

export type Sub = { mark: 'ok' | 'now' | 'to'; title: string }
export const SUB_MARK: Record<Sub['mark'], string> = { ok: '✓', now: '●', to: '○' }

/** An agent's own steps in a few lines: from three on those done are only counted, and of those to come the next two show. */
export const subsOf = (steps: Step[] = []): Sub[] => {
  const of = (status: Step['status'], mark: Sub['mark']): Sub[] => steps.filter(x => x.status === status).map(x => ({ mark, title: x.content }))
  const done = of('completed', 'ok')
  const next = of('pending', 'to')
  const more = next.length - 2
  return [
    ...(done.length > 2 ? [{ mark: 'ok' as const, title: tr(`${done.length} steps done`, `${done.length} Schritte geschafft`) }] : done),
    ...of('in_progress', 'now'),
    ...(more > 1 ? [...next.slice(0, 2), { mark: 'to' as const, title: tr(`${more} more open`, `${more} weitere offen`) }] : next),
  ]
}

export const SUB_H = 21
const DOT_X = TEXT_X + 8

/** One step of an agent, set in beneath its figure. */
export const subSvg = (W: number, { mark, title }: Sub, isLinked: boolean): string => {
  const cy = SUB_H / 2
  const from = DOT_X + 14
  const dot =
    mark === 'ok'
      ? `<circle class="ok" cx="${DOT_X}" cy="${cy}" r="6"/><path d="M${DOT_X - 2.700} ${cy + 0.2}l1.900 1.900 3.500-3.900" class="tick" fill="none" stroke-width="1.500" stroke-linecap="round" stroke-linejoin="round"/>`
      : mark === 'now'
        ? `<circle class="now pulse" cx="${DOT_X}" cy="${cy}" r="4.500"/>`
        : `<circle class="hollow" cx="${DOT_X}" cy="${cy}" r="5" fill="none" stroke-width="1.600"/>`
  return svg(W, SUB_H, { ok: GREEN, now: HANDS_ON }, `${slab(W, SUB_H)}${isLinked ? rail(0, SUB_H) : ''}${dot}${text(from, cy + 4, fit(title, 12, W - PAD - from), { size: 12, cls: mark === 'now' ? 't' : 's' })}`)
}
