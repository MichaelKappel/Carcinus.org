'use strict';
const fs = require('node:fs');
const assert = require('node:assert/strict');
const read = name => fs.readFileSync('src/Carcinus.Web/' + name, 'utf8');
const view = read('Views/ProfileAnswers/Index.cshtml');
const spec = JSON.parse(read('wwwroot/.well-known/openapi.json'))['x-public-answers'];
const client = read('wwwroot/js/profile-answers.js');
const server = read('Controllers/ProfileAnswersController.cs');
const shell = read('Views/Shared/_Layout.cshtml');
function check(label, fn) { fn(); console.log('[PASS] ' + label); }
check('answer guide discovery uses fixed public URLs', () => {
  assert.equal(spec.guide, '/agent-access/answers');
  assert.equal(spec.catalog, spec.guide + '.json');
  assert.equal(spec.agUi.endpoint, spec.guide + '/run');
  assert.ok(read('Views/Home/SiteMap.cshtml').includes(spec.catalog));
  assert.ok(shell.includes(spec.guide));
});
check('AG-UI input and copyable client example agree', () => {
  const sample = JSON.parse(view.split('Accept: text/event-stream')[1].split('</pre>')[0]);
  assert.equal(sample.protocolVersion, spec.agUi.protocolVersion);
  assert.deepEqual(sample.tools, []);
  assert.deepEqual(sample.context, []);
  assert.equal(sample.messages.length, 1);
  assert.equal(sample.messages[0].role, 'user');
  assert.equal(spec.agUi.readOnly, true);
  assert.equal(spec.agUi.toolExecution, false);
  assert.ok(server.includes('[RequestSizeLimit(' + spec.agUi.maxRequestBytes + ')]'));
});
check('answer UI is opt-in, isolated and text only', () => {
  assert.match(view, /id="answer-client"[^>]* hidden/);
  assert.match(client, /run\.addEventListener\("click"/);
  assert.ok(client.includes('credentials: "omit"') && client.includes('redirect: "error"'));
  assert.ok(client.includes('reader.cancel()') && client.includes('reader.releaseLock()'));
  assert.doesNotMatch(client + view, /innerHTML|registerTool|modelContext|localStorage|sessionStorage|agent-site-tools\.js/);
  assert.doesNotMatch(shell, /profile-answers\.js|agent-site-tools\.js/);
});
check('AG-UI and browser tool transports remain separate', () => {
  assert.equal(spec.agUi.method, 'POST');
  assert.equal(spec.agUi.responseMediaType, 'text/event-stream');
  assert.ok(client.includes(spec.agUi.endpoint));
  assert.doesNotMatch(read('wwwroot/js/agent-site-tools.js'), /answers\/run|TEXT_MESSAGE_START/);
  assert.doesNotMatch(server, /HttpClient|DbContext|WriteToken|InvokeTool|RegisterTool/);
});
