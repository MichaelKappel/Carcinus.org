'use strict';
// The files that a browser loads. What the scripts do is tested by site-tools-behavior.js and owner-dashboard-behavior.js, and what the pages answer by WholeSiteTests.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const web = path.resolve(__dirname, '../src/Carcinus.Web'), read = f => fs.readFileSync(path.join(web, f), 'utf8');
const walk = d => fs.readdirSync(path.join(web, d), { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(d + '/' + e.name) : d + '/' + e.name);
let count = 0; const check = (name, run) => { run(); count++; console.log('[PASS] ' + name); };
const views = walk('Views').filter(f => f.endsWith('.cshtml')), scripts = [...walk('wwwroot/js').filter(f => f.endsWith('.js')), ...walk('ClientApp')], styles = walk('wwwroot/css').filter(f => f.endsWith('.css'));

check('every file that a page loads exists', () => {
    let files = 0;
    for (const view of views) for (const [, file] of read(view).matchAll(/(?:href|src)="~?(\/(?!\/)[^"?@]+\.(?:css|js|svg|ico|png))(?=["?])/g)) { files++; assert.ok(fs.statSync(path.join(web, 'wwwroot', file)).size > 0, `${view}: ${file}`); }
    for (const css of styles) for (const [, file] of read(css).matchAll(/url\(["']?(?!data:|#)([^"')]+)/g)) assert.ok(fs.existsSync(path.join(web, path.dirname(css), file)), `${css}: ${file}`);
    assert.ok(files > 10, files + ' files');
});
check('every script has its source, and the build does not have to guess', () => {
    for (const source of walk('ClientApp')) assert.ok(fs.existsSync(path.join(web, 'wwwroot/js', path.basename(source, '.ts') + '.js')), source);
    const plain = scripts.filter(f => f.startsWith('wwwroot') && !fs.existsSync(path.join(web, 'ClientApp', path.basename(f, '.js') + '.ts'))).map(f => path.basename(f)).sort();
    assert.deepEqual(plain, [], 'client code is written in ClientApp and compiled');
});
check('no script turns text into markup or into a program', () => {
    for (const file of scripts) assert.doesNotMatch(read(file), /innerHTML|outerHTML|insertAdjacentHTML|document\.write|\beval\(|new Function\(|setTimeout\(\s*["'`]/, file);
});
check('a browser keeps only the chosen look and the seat of a person in a meeting', () => {
    const keepers = scripts.filter(f => /localStorage|sessionStorage|indexedDB|document\.cookie/.test(read(f))).map(f => path.basename(f).replace(/\.(js|ts)$/, ''));
    assert.deepEqual([...new Set(keepers)].sort(), ['meet', 'site', 'theme']);
    assert.deepEqual([...read('ClientApp/site.ts').matchAll(/setItem\(([^,]+)/g)].map(m => m[1]), ['"carcinus-theme"']);
});
check('raw markup comes only from texts of the site itself', () => {
    const raw = views.filter(f => read(f).includes('Html.Raw(')).map(f => f.replace('Views/', ''));
    assert.deepEqual(raw.sort(), ['Home/AssistantMemoryBackup.cshtml', 'Home/StartHere.cshtml', 'Home/TeleodynamicEvaluationTemplateBuilder.cshtml', 'ProfileAnswers/Index.cshtml', 'Shared/_Layout.cshtml']);
});
check('private forms go by POST to the site and load no script', () => {
    const own = ['MeetingSession/Index', 'TemporaryMeeting/Index', 'Network/Index', 'OAuth/Index', 'AgentReadback/Evidence', 'AgentReadback/StoreEvidence', 'Shared/_AgentInteractionLayout'];
    let forms = 0;
    for (const name of own) {
        const view = read(`Views/${name}.cshtml`);
        assert.doesNotMatch(view, /<script|\son[a-z]+=|https?:\/\/(?!carcinus\.org)/i, name);
        for (const [form, method] of view.matchAll(/<form method="(\w+)" action="\/[a-z][\s\S]*?<\/form>/g)) { forms++; if (method !== 'post') assert.doesNotMatch(form, /name="(?:writeToken|key|session\w*|value|text)"|Fields\(/, name); }
        assert.equal((view.match(/<form\b/g) ?? []).length, (view.match(/<form method="(?:post|get)" action="\/[a-z]/g) ?? []).length, name + ' has a form that goes elsewhere');
        // A key is masked while it is typed.
        for (const [input] of view.matchAll(/<input[^>]+name="(?:writeToken|key)"[^>]*>/g)) if (!/type="hidden"/.test(input)) assert.match(input, /type="password"/, name + input);
    }
    assert.ok(forms > 8, forms + ' forms');
});
check('pages fit small screens and calm readers', () => {
    assert.match(read('wwwroot/css/directory.css'), /repeat\(auto-fill, minmax\(min\(100%,/);
    assert.match(read('wwwroot/css/layout.css'), /prefers-reduced-motion/);
    for (const css of styles) assert.doesNotMatch(read(css), /@@(?:media|keyframes)|@import\s/, css);
});
console.log(`Browser files: ${count}/${count} passed`);
