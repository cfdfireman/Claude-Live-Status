// A log that only grows, read a piece at a time: each look takes up where the last one stopped.
import type { EngineInterface } from 'claude-code'

const PIECE = 1_048_576
/** The most one read may ask for. */
export const LONGEST = 4_194_304
/** Of a longer log only the end is read; what is counted in it is then not known. */
export const WHOLE = 33_554_432

/** How far a log is read, in bytes, and whether its beginning was left out. */
export type Place = { at: number; isCut: boolean }
export const START: Place = { at: 0, isCut: false }

const NEW_LINE = 10

/**
 * Hands on every whole line up to `size`, and says how far it came. A line still being written waits for the next look;
 * one longer than a single read may be is passed over.
 */
export async function readOn($: EngineInterface, path: string, size: number, from: Place, take: (line: string) => void): Promise<Place> {
  const isFirst = from.at === 0 && size > WHOLE
  let at = isFirst ? size - PIECE : from.at
  // Set where what comes first is only the rest of a line.
  let isTorn = isFirst
  let length = PIECE
  while (at < size) {
    const asked = Math.min(length, size - at)
    const { base64 } = await $.fs.read(path, { as: 'bytes', offset: at, length: asked })
    // Read as bytes: cut within a character, a text would no longer say how long it was.
    const bytes = Uint8Array.fromBase64(base64)
    const end = bytes.lastIndexOf(NEW_LINE)
    if (end < 0) {
      if (at + asked >= size) break
      if (length < LONGEST) {
        length = LONGEST
        continue
      }
      isTorn = true
      at += asked
      continue
    }
    const lines = new TextDecoder().decode(bytes.subarray(0, end)).split('\n')
    if (isTorn) lines.shift()
    isTorn = false
    for (const line of lines) if (line.trim()) take(line)
    at += end + 1
    length = PIECE
  }
  return { at, isCut: from.isCut || isFirst }
}
