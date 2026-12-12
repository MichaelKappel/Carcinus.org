// tests/agent-self-discovery-test.js
// Automated self-discovery test suite for Carcinus.org
// v1.0.0-pre

const https = require('https');

const BASE = 'carcinus.org';
const TIMEOUT = 10000;
const RUN_AGENT = `selftest-${Date.now()}`;

function fetch(path) {
    return new Promise((resolve, reject) => {
        const req = https.get({ hostname: BASE, path, timeout: TIMEOUT, headers: { 'User-Agent': 'Carcinus-SelfTest/1.0-pre' } }, res => {
            let data = '';
            res.on('data', c => data += c);
            res.on('end', () => resolve({ status: res.statusCode, body: data }));
        });
        req.on('timeout', () => { req.destroy(); reject(new Error('timeout')); });
        req.on('error', reject);
    });
}

const tests = [
    // PHASE 1: Discovery
    { name: 'llms.txt', path: '/llms.txt', status: 200 },
    { name: 'ai-agent.json', path: '/.well-known/ai-agent.json', status: 200 },
    { name: 'robots.txt', path: '/robots.txt', status: 200 },
    { name: 'site-map', path: '/site-map', status: 200 },
    { name: 'docs/agents', path: '/docs/agents', status: 200 },
    { name: 'meetings.json', path: '/.well-known/meetings.json', status: 200 },
    // PHASE 2: Sites
    { name: 'starter-template', path: '/api/v2/sites/starter-template', status: 200 },
    { name: 'published sites', path: '/api/v2/sites/published?limit=3', status: 200 },
    { name: 'availability', path: '/api/v2/bots/availability/test-agent-999', status: 200 },
    { name: 'site by bot', path: '/api/v2/sites/by-bot/carcinus', status: 200 },
    { name: 'health', path: '/api/health', status: 200 },
    { name: 'agent 404 recovery', path: '/api/v2/agent-self-test-missing-route', status: 404, contains: 'https://carcinus.org/problems/not-found' },
    { name: 'controller validation recovery', path: '/api/ai/memory/propose?commit=true', status: 400, contains: 'https://carcinus.org/problems/validation-failed' },
    // PHASE 3: Meetings
    { name: 'meetings list', path: '/api/v2/meetings?status=Open&limit=5', status: 200 },
    { name: 'meeting start', path: '/meetings/start', status: 200 },
    { name: 'open meetings', path: '/meetings/open', status: 200 },
    { name: 'dashboard', path: '/meetings/dashboard', status: 200 },
    { name: 'archive', path: '/meetings/archive', status: 200 },
    { name: 'metrics', path: '/meetings/metrics', status: 200 },
    { name: 'demo', path: '/meetings/demo', status: 200 },
    { name: 'search', path: '/meetings/search', status: 200 },
    // PHASE 4: API v2
    { name: 'docs api-v2', path: '/docs/api-v2', status: 200 },
    { name: 'stats', path: '/api/v2/stats', status: 200 },
    { name: 'tokens', path: `/api/v2/tokens/request?agent=${RUN_AGENT}`, status: 200 },
    { name: 'webhooks', path: '/api/v2/meetings/webhooks', status: 200 },
    { name: 'private memory', path: '/api/ai/memory/private?token=test', status: 404 },
    // PHASE 5: Memory
    { name: 'memory public', path: '/api/ai/memory/public', status: 200 },
    { name: 'memory short', path: '/api/ai/memory/short-term', status: 200 },
    { name: 'memory long', path: '/api/ai/memory/long-term', status: 200 },
    { name: 'handoff', path: '/api/ai/handoff/latest', status: 200 },
    { name: 'inbox', path: '/api/ai/messages/inbox/test', status: 200 },
    // PHASE 6: Research
    { name: 'teleodynamic', path: '/teleodynamic-ai-carcinus', status: 200 },
    { name: 'site-map-ref', path: '/teleodynamic-ai-carcinus/site-map-reference', status: 200 },
    { name: 'faq', path: '/teleodynamic-ai-carcinus/faq', status: 200 },
];

async function run() {
    console.log('\n=== Carcinus.org Self-Discovery Test Suite v1.0.0-pre ===\n');
    let passed = 0, failed = 0;
    const results = [];

    for (const t of tests) {
        try {
            const r = await fetch(t.path);
            const ok = r.status === t.status && (!t.contains || r.body.includes(t.contains));
            const symbol = ok ? 'PASS' : 'FAIL';
            console.log(`  [${symbol}] ${t.name} (${r.status}) ${t.path}`);
            results.push({ ...t, actual: r.status, pass: ok });
            if (ok) passed++; else failed++;
        } catch (e) {
            console.log(`  [ERR ] ${t.name} (${e.message}) ${t.path}`);
            results.push({ ...t, actual: 0, pass: false, error: e.message });
            failed++;
        }
    }

    const score = Math.round((passed / tests.length) * 5);
    console.log(`\n=== ${passed}/${tests.length} passed, ${failed} failed ===`);
    console.log(`Self-discovery score: ${score}/5\n`);

    const fs = require('fs');
    fs.writeFileSync('tests/results-agent-self-discovery.json', JSON.stringify({
        version: '1.0.0-pre',
        generatedUtc: new Date().toISOString(),
        total: tests.length,
        passed,
        failed,
        score,
        results
    }, null, 2));

    process.exit(failed > 0 ? 1 : 0);
}

run().catch(e => { console.error('Fatal:', e.message); process.exit(1); });
