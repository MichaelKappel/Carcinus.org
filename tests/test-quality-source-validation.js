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
// What is left of a test after its own objects, its literals and its assertions. If no work of the program remains, no fault of the program can fail it.
function empty(code) {
    if (code.includes('// A default that callers rely on')) return null;
    let c = code.replace(/^=>|^\{|\}$/g, '').replace(/"""[\s\S]*?"""/g, '""').replace(/\$?@?"(?:\\.|[^"\\\n])*"/g, '""').replace(/\/\/[^\n]*/g, '');
    const fakes = [...c.matchAll(/(?:var|I\w+(?:<[\w<>, ]+>)?)\s+(\w+)\s*=\s*Substitute\.For</g)].map(m => m[1]);
    // Calls that do something: a method of anything but an assertion, a fake or the test's own plumbing.
    const work = [...c.matchAll(/(?<![\w.])(?:new\s+)?([A-Za-z_][\w.]*?)(?:<[\w<>,. ?]+>)?\s*(\.\s*\w+)?(?:<[\w<>,. ?]+>)?\(/g)]
        .map(m => (m[0].startsWith('new') ? 'new ' : '') + m[1] + (m[2] ?? '').replace(/\s/g, ''))
        .filter(n => !n.startsWith('new ') && !/^(var|if|for|foreach|while|using|return|await|nameof|typeof|default|Assert\.|Substitute\.|Arg\.|Guid\.|DateTime|TimeSpan\.|string\.|Enumerable\.|Task\.|Array\.)/.test(n))
        .filter(n => !fakes.includes(n.split('.')[0])).filter(n => !/\.(Should|Add|ToString|ToList|ToArray|First|Single|Count|Any|All|Contains|Be|And|GetType|Equals|GetHashCode)$|\.(Should)\b/.test(n) || /^_/.test(n));
    if (work.length || /\bnew [\w.]*(Handler|Service|Controller|Middleware|Repository|Validator|Behavior|Filter|Generator|Store|Client|Settings|Name|Email|Provider|Manager)\w*[(\s{]/.test(c) && !/^\W*(?:var \w+\s*=\s*)?new [\w.]+\((?:[^()]|\([^()]*\))*\);?\s*(?:\w+)?\.Should\(\)\.NotBeNull\(\);?\W*$/.test(c)) return null;
    if (/(?<![\w.])_\w+/.test(c)) return null;
    // Work reached through a new object or a type, and a default that is more than nothing.
    if ([...c.matchAll(/[)}\]>]\s*\.\s*(\w+)(?:<[\w<>, ]+>)?\(/g)].some(m => !/^(Should|Be|NotBe|Contain|NotContain|Have|NotHave|Not|Match|Start|End|Throw|Only|Satisfy|Return|Receive|DidNotReceive|Add|To(String|List|Array)|Single|First|Select|Where|Repeat)/.test(m[1]))) return null;
    if ([...c.matchAll(/(?<![\w.])((?:[A-Z]\w+\.)+)([A-Z]\w+)(?!\w*\()/g)].some(m => !/(^|\.)(ErrorCodes|DateTime|DateTimeOffset|Guid|TimeSpan|String|Array|CancellationToken|Task|Times|Exactly|HttpStatusCode|Substitute|Arg)\.$/.test(m[1]))) return null;
    if (/new(?: \w+)?\(\)/.test(c) && /\.BeTrue\(\)|\.Be\((?!default|null|false|0\)|""|Guid\.Empty|string\.Empty)[^)]+\)|NotBeNullOrEmpty|BeEquivalentTo/.test(c) && !/\{\s*\w+\s*=/.test(c)) return null;
    return fakes.length ? 'only asks its own substitutes' : 'only reads back what it wrote';
}
const problems = [], seen = new Map(); let count = 0;
for (const file of files) {
    const text = fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
    for (const m of text.matchAll(/\[(?:\w*Fact|\w*Theory)\b(?!Attribute)[^\]\n]*\](?:\s*\[[^\n]*\])*\s*(?:public|internal)\s[^{;(=]*?\b(?:void|Task)\s+(\w+)\s*(?=\()/g)) {
        count++;
        const code = body(text, m.index + m[0].length), where = `${path.relative(src, file)}: ${m[1]}`;
        if (!/\bAssert\.|\.Should\(|\.(DidNot)?Receive\w*\(|\bCheck\w*\(|\bSubmit\(|\bThrows\w*[<(]/.test(code)) problems.push(where + ' checks nothing');
        if (/^\W*typeof\([\w.<>]+\)\.Should\(\)\.NotBeNull\(\);?\W*$/.test(code)) problems.push(where + ' only checks that a type exists');
        const why = empty(code);
        if (why) problems.push(where + ' ' + why);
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
assert.ok(count > 600, `Only ${count} tests were found`);
console.log(`[PASS] ${count} test methods each check something and none is a copy`);
