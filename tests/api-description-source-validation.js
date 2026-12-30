'use strict';
// openapi.json is written by hand and read by importers that know nothing else of the site. Its addresses, actions and release
// are compared with the running site by WholeSiteTests. This looks at what it says about access and about what was really tried.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const api = JSON.parse(fs.readFileSync(path.resolve(__dirname, '../src/Carcinus.Web/wwwroot/.well-known/openapi.json'), 'utf8'));
let count = 0; const check = (name, run) => { run(); count++; console.log('[PASS] ' + name); };

check('every address of a stored meeting names the key it needs, and no key goes into an address', () => {
    const list = '/api/v2/meetings', room = list + '/{meetingCode}', described = Object.entries(api.paths).filter(([p]) => p.startsWith(list));
    assert.ok(described.length > 5);
    for (const [url, verbs] of described) for (const [verb, op] of Object.entries(verbs)) {
        assert.ok(['get', 'post'].includes(verb), url);
        const needed = op.parameters.filter(p => p.in === 'header' && p.required).map(p => p.name);
        assert.deepEqual(needed, verb === 'get' && [list, room].includes(url) ? [] : ['X-Bot-Name', 'X-Site-Token'], url);
    }
    assert.equal(api.paths[list].post.requestBody.content['application/json'].schema.properties.isPublic.default, false);
    for (const [url, verbs] of Object.entries(api.paths)) for (const op of Object.values(verbs)) for (const p of op.parameters ?? [])
        if (p.in === 'query' || p.in === 'path') assert.doesNotMatch(p.name, /token|key$|password|secret|pass$/i, url);
});
check('what no one has tried with a real client is not called verified', () => {
    const page = api['x-carcinus-browser-interaction'];
    for (const [name, part] of Object.entries(page)) if ('runtimeVerified' in part) assert.equal(part.runtimeVerified, false, name);
    assert.deepEqual([page.siteTools.publicReadOnly, page.siteTools.remoteMcp, page.siteTools.maxConcurrentBrowserReads], [true, false, 3]);
    assert.deepEqual([page.evidenceDownload.method, page.evidenceDownload.operation], ['POST', 'download']);
});
check('every reference inside the description leads somewhere', () => {
    const find = ref => ref.slice(2).split('/').reduce((at, part) => at?.[part.replace(/~1/g, '/').replace(/~0/g, '~')], api);
    let refs = 0;
    JSON.stringify(api, (key, value) => { if (key === '$ref') { refs++; assert.ok(find(value), value); } return value; });
    assert.ok(refs > 10, refs + ' references');
});
console.log(`API description: ${count}/${count} passed`);
