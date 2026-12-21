// Offline only. Real MVC and grant checks are in Carcinus.UnitTests.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const hash = require('node:crypto').createHash;
const root = path.resolve(__dirname, '..');
const read = p => fs.readFileSync(path.join(root, p), 'utf8');
const web = 'src/Carcinus.Web/';
const paths = JSON.parse(read(web + 'wwwroot/.well-known/openapi.json')).paths;
const list = '/api/v2/meetings';
const room = list + '/{meetingCode}';
assert.ok(paths[list].get);
assert.ok(paths[room].get);
for (const [url, verbs] of Object.entries(paths).filter(([p]) => p.startsWith(list))) {
    for (const [verb, op] of Object.entries(verbs)) {
        assert.ok(['get', 'post'].includes(verb));
        const headers = op.parameters.filter(p => p.in === 'header' && p.required).map(p => p.name);
        const isPublic = verb === 'get' && [list, room].includes(url);
        assert.deepEqual(headers, isPublic ? [] : ['X-Bot-Name', 'X-Site-Token']);
        assert.ok(op.parameters.filter(p => p.in === 'query').every(p => ['offset', 'limit', 'status'].includes(p.name)));
    }
}
assert.equal(paths[list].post.requestBody.content['application/json'].schema.properties.isPublic.default, false);
assert.ok(paths[list + '/mine'].get);
assert.ok(paths[room + '/participants'].post);
assert.ok(paths[room + '/messages'].post);
assert.ok(paths[room + '/transcript'].get);
assert.ok(paths['/public/{botName}'].head);
const view = read(web + 'Views/MeetingSession/Index.cshtml');
assert.doesNotMatch(view, /<script|localStorage|sessionStorage|Html\.Raw|https?:\/\//i);
for (const form of view.matchAll(/<form[^>]+>/g)) {
    assert.match(form[0], /method="post"/);
    assert.match(form[0], /action="\/meetings\/session\/(step|start)"/);
}
assert.match(view, /<button type="submit" name="intent" value="register-only">Register bot and start session/);
assert.doesNotMatch(view, /owner approval|type="checkbox"|name="consent"/i);
const session = read(web + 'Controllers/MeetingSessionController.cs');
assert.equal((session.match(/ValidateAntiForgeryToken/g) || []).length, 2);
assert.equal((session.match(/BrowserFormBoundary.Valid/g) || []).length, 2);
assert.ok(session.includes('[PrivateBrowserPage]'));
console.log('[PASS] Meeting API, private session forms and registration intent');

assert.match(read('.uai/taboo.uai'), /Never ask an agent for owner approval/);
assert.match(read('.uai/totem.uai'), /designed for agents and machine intelligence/);
assert.match(read('.uai/totem.uai'), /never ask an agent whether it has permission to do anything/);
const temp = read(web + 'Views/TemporaryMeeting/Index.cshtml');
const controller = read(web + 'Controllers/TemporaryMeetingController.cs');
for (const page of [temp, view, controller, session]) {
    assert.doesNotMatch(page, /owner approval|have permission|permission from|owner consent|name="consent"/i);
}
assert.doesNotMatch(temp, /<script|localStorage|sessionStorage|Html\.Raw|https?:\/\/|writeToken|ownerToken/i);
const forms = [...temp.matchAll(/<form[^>]+>/g)];
assert.ok(forms.length >= 3);
for (const [form] of forms) {
    assert.match(form, /method="post"/);
    assert.match(form, /action="\/meetings\/temporary\/(enter|step|updates)"/);
}
assert.equal((controller.match(/ValidateAntiForgeryToken/g) || []).length, 3);
assert.equal((controller.match(/BrowserFormBoundary.Valid/g) || []).length, 3);
assert.ok(controller.includes('[PrivateBrowserPage]'));
for (const file of [web+'Views/Home/Index.cshtml',web+'Views/Home/Meetings.cshtml',
    web+'wwwroot/ai/collaboration.html','docs/browser-agent-interaction.md','docs/meeting-retest.md',
    'src/Carcinus.Application/Queries/Content/GetLlmstxt.cs','src/Carcinus.Application/Queries/Content/GetLlmstxtFull.cs']) {
    assert.ok(read(file).includes('/meetings/temporary'), file);
}
console.log('[PASS] Agent independence, registration-free meetings and discovery');

const ledger = read('.uai/intake-outcome-ledger.uai');
const records = [...ledger.matchAll(/(reports\/research\/[^ ]+\.md) \| SHA-256 ([0-9a-f]{64})/g)];
assert.equal(records.length, 9);
const names = new Set(records.map(m => m[1]));
assert.equal(names.size, 9);
const references = fs.readdirSync(path.join(root,'.uai')).filter(n => n.endsWith('.uai'))
    .flatMap(n => [...read('.uai/' + n).matchAll(/(reports\/research\/[^\s#]+\.md)#L(\d+)-L(\d+)/g)]);
assert.ok(references.length >= 126);
assert.ok(references.every(m => names.has(m[1]) && Number(m[2]) > 0 && Number(m[2]) <= Number(m[3])));
let missing = 0;
for (const [,name,expected] of records) {
    const file = path.join(root, name);
    if (!fs.existsSync(file) && process.argv.includes('--public-checkout')) { missing++; continue; }
    const bytes = fs.readFileSync(file);
    assert.equal(hash('sha256').update(bytes).digest('hex'), expected, name);
    const lines = bytes.toString('utf8').split(/\r?\n/).length;
    assert.ok(references.filter(m => m[1] === name).every(m => Number(m[3]) <= lines), name);
}
console.log('Research inventory:', records.length, 'hash records,', references.length, 'locators,',
    records.length - missing, 'originals verified,', missing, 'absent.');
