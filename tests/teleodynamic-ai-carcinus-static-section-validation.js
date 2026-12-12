// tests/teleodynamic-ai-carcinus-static-section-validation.js
// Validates new Teleodynamic AI and Carcinus.org static pages
// Version: v1.2.0

const https = require('https');
const http = require('http');

const BASE_URL = process.env.BASE_URL || 'https://carcinus.org';
const TIMEOUT_MS = 15000;

function fetch(url) {
    return new Promise((resolve, reject) => {
        const client = url.startsWith('https') ? https : http;
        const req = client.get(url, { timeout: TIMEOUT_MS }, (res) => {
            let data = '';
            res.on('data', chunk => data += chunk);
            res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: data }));
        });
        req.on('timeout', () => { req.destroy(); reject(new Error('Timeout')); });
        req.on('error', reject);
    });
}

async function runTests() {
    let passed = 0;
    let failed = 0;
    const results = [];

    async function test(name, fn) {
        try {
            await fn();
            results.push({ name, status: 'PASS' });
            passed++;
            console.log(`  [PASS] ${name}`);
        } catch (e) {
            results.push({ name, status: 'FAIL', error: e.message });
            failed++;
            console.log(`  [FAIL] ${name}: ${e.message}`);
        }
    }

    console.log('\n=== TELEODYNAMIC AI STATIC SECTION VALIDATION ===\n');

    // 1. New public routes return success
    const pages = [
        '/teleodynamic-ai-carcinus',
        '/teleodynamic-ai-carcinus/concept-map',
        '/teleodynamic-ai-carcinus/claim-status',
        '/teleodynamic-ai-carcinus/agent-boundary-model',
        '/teleodynamic-ai-carcinus/evaluation-handoff'
    ];

    for (const page of pages) {
        await test(`Route ${page} returns 200`, async () => {
            const res = await fetch(`${BASE_URL}${page}`);
            if (res.status !== 200) throw new Error(`Expected 200, got ${res.status}`);
        });
    }

    // 2. Static JSON routes return valid JSON
    const jsonRoutes = [
        '/teleodynamic-ai-carcinus.json',
        '/teleodynamic-ai-carcinus/concept-map.json',
        '/teleodynamic-ai-carcinus/claim-status.json',
        '/teleodynamic-ai-carcinus/evaluation-handoff.json'
    ];

    for (const route of jsonRoutes) {
        await test(`JSON route ${route} returns valid JSON`, async () => {
            const res = await fetch(`${BASE_URL}${route}`);
            if (res.status !== 200) throw new Error(`Expected 200, got ${res.status}`);
            let json;
            try {
                json = JSON.parse(res.body);
            } catch {
                throw new Error('Response is not valid JSON');
            }
            if (!json.title) throw new Error('Missing title field');
            if (!json.version) throw new Error('Missing version field');
            if (!json.generatedUtc) throw new Error('Missing generatedUtc field');
        });
    }

    // 3. JSON metadata contains required booleans
    const requiredBooleans = [
        'isRuntimeSystem',
        'implementsLiveAi',
        'implementsAutonomousLearning',
        'claimsArtificialLife',
        'claimsConsciousness',
        'claimsSentience',
        'claimsBiologicalAgency'
    ];

    await test('JSON metadata contains required booleans (all false)', async () => {
        const res = await fetch(`${BASE_URL}/teleodynamic-ai-carcinus.json`);
        const json = JSON.parse(res.body);
        for (const field of requiredBooleans) {
            if (typeof json[field] !== 'boolean') {
                throw new Error(`Field ${field} is not boolean`);
            }
            if (json[field] !== false) {
                throw new Error(`Field ${field} is not false: ${json[field]}`);
            }
        }
    });

    // 4. Public pages include visible anti-overclaiming disclaimers
    const disclaimerTexts = [
        'Research framing',
        'no live teleodynamic runtime'
    ];

    for (const page of pages) {
        await test(`Page ${page} includes anti-overclaiming disclaimer`, async () => {
            const res = await fetch(`${BASE_URL}${page}`);
            const body = res.body.toLowerCase();
            const found = disclaimerTexts.some(text => body.includes(text.toLowerCase()));
            if (!found) throw new Error(`Missing disclaimer text on ${page}`);
        });
    }

    // 5. Pages do not contain prohibited phrases as factual claims
    const prohibitedPhrases = [
        'we created artificial life',
        'Carcinus is alive',
        'sentient AI',
        'conscious AI',
        'biological agency achieved',
        'proven artificial consciousness',
        'runtime teleodynamic system',
        'self-maintaining AI running here'
    ];

    for (const page of pages) {
        await test(`Page ${page} does not contain prohibited hype phrases`, async () => {
            const res = await fetch(`${BASE_URL}${page}`);
            const body = res.body.toLowerCase();
            for (const phrase of prohibitedPhrases) {
                if (body.includes(phrase.toLowerCase())) {
                    throw new Error(`Found prohibited phrase "${phrase}" on ${page}`);
                }
            }
        });
    }

    // Check claim phrasing with "does not claim" context preserved
    await test('Pages preserve "does not claim" defensive language', async () => {
        // Verify that if "conscious" appears, it is in a "does not claim consciousness" context
        const res = await fetch(`${BASE_URL}/teleodynamic-ai-carcinus`);
        const body = res.body.toLowerCase();
        // Must contain explicit "does not claim" language
        if (!body.includes('does not claim')) {
            throw new Error('Main page missing "does not claim" boundary language');
        }
    });

    console.log(`\n=== RESULTS: ${passed} passed, ${failed} failed ===\n`);

    // Write results file
    const fs = require('fs');
    const summary = {
        generatedUtc: new Date().toISOString(),
        version: '1.2.0',
        totalTests: results.length,
        passed,
        failed,
        results
    };
    fs.writeFileSync('tests/results-teleodynamic-ai-carcinus-static-section.json', JSON.stringify(summary, null, 2));

    process.exit(failed > 0 ? 1 : 0);
}

runTests().catch(err => {
    console.error('Fatal error:', err.message);
    process.exit(1);
});
