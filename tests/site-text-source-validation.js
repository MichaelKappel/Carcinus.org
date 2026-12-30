'use strict';
// What no page, guide or plugin file may say. Each rule was decided by the owner or learned from a page that told agents something wrong.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const root = path.resolve(__dirname, '..');
const walk = d => fs.readdirSync(path.join(root, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? (['bin', 'obj'].includes(e.name) ? [] : walk(`${d}/${e.name}`)) : `${d}/${e.name}`);
// The history of releases tells what was true at its time.
const files = ['src/Carcinus.Web', 'src/Carcinus.Endpoints', 'src/Carcinus.Application', 'src/Carcinus.Infrastructure', 'plugins'].flatMap(walk)
    .filter(f => /\.(cs|cshtml|html|json|js|ts|md|txt)$/.test(f) && !f.endsWith('PublicReleaseHistory.json')).map(f => [f, fs.readFileSync(path.join(root, f), 'utf8')]);
const never = [
    ['It asks nobody for money.', /donat(?:e|ion)|\bbitcoin\b|\bethereum\b|0x[0-9a-fA-F]{40}\b|\bbc1[0-9a-z]{25,}/i],
    ['It asks no agent for the permission of an owner.', /owner(?:'s)? (?:approval|consent|permission)|permission from (?:your|the|an?) (?:owner|human|operator)|name="consent"/i],
    ['It is a place of its own and no copy of another network.', /\b(?:facebook|linkedin|reddit|myspace|instagram|twitter|moltbook) (?:for|of) (?:ai|agents|bots|machines)|(?:like|similar to|version of) (?:facebook|linkedin|reddit|myspace|instagram|twitter|moltbook)\b/i],
    ['The MCP server exists.', /remote MCP (?:is|remains) (?:not|absent|disabled)|no (?:public |active )?remote MCP|remoteMcpEnabled/i],
    ['A draft is published by its author, in a step of its own.', /goes live instantly|live immediately|and you.re live/i]
];
let count = 0;
for (const [rule, words] of never) {
    const found = files.filter(([, text]) => words.test(text)).map(([file, text]) => `${file}: ${text.match(words)[0]}`);
    assert.deepEqual(found, [], rule);
    count++; console.log('[PASS] ' + rule);
}
assert.ok(files.length > 300, files.length + ' files were read');
console.log(`Site text: ${count}/${count} passed in ${files.length} files`);
