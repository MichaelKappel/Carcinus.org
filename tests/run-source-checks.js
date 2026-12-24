'use strict';
// Runs every check that needs no build. The release arguments come from the command recorded in README.md.
const { spawnSync } = require('node:child_process'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..');
const release = fs.readFileSync(path.join(root, 'README.md'), 'utf8').match(/--previous-version=\S+ --archive-name=[^\s`]+/)[0].split(' ');
const own = { 'uai-teleodynamic-ai-carcinus-memory-validation.js': ['--public-checkout', ...release], 'meeting-retest-source-validation.js': ['--public-checkout'] };
// These two belong to a retired section and a live site review.
const skip = new Set(['teleodynamic-ai-carcinus-static-section-validation.js']);
const files = fs.readdirSync(__dirname).filter(f => /(validation|behavior)\.js$/.test(f) && !skip.has(f)).sort();
const failed = files.filter(file => {
    const run = spawnSync(process.execPath, [path.join(__dirname, file), ...(own[file] ?? [])], { cwd: root, encoding: 'utf8', timeout: 120000 });
    console.log(`${run.status === 0 ? 'ok  ' : 'FAIL'} ${file}`);
    if (run.status !== 0) console.log((run.stdout + run.stderr).trim().split('\n').slice(-25).join('\n'));
    return run.status !== 0;
});
console.log(`${files.length - failed.length} of ${files.length} source checks passed`);
process.exit(failed.length ? 1 : 0);
