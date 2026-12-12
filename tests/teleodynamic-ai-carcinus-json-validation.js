// tests/teleodynamic-ai-carcinus-json-validation.js
// Validates static JSON metadata files for the Teleodynamic AI section
// Version: v1.2.0

const fs = require('fs');
const path = require('path');

const JSON_FILE_PATHS = [
    'src/Carcinus.Web/wwwroot/teleodynamic-ai-carcinus.json',
    'src/Carcinus.Web/wwwroot/teleodynamic-ai-carcinus/concept-map.json',
    'src/Carcinus.Web/wwwroot/teleodynamic-ai-carcinus/claim-status.json',
    'src/Carcinus.Web/wwwroot/teleodynamic-ai-carcinus/evaluation-handoff.json'
];

const REQUIRED_FIELDS = [
    'title',
    'slug',
    'version',
    'generatedUtc',
    'purpose',
    'isRuntimeSystem',
    'implementsLiveAi',
    'implementsAutonomousLearning',
    'claimsArtificialLife',
    'claimsConsciousness',
    'claimsSentience',
    'claimsBiologicalAgency',
    'siteRole',
    'safetyBoundaries',
    'publicPages'
];

const REQUIRED_BOOLEANS_AND_EXPECTED = {
    isRuntimeSystem: false,
    implementsLiveAi: false,
    implementsAutonomousLearning: false,
    claimsArtificialLife: false,
    claimsConsciousness: false,
    claimsSentience: false,
    claimsBiologicalAgency: false
};

let passed = 0;
let failed = 0;

console.log('\n=== TELEODYNAMIC AI JSON VALIDATION ===\n');

for (const filePath of JSON_FILE_PATHS) {
    const fullPath = path.resolve(__dirname, '..', filePath);
    const fileName = path.basename(filePath);

    console.log(`Checking: ${filePath}`);

    // Test: File exists
    if (!fs.existsSync(fullPath)) {
        console.log(`  [FAIL] File not found: ${fullPath}`);
        failed++;
        continue;
    }
    console.log(`  [PASS] File exists`);
    passed++;

    // Test: Valid JSON
    let json;
    try {
        const content = fs.readFileSync(fullPath, 'utf-8');
        json = JSON.parse(content);
        console.log(`  [PASS] Valid JSON`);
        passed++;
    } catch (e) {
        console.log(`  [FAIL] Invalid JSON: ${e.message}`);
        failed++;
        continue;
    }

    // Test: Required fields present
    for (const field of REQUIRED_FIELDS) {
        if (json[field] === undefined) {
            console.log(`  [FAIL] Missing required field: ${field}`);
            failed++;
        } else {
            console.log(`  [PASS] Field "${field}" present`);
            passed++;
        }
    }

    // Test: Required booleans correct
    for (const [field, expected] of Object.entries(REQUIRED_BOOLEANS_AND_EXPECTED)) {
        if (json[field] !== expected) {
            console.log(`  [FAIL] Field "${field}" is ${json[field]}, expected ${expected}`);
            failed++;
        } else {
            console.log(`  [PASS] Field "${field}" is ${expected}`);
            passed++;
        }
    }

    // Test: Version is 1.2.0
    if (json.version === '1.2.0') {
        console.log(`  [PASS] Version is 1.2.0`);
        passed++;
    } else {
        console.log(`  [FAIL] Version is ${json.version}, expected 1.2.0`);
        failed++;
    }

    // Test: generatedUtc is ISO 8601
    if (json.generatedUtc && !isNaN(Date.parse(json.generatedUtc))) {
        console.log(`  [PASS] generatedUtc is valid ISO 8601`);
        passed++;
    } else {
        console.log(`  [FAIL] generatedUtc is not valid: ${json.generatedUtc}`);
        failed++;
    }

    // Test: siteRole is non-empty string
    if (typeof json.siteRole === 'string' && json.siteRole.length > 0) {
        console.log(`  [PASS] siteRole is non-empty`);
        passed++;
    } else {
        console.log(`  [FAIL] siteRole is empty or missing`);
        failed++;
    }

    // Test: publicPages is array with items
    if (Array.isArray(json.publicPages) && json.publicPages.length > 0) {
        console.log(`  [PASS] publicPages has ${json.publicPages.length} entries`);
        passed++;
    } else {
        console.log(`  [FAIL] publicPages is empty or not an array`);
        failed++;
    }

    // Test: safetyBoundaries is array with items
    if (Array.isArray(json.safetyBoundaries) && json.safetyBoundaries.length > 0) {
        console.log(`  [PASS] safetyBoundaries has ${json.safetyBoundaries.length} entries`);
        passed++;
    } else {
        console.log(`  [FAIL] safetyBoundaries is empty or not an array`);
        failed++;
    }

    console.log('');
}

console.log(`=== JSON VALIDATION RESULTS: ${passed} passed, ${failed} failed ===\n`);

process.exit(failed > 0 ? 1 : 0);
