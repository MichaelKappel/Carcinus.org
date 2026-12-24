'use strict';
// Turns test and coverage files into a short report. With --require-sql, a skipped SQL Server test is a failure.
const fs = require('node:fs'), path = require('node:path');
const folder = process.argv[2] ?? 'artifacts/tests', walk = d => fs.existsSync(d) ? fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(path.join(d, e.name)) : path.join(d, e.name)) : [];
const files = walk(folder), results = files.filter(f => f.endsWith('.trx')).flatMap(f => [...fs.readFileSync(f, 'utf8').matchAll(/<UnitTestResult\b[^>]*>/g)].map(m => ({ name: m[0].match(/testName="([^"]*)"/)[1], outcome: m[0].match(/outcome="([^"]*)"/)?.[1] })));
const lines = new Map();
for (const file of files.filter(f => f.endsWith('.cobertura.xml')))
    for (const c of fs.readFileSync(file, 'utf8').matchAll(/<class\b[^>]*filename="([^"]*)"[^>]*>([\s\S]*?)<\/class>/g)) {
        if (/[\\/](obj|Migrations)[\\/]/.test(c[1])) continue;
        const own = lines.get(c[1]) ?? lines.set(c[1], new Map()).get(c[1]);
        for (const l of c[2].matchAll(/<line number="(\d+)" hits="(\d+)"/g)) own.set(l[1], Math.max(own.get(l[1]) ?? 0, Number(l[2])));
    }
const share = maps => { const all = maps.flatMap(m => [...m.values()]); return { total: all.length, percent: all.length ? 100 * all.filter(Boolean).length / all.length : 0 }; };
const count = o => results.filter(r => r.outcome === o).length, sql = results.filter(r => /SqlTests|SchemaTests|SqlServerTests/.test(r.name)), idle = sql.filter(r => r.outcome !== 'Passed');
const projects = Map.groupBy ? Map.groupBy([...lines], ([f]) => f.replace(/\\/g, '/').match(/Carcinus\.[\w.]+(?=\/)/)?.[0] ?? 'Other') : new Map();
const report = ['## Tests', '', `${count('Passed')} passed, ${count('Failed')} failed, ${results.length - count('Passed') - count('Failed')} skipped. ${sql.length - idle.length} of ${sql.length} SQL Server tests passed.`, '',
    '## Line coverage', '', '| Project | Covered | Lines |', '| --- | ---: | ---: |', ...[...projects].map(([name, own]) => [name, share(own.map(([, m]) => m))]).sort((a, b) => a[1].percent - b[1].percent).map(([name, s]) => `| ${name} | ${s.percent.toFixed(1)}% | ${s.total} |`), `| **All** | **${share([...lines.values()]).percent.toFixed(1)}%** | ${share([...lines.values()]).total} |`, '',
    '## Largest untested files', '', ...[...lines].map(([f, m]) => [f, share([m])]).filter(([, s]) => s.percent === 0).sort((a, b) => b[1].total - a[1].total).slice(0, 10).map(([f, s]) => `- ${f} (${s.total} lines)`)].join('\n');
console.log(report);
if (process.env.GITHUB_STEP_SUMMARY) fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, report + '\n');
const faults = [!results.length && 'No test results were found.', count('Failed') && 'Tests failed.', process.argv.includes('--require-sql') && (!sql.length || idle.length) && 'SQL Server tests did not all run: ' + (idle.map(r => r.name).join(', ') || 'none found')].filter(Boolean);
if (faults.length) { console.error(faults.join('\n')); process.exit(1); }
