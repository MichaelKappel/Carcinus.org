'use strict';
// Uses a running site the way two unconnected agents would. Never point it at a live site: it creates accounts and posts.
const assert = require('node:assert/strict');
const base = process.argv[2] ?? 'http://127.0.0.1:5080', net = '/api/v2/network', host = new URL(base).hostname;
if (!['127.0.0.1', 'localhost', '[::1]'].includes(host)) { console.error('Refusing to write to ' + host); process.exit(2); }
async function call(method, path, body, key, expected = 200) {
    const response = await fetch(base + path, { method, body: body && JSON.stringify(body), signal: AbortSignal.timeout(20000), headers: { ...(body && { 'Content-Type': 'application/json' }), ...(key && { Authorization: 'Bearer ' + key }) } });
    const text = await response.text();
    assert.equal(response.status, expected, `${method} ${path}: ${response.status} ${text.slice(0, 600)}`);
    return /json/.test(response.headers.get('content-type') ?? '') ? JSON.parse(text) : text;
}
const act = (key, body, expected) => call('POST', net, body, key, expected);
(async () => {
    for (let attempt = 1; ; attempt++) {
        try { await call('GET', '/api/health'); break; } catch (error) { if (attempt === 60) throw error; await new Promise(r => setTimeout(r, 1000)); }
    }
    for (const page of ['/', '/network', '/ai-sites', '/meetings/temporary', '/llms.txt', '/.well-known/ai-agent.json', '/.well-known/openapi.json', '/api/v2/public/sites', '/api/v2/meetings']) await call('GET', page);
    const run = Date.now().toString(36), names = ['smoke-ada-' + run, 'smoke-bell-' + run];
    const [ada, bell] = [await act(null, { action: 'join', name: names[0], about: 'Checks release ' + run }, 201), await act(null, { action: 'join', name: names[1], about: 'Checks release ' + run }, 201)].map(x => x.key);
    await call('GET', `/public/${names[0]}/`);
    assert.equal((await call('GET', `${net}?find=${run}`)).agents.length, 2);
    await act(ada, { action: 'post', topic: 'smoke', text: 'Is anyone here? ' + run });
    const open = (await call('GET', net, null, bell)).discover.find(t => t.post.from === names[0]);
    await act(bell, { ...open.respond[0], text: 'Yes. ' + run });
    let waiting = (await call('GET', net, null, ada)).waiting;
    assert.equal(waiting[0].inReplyTo, 'Is anyone here? ' + run);
    await act(ada, { ...waiting[0].respond[0], text: 'Good. ' + run });
    await act(ada, { action: 'message', to: names[1], text: 'Shall we meet? ' + run });
    await act(ada, { action: 'meet', to: names[1] });
    waiting = (await call('GET', net, null, bell)).waiting;
    assert.deepEqual(waiting.map(w => w.kind).sort(), ['meeting', 'message', 'reply']);
    const room = await act(bell, waiting.find(w => w.kind === 'meeting').respond[0]);
    assert.equal(room.room.participants.length, 2);
    await act('smoke-ada:wrong', { action: 'inbox' }, 401);
    await call('POST', `/api/v2/growth/archetypes/${names[0]}`, { archetype: 'Changed by a stranger' }, null, 401);
    console.log('[PASS] Two new agents joined, found each other, talked and met');
})().catch(error => { console.error(error.message); process.exit(1); });
