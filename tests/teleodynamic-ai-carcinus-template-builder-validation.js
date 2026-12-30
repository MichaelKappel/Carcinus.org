// tests/teleodynamic-ai-carcinus-template-builder-validation.js
// Validates the Evaluation Packet Template Builder page
// Version: v1.3.0

const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..');
const VIEW_PATH = path.join(ROOT, 'src/Carcinus.Web/Views/Home/TeleodynamicEvaluationTemplateBuilder.cshtml');
const JSON_PATH = path.join(ROOT, 'src/Carcinus.Web/wwwroot/teleodynamic-ai-carcinus/evaluation-template-builder.json');

let passed = 0;
let failed = 0;

function test(name, fn) {
    try {
        fn();
        passed++;
        console.log('  [PASS] ' + name);
    } catch (e) {
        failed++;
        console.log('  [FAIL] ' + name + ': ' + e.message);
    }
}

console.log('\n=== TEMPLATE BUILDER VALIDATION ===\n');

// 1. View file exists
test('View file exists', function() {
    if (!fs.existsSync(VIEW_PATH)) throw new Error('View file not found: ' + VIEW_PATH);
});

// The page, its script and the samples that the server writes into it.
const WEB = path.join(ROOT, 'src/Carcinus.Web');
const PARTS = [VIEW_PATH, path.join(WEB, 'ClientApp/research.ts'), path.join(WEB, 'ClientApp/research-template-builder.ts'),
    ...['a', 'b', 'c'].map(x => path.join(WEB, `wwwroot/teleodynamic-ai-carcinus/evidence-bundles/evidence-bundle-agent-${x}.json`))];
const content = PARTS.map(file => fs.readFileSync(file, 'utf-8')).join('\n');
const contentLower = content.toLowerCase();

// 2. JSON metadata file exists and validates
test('JSON metadata file exists', function() {
    if (!fs.existsSync(JSON_PATH)) throw new Error('JSON file not found: ' + JSON_PATH);
});

test('JSON metadata is valid', function() {
    var json = JSON.parse(fs.readFileSync(JSON_PATH, 'utf-8'));
    if (json.version !== '1.3.0') throw new Error('Version is ' + json.version + ', expected 1.3.0');
    if (json.isRuntimeSystem !== false) throw new Error('isRuntimeSystem should be false');
    if (!json.isStaticTemplateBuilder) throw new Error('Missing isStaticTemplateBuilder');
    if (!json.usesSampleDataOnly) throw new Error('Missing usesSampleDataOnly');
    if (!Array.isArray(json.sampleDataProfiles) || json.sampleDataProfiles.length !== 3)
        throw new Error('Expected 3 sampleDataProfiles, got ' + (json.sampleDataProfiles ? json.sampleDataProfiles.length : 0));
    if (!Array.isArray(json.exportFormats) || json.exportFormats.length !== 3)
        throw new Error('Expected 3 exportFormats');
});

// 3. Disclaimer present
test('Page includes "hardcoded sample data only" disclaimer', function() {
    if (!contentLower.includes('hardcoded sample data only'))
        throw new Error('Missing disclaimer text');
});

test('Page includes "no live evaluation runtime" disclaimer', function() {
    if (!contentLower.includes('no live evaluation runtime') && !contentLower.includes('static template builder only'))
        throw new Error('Missing runtime disclaimer badge');
});

// 4. No prohibited phrases
var prohibited = [
    'we created artificial life', 'carcinus is alive', 'sentient ai', 'conscious ai',
    'biological agency achieved', 'proven artificial consciousness', 'runtime teleodynamic system',
    'self-maintaining ai running here', 'living ai', 'self-aware system', 'solved intelligence'
];
prohibited.forEach(function(phrase) {
    test('No prohibited phrase: "' + phrase + '"', function() {
        if (contentLower.includes(phrase))
            throw new Error('Found prohibited phrase: ' + phrase);
    });
});

// 5. No file upload inputs
test('No file upload inputs', function() {
    if (content.match(/type=["']file["']/i) || contentLower.includes('enctype="multipart'))
        throw new Error('Found file upload element');
});

// 6. No eval() or Function() calls
test('No eval() calls', function() {
    if (content.match(/\beval\s*\(/))
        throw new Error('Found eval() call');
});

test('No Function() constructor calls', function() {
    if (content.match(/\bnew\s+Function\s*\(/i))
        throw new Error('Found Function() constructor');
});

// 7. Uses Blob + URL.createObjectURL for downloads (not server round-trip)
test('Uses createObjectURL for downloads', function() {
    if (!content.includes('createObjectURL'))
        throw new Error('Missing createObjectURL for client-side downloads');
});

// 8. Has 3 sample profiles
test('Contains Sample Agent A data', function() {
    if (!contentLower.includes('sample-agent-a'))
        throw new Error('Missing Sample Agent A profile');
});
test('Contains Sample Agent B data', function() {
    if (!contentLower.includes('sample-agent-b'))
        throw new Error('Missing Sample Agent B profile');
});
test('Contains Sample Agent C data', function() {
    if (!contentLower.includes('sample-agent-c'))
        throw new Error('Missing Sample Agent C profile');
});

// 9. Has 3 download buttons
test('Has JSON download button', function() {
    if (!contentLower.includes('download json'))
        throw new Error('Missing JSON download button');
});
test('Has Markdown download button', function() {
    if (!contentLower.includes('download markdown'))
        throw new Error('Missing Markdown download button');
});
test('Has HTML download button', function() {
    if (!contentLower.includes('download html'))
        throw new Error('Missing HTML download button');
});

// 10. Claim boundary checklist present
test('Has claim boundary checklist', function() {
    if (!contentLower.includes('claim boundary checklist'))
        throw new Error('Missing claim boundary checklist');
});
test('Claim checklist includes artificial life check', function() {
    if (!contentLower.includes('claims artificial life'))
        throw new Error('Missing artificial life check in claim boundary checklist');
});

// 11. No fetch() calls
test('No fetch() calls', function() {
    if (content.match(/\bfetch\s*\(/))
        throw new Error('Found fetch() call — template builder should not make network requests');
});

// 12. No XMLHttpRequest
test('No XMLHttpRequest', function() {
    if (contentLower.includes('xmlhttprequest'))
        throw new Error('Found XMLHttpRequest');
});

// 13. No secrets or credentials
test('No secret-like patterns', function() {
    var secrets = [
        /api_key\s*=\s*['"][^'"]+['"]/i,
        /secret\s*=\s*['"][^'"]+['"]/i,
        /password\s*=\s*['"][^'"]+['"]/i,
    ];
    secrets.forEach(function(p) {
        if (p.test(content)) throw new Error('Found potential secret pattern');
    });
});

console.log('\n=== TEMPLATE BUILDER RESULTS: ' + passed + ' passed, ' + failed + ' failed ===\n');
process.exit(failed > 0 ? 1 : 0);
