// What is asked of Hermes' database, and how it is opened. Without imports, so that tools/sqlite.test.mjs can put the very
// same question to a real one.

/** `path` as SQLite takes it with ways to open it. With no log beside it the file alone is the whole database. */
export const uriOf = (path: string, hasLog: boolean): string => {
  const at = path.split('/').map((x, i) => (i === 0 && /^[a-z]:$/i.test(x) ? x : encodeURIComponent(x))).join('/')
  return `file://${at.startsWith('/') ? '' : '/'}${at}?mode=ro&${hasLog ? 'readonly_shm=1' : 'immutable=1'}`
}

/** Asks for the newest session. Versions of Hermes differ in their columns: what one lacks is left empty. */
export const questionOf = (columns: string[]): string => {
  const of = (name: string): string => (columns.includes(name) ? `s.${name}` : 'NULL')
  const spoke = '(SELECT MAX(m.timestamp) FROM messages m WHERE m.session_id = s.id)'
  const last = `(SELECT m.role || CASE WHEN COALESCE(m.tool_calls, '') IN ('', '[]') THEN '' ELSE '+' END FROM messages m WHERE m.session_id = s.id ORDER BY m.id DESC LIMIT 1)`
  return `SELECT ${of('model')}, COALESCE(${of('last_activity_at')}, ${spoke}, s.started_at) AS at, ${of('ended_at')}, ${of('turn_started_at')}, ${of('input_tokens')}, ${of('output_tokens')}, ${of('cache_read_tokens')}, ${last} FROM sessions s ORDER BY at DESC LIMIT 1`
}
export const COLUMNS = "SELECT group_concat(name) FROM pragma_table_info('sessions')"
