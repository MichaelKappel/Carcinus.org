'use strict';
// Runs every check that needs no build. They look at files that no compiler reads: the plugin, the project memory, scripts, texts and the API description.
// What the program does is tested by the .NET projects. The release arguments come from the command recorded in README.md.
const { spawnSync } = require('node:child_process'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..');
const release = fs.readFileSync(path.join(root, 'README.md'), 'utf8').match(/--previous-version=\S+ --archive-name=[^\s`]+/)[0].split(' ');
const own = { 'uai-teleodynamic-ai-carcinus-memory-validation.js': ['--public-checkout', ...release] };
const files = fs.readdirSync(__dirname).filter(f => /(validation|behavior)\.js$/.test(f)).sort();
const failed = files.filter(file => {
    const run = spawnSync(process.execPath, [path.join(__dirname, file), ...(own[file] ?? [])], { cwd: root, encoding: 'utf8', timeout: 120000 });
    console.log(`${run.status === 0 ? 'ok  ' : 'FAIL'} ${file}`);
    if (run.status !== 0) console.log((run.stdout + run.stderr).trim().split('\n').slice(-25).join('\n'));
    return run.status !== 0;
});
console.log(`${files.length - failed.length} of ${files.length} source checks passed`);
process.exit(failed.length ? 1 : 0);
