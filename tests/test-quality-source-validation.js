'use strict';
// A test that cannot fail is worse than none, because it is counted as protection.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const src = path.resolve(__dirname, '../src');
const walk = d => fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? /^(bin|obj)$/.test(e.name) ? [] : walk(path.join(d, e.name)) : path.join(d, e.name));
const files = fs.readdirSync(src).filter(n => /Tests$/.test(n)).flatMap(n => walk(path.join(src, n))).filter(f => f.endsWith('.cs'));

// Ends of strings, characters and comments, so braces inside them are not counted.
function skip(s, i) {
    if (s.startsWith('//', i)) { const n = s.indexOf('\n', i); return n < 0 ? s.length : n; }
    if (s.startsWith('/*', i)) return s.indexOf('*/', i) + 2;
    const raw = /^\$*("{3,})/.exec(s.slice(i, i + 12));
    if (raw) return s.indexOf(raw[1], i + raw[0].length) + raw[1].length;
    if (/^(\$?@|@\$)"/.test(s.slice(i, i + 3))) { i = s.indexOf('"', i) + 1; while (s[i] !== '"' || s[i + 1] === '"') i += s[i] === '"' ? 2 : 1; return i + 1; }
    if (s[i] === '"' || s[i] === "'") { const q = s[i++]; while (s[i] !== q) i += s[i] === '\\' ? 2 : 1; return i + 1; }
    return i;
}
function body(s, i) {
    let depth = 0, start = -1;
    for (; i < s.length; i++) {
        const next = skip(s, i);
        if (next > i) { i = next - 1; continue; }
        if (start < 0 && depth === 0 && s.startsWith('=>', i)) { start = i; continue; }
        if ('([{'.includes(s[i])) { if (s[i] === '{' && depth === 0 && start < 0) start = i; depth++; }
        else if (')]}'.includes(s[i])) { depth--; if (depth === 0 && s[i] === '}' && s[start] === '{') return s.slice(start, i + 1); }
        else if (s[i] === ';' && depth === 0 && start >= 0) return s.slice(start, i + 1);
    }
    throw new Error('Unbalanced source');
}
const problems = [], seen = new Map(); let count = 0;
for (const file of files) {
    const text = fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
    for (const m of text.matchAll(/\[(?:\w*Fact|\w*Theory)\b(?!Attribute)[^\]\n]*\](?:\s*\[[^\n]*\])*\s*(?:public|internal)\s[^{;(=]*?\b(?:void|Task)\s+(\w+)\s*(?=\()/g)) {
        count++;
        const code = body(text, m.index + m[0].length), where = `${path.relative(src, file)}: ${m[1]}`;
        if (!/\bAssert\.|\.Should\(|\.(DidNot)?Receive\w*\(|\bCheck\w*\(|\bSubmit\(|\bThrows\w*[<(]/.test(code)) problems.push(where + ' checks nothing');
        if (/^\W*typeof\([\w.<>]+\)\.Should\(\)\.NotBeNull\(\);?\W*$/.test(code)) problems.push(where + ' only checks that a type exists');
        // The same text is a copy only when the fields it uses are declared the same way.
        const fields = [...new Set(code.match(/(?<![\w.])_\w+/g) ?? [])].sort().map(n => (text.match(new RegExp(`(?:private|readonly|static)[^;\\n]*\\b${n}\\b[^;\\n]*`))?.[0] ?? '?').replace(/\s+|private|readonly|static|Carcinus(\.\w+)*\./g, ''));
        const inline = m[0].match(/InlineData\([^\n]*\)/g) ?? [], local = [...code.matchAll(/(?<![\w.])([A-Z]\w+)\(/g)].some(x => new RegExp(`private[^;\\n]*\\b${x[1]}\\(`).test(text)) ? file : '';
        // The same words can name a different class in each host, so imports count too.
        const hosts = [...text.matchAll(/^\s*using ((?:\w+ = )?Carcinus\.(?:Web|SiteFactory|Cli|McpServer)[\w.]*);/gm)].map(x => x[1]).sort();
        const key = JSON.stringify([code.replace(/\s+/g, ''), fields, inline, local, /Controller|new \w+Service|Generator|Filter|Middleware/.test(code) ? hosts : []]);
        if (seen.has(key)) problems.push(`${where} is a copy of ${seen.get(key)}`); else seen.set(key, where);
    }
}
if (problems.length) console.log(problems.join('\n'));
assert.equal(problems.length, 0, problems.length + ' tests cannot detect a fault of their own');
assert.ok(count > 1000, `Only ${count} tests were found`);
console.log(`[PASS] ${count} test methods each check something and none is a copy`);
