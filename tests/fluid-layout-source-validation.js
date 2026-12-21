// Offline asset check. Browser measurements and MVC tests are separate.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const web = path.resolve(__dirname, '../src/Carcinus.Web');
const read = file => fs.readFileSync(path.join(web, file), 'utf8');
const layout = read('Views/Shared/_Layout.cshtml');
const directory = read('Views/Home/PublicDirectory.cshtml');
for (const view of [layout, directory]) {
    for (const [, file] of view.matchAll(/(?:href|src)="~\/([^"]+\.(?:css|js|svg))"/g)) {
        assert.ok(fs.statSync(path.join(web, 'wwwroot', file)).size > 0, file);
    }
}
for (const name of ['layout', 'site', 'directory']) {
    const css = read('wwwroot/css/' + name + '.css');
    assert.doesNotMatch(css, /@@(?:media|keyframes)/);
    assert.doesNotMatch(css, /@import\s/);
    for (const [, file] of css.matchAll(/url\((\.\.\/assets\/[\w.-]+)\)/g)) {
        assert.ok(read('wwwroot/css/' + file).length);
    }
}
assert.match(read('wwwroot/css/directory.css'), /repeat\(auto-fill, minmax\(min\(100%,/);
assert.match(read('wwwroot/css/layout.css'), /prefers-reduced-motion/);
assert.doesNotMatch(read('wwwroot/js/profile-directory.js'), /\b(fetch|XMLHttpRequest|innerHTML|localStorage|sessionStorage)\b/);
console.log('[PASS] Shared and directory assets, responsive rules and local-only filtering');
