// Measures how much of the plugin its tests run: `claude plugin test` itself does not say.
//   cd tools && npm install && npm run coverage [-- <part of a path> ...]
// A copy of the plugin whose code counts what it runs is tested in a temporary folder. The tests and the plugin run apart
// from each other, so both hand over their counts: the plugin through its own command, the tests in what they print.
// Exits 1 where a test fails.
import { spawnSync } from 'node:child_process'
import { cpSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { basename, join, relative, sep } from 'node:path'
import { fileURLToPath } from 'node:url'
import coverage from 'istanbul-lib-coverage'
import { createInstrumenter } from 'istanbul-lib-instrument'

const root = fileURLToPath(new URL('..', import.meta.url))
const wanted = process.argv.slice(2)
const copy = mkdtempSync(join(tmpdir(), 'live-status-coverage-'))
const MARK = 'COVERAGE '
const ASK = '__coverage__'

try {
  cpSync(root, copy, { recursive: true, filter: p => !/node_modules|[\\/]\.git$|\.png$/.test(p) })
  const instrumenter = createInstrumenter({ esModules: true, parserPlugins: ['typescript', 'jsx'], coverageGlobalScope: 'globalThis', coverageGlobalScopeFunc: false, compact: false })
  const files = readdirSync(join(copy, 'hooks'), { recursive: true }).map(f => join(copy, 'hooks', f)).filter(f => /\.tsx?$/.test(f))
  for (const file of files) {
    const code = readFileSync(file, 'utf8')
    if (/\.test\.tsx?$/.test(file)) {
      // Each test ends by handing over the counts of the plugin and its own.
      const kit = code.replace(/import \{([^}]*)\btest\b([^}]*)\} from 'claude-code\/testing'/, "import {$1test as rawTest$2} from 'claude-code/testing'")
      writeFileSync(file, `${kit}
function test(name: string, body: any) {
  rawTest(name, async ($: any, on: any) => {
    try {
      await body($, on)
    } finally {
      const { text } = await $.command.run({ command: 'live-status', args: '${ASK}' }).catch(() => ({ text: '' }))
      if (text) console.log('${MARK}' + text)
      console.log('${MARK}' + JSON.stringify((globalThis as any).__coverage__ ?? {}))
    }
  })
}
`)
      continue
    }
    // Drawn on the surface itself, in another place again: it cannot hand over anything.
    if (basename(file) === 'clawd.tsx') continue
    // The engine wants to see the state's values declared as such: there the count goes before the declaration.
    const counted = instrumenter.instrumentSync(code, file).replace(/((?:export )?const \w+ = )\((cov_\w+\(\)\.s\[\d+\]\+\+), atom\(/g, '$2; $1(atom(')
    writeFileSync(file, basename(file) === 'register.tsx' && !file.includes(`${sep}clawd${sep}`)
      ? counted.replace(/(on\('command\.run',\s*\{\s*command: 'live-status'\s*\},\s*async \(\$, e\) => \{)/, `$1 if (e.args === '${ASK}') return { text: JSON.stringify((globalThis as any).__coverage__) };`)
      : counted)
  }
  const run = spawnSync('claude', ['plugin', 'test', `"${copy}"`], { encoding: 'utf8', shell: true, maxBuffer: 1 << 30 })
  const map = coverage.createCoverageMap({})
  const said = `${run.stdout}\n${run.stderr}`.split('\n')
  for (const line of said) {
    const at = line.indexOf(MARK)
    if (at >= 0) map.merge(JSON.parse(line.slice(at + MARK.length)))
  }
  const unloaded = said.find(l => l.includes('did not load'))
  if (unloaded) console.log(unloaded.trim().slice(0, 600))
  console.log(said.filter(l => /^\(fail\)|^ *\d+ (pass|fail)|^Ran /.test(l)).join('\n'))
  const shown = map.files().map(f => [relative(copy, f).replaceAll(sep, '/'), map.fileCoverageFor(f)]).filter(([f]) => !wanted.length || wanted.some(w => f.includes(w))).sort(([a], [b]) => a.localeCompare(b))
  const row = (name, s) => console.log(name.padEnd(28), ...['lines', 'statements', 'functions', 'branches'].map(k => `${s[k].pct}%`.padStart(10)))
  console.log('file'.padEnd(28), ...['lines', 'statements', 'functions', 'branches'].map(k => k.padStart(10)))
  const all = coverage.createCoverageSummary()
  for (const [f, c] of shown) {
    row(f, c.toSummary())
    all.merge(c.toSummary())
    if (wanted.length) {
      const open = Object.entries(c.b).flatMap(([id, n]) => n.flatMap((x, i) => (x ? [] : [c.branchMap[id].locations[i]?.start?.line ?? c.branchMap[id].loc.start.line])))
      if (c.getUncoveredLines().length || open.length) console.log(`  lines not run: ${c.getUncoveredLines().join(', ') || 'none'}; branches not taken at: ${[...new Set(open)].join(', ') || 'none'}`)
    }
  }
  row('all', all)
  process.exitCode = run.status || (shown.length ? 0 : 1)
} finally {
  rmSync(copy, { recursive: true, force: true })
}
