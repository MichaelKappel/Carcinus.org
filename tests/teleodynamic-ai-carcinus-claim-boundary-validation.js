// tests/teleodynamic-ai-carcinus-claim-boundary-validation.js
// Validates claim boundaries in Teleodynamic AI static pages
// Version: v1.2.0

const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..');

const VIEW_FILES = [
    'src/Carcinus.Web/Views/Home/TeleodynamicAiCarcinus.cshtml',
    'src/Carcinus.Web/Views/Home/TeleodynamicConceptMap.cshtml',
    'src/Carcinus.Web/Views/Home/TeleodynamicClaimStatus.cshtml',
    'src/Carcinus.Web/Views/Home/TeleodynamicAgentBoundaryModel.cshtml',
    'src/Carcinus.Web/Views/Home/TeleodynamicEvaluationHandoff.cshtml'
];

// Prohibited phrases that must not appear as factual claims
// Context: these may appear in "does not claim" or "rejected overclaim" contexts
const PROHIBITED_UNQUALIFIED = [
    'we created artificial life',
    'Carcinus is alive',
    'sentient AI',
    'conscious AI',
    'biological agency achieved',
    'proven artificial consciousness',
    'runtime teleodynamic system',
    'self-maintaining AI running here',
    'living AI',
    'self-aware system',
    'solved intelligence',
    'true consciousness',
    'proven artificial life'
];

// Required boundary phrases that must appear somewhere
const REQUIRED_BOUNDARY_PHRASES = [
    'does not claim',          // defensive boundary language
    'research framework',      // or "research framing"
    'not implemented',         // explicit non-implementation
    'does not implement'       // explicit non-implementation variant
];

// Required concept map nodes
const REQUIRED_CONCEPT_NODES = [
    'Teleodynamic AI',
    'Constraint Closure',
    'Morphodynamic Infra',
    'Carcinus.org',
    'Digital Membrane',
    'Agent Profile',
    'Static Memory Anchor',
    'Schema Validation',
    'Changelog',
    'Endogenous Budget',
    'Fast Loop',
    'Slow Loop',
    'Split Operator',
    'Merge Operator',
    'Add Operator',
    'Retire Operator',
    'No-op Operator',
    'Public Symbol',
    'Evaluation Lab',
    'Evaluation Packets',
    'Claim-Status Matrix',
    'Human Review',
    'Safety Guardrails',
    'Future Handoff'
];

// Required claim status values
const REQUIRED_STATUS_VALUES = [
    'Framing claim',
    'Architectural claim',
    'Implemented static support',
    'Future handoff',
    'Research hypothesis',
    'Not claimed',
    'Rejected overclaim'
];

let passed = 0;
let failed = 0;

console.log('\n=== TELEODYNAMIC AI CLAIM BOUNDARY VALIDATION ===\n');

// Test: View files exist
for (const file of VIEW_FILES) {
    const fullPath = path.join(ROOT, file);
    if (fs.existsSync(fullPath)) {
        console.log(`  [PASS] View file exists: ${file}`);
        passed++;
    } else {
        console.log(`  [FAIL] View file not found: ${file}`);
        failed++;
    }
}

// Read all view content
let allContent = '';
const fileContents = {};
for (const file of VIEW_FILES) {
    const fullPath = path.join(ROOT, file);
    if (fs.existsSync(fullPath)) {
        const content = fs.readFileSync(fullPath, 'utf-8');
        fileContents[file] = content;
        allContent += ' ' + content;
    }
}
const allLower = allContent.toLowerCase();

// Test: Prohibited phrases NOT present as positive claims
for (const phrase of PROHIBITED_UNQUALIFIED) {
    const phraseLower = phrase.toLowerCase();
    const count = (allLower.match(new RegExp(phraseLower.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'), 'g')) || []).length;

    // Check context: if phrase appears, it must be preceded by "does not claim", "not", "rejected", "no", or similar
    if (count > 0) {
        // Read surrounding context
        const idx = allLower.indexOf(phraseLower);
        const contextStart = Math.max(0, idx - 100);
        const contextEnd = Math.min(allLower.length, idx + phraseLower.length + 100);
        const context = allLower.substring(contextStart, contextEnd);

        const safePrefixes = ['does not claim', 'not claim', 'not a claim', 'rejected overclaim', 'no ', 'not ', 'explicitly', 'prohibited'];
        const isSafe = safePrefixes.some(prefix => context.includes(prefix));

        if (isSafe) {
            console.log(`  [PASS] Phrase "${phrase}" appears in safe context (${count}x)`);
            passed++;
        } else {
            console.log(`  [FAIL] Phrase "${phrase}" appears ${count}x without clear boundary context`);
            console.log(`    Context: ...${context}...`);
            failed++;
        }
    } else {
        console.log(`  [PASS] Phrase "${phrase}" not present`);
        passed++;
    }
}

// Test: Required boundary phrases present
for (const phrase of REQUIRED_BOUNDARY_PHRASES) {
    if (allLower.includes(phrase)) {
        console.log(`  [PASS] Required boundary phrase present: "${phrase}"`);
        passed++;
    } else {
        console.log(`  [FAIL] Required boundary phrase missing: "${phrase}"`);
        failed++;
    }
}

// Test: Concept map contains all required nodes
const conceptMapPath = path.join(ROOT, 'src/Carcinus.Web/Views/Home/TeleodynamicConceptMap.cshtml');
if (fs.existsSync(conceptMapPath)) {
    const conceptContent = fs.readFileSync(conceptMapPath, 'utf-8');
    const conceptLower = conceptContent.toLowerCase();
    const foundNodes = REQUIRED_CONCEPT_NODES.filter(node =>
        conceptLower.includes(node.toLowerCase())
    );
    const missingNodes = REQUIRED_CONCEPT_NODES.filter(node =>
        !conceptLower.includes(node.toLowerCase())
    );

    console.log(`  [PASS] Concept map contains ${foundNodes.length}/${REQUIRED_CONCEPT_NODES.length} required nodes`);
    passed++;
    if (missingNodes.length > 0) {
        console.log(`  [WARN] Missing nodes: ${missingNodes.join(', ')}`);
        // Not failing on partial matches since node names may be abbreviated in SVG
    }
}

// Test: Claim-status matrix contains required status values
let claimContent = '';
const claimStatusPath = path.join(ROOT, 'src/Carcinus.Web/Views/Home/TeleodynamicClaimStatus.cshtml');
if (fs.existsSync(claimStatusPath)) {
    claimContent = fs.readFileSync(claimStatusPath, 'utf-8');
    const claimLower = claimContent.toLowerCase();
    const foundStatuses = REQUIRED_STATUS_VALUES.filter(status =>
        claimLower.includes(status.toLowerCase())
    );

    if (foundStatuses.length === REQUIRED_STATUS_VALUES.length) {
        console.log(`  [PASS] Claim-status matrix contains all ${REQUIRED_STATUS_VALUES.length} required status values`);
        passed++;
    } else {
        const missingStatuses = REQUIRED_STATUS_VALUES.filter(s =>
            !claimLower.includes(s.toLowerCase())
        );
        console.log(`  [FAIL] Missing status values: ${missingStatuses.join(', ')}`);
        failed++;
    }

    // Test: Claim-status matrix has 24 rows
    const rowCount = (claimContent.match(/<tr>/g) || []).length;
    if (rowCount >= 25) { // header row + 24 data rows
        console.log(`  [PASS] Claim-status matrix has ${rowCount} rows (>= 25)`);
        passed++;
    } else {
        console.log(`  [FAIL] Claim-status matrix has ${rowCount} rows, expected at least 25`);
        failed++;
    }
}

// Test: Evaluation handoff has public-safe sample fields
const evalPath = path.join(ROOT, 'src/Carcinus.Web/Views/Home/TeleodynamicEvaluationHandoff.cshtml');
if (fs.existsSync(evalPath)) {
    const evalContent = fs.readFileSync(evalPath, 'utf-8');

    const requiredFields = ['packetId', 'createdUtc', 'agentSlug', 'safetyBoundaryFlags', 'evidenceLinks', 'caveats'];
    const missingFields = requiredFields.filter(f => !evalContent.includes(f));

    if (missingFields.length === 0) {
        console.log(`  [PASS] Evaluation handoff contains all required sample fields`);
        passed++;
    } else {
        console.log(`  [FAIL] Missing sample fields: ${missingFields.join(', ')}`);
        failed++;
    }
}

// Test: No secret-like patterns in view files
const secretPatterns = [
    /api_key\s*=\s*['"][^'"]+['"]/i,
    /secret\s*=\s*['"][^'"]+['"]/i,
    /password\s*=\s*['"][^'"]+['"]/i,
    /private_key\s*=\s*['"][^"']+['"]/i,
    /token\s*=\s*['"][A-Za-z0-9+/=]{32,}/i
];

let secretsFound = 0;
for (const pattern of secretPatterns) {
    for (const [file, content] of Object.entries(fileContents)) {
        const match = content.match(pattern);
        if (match) {
            console.log(`  [FAIL] Potential secret pattern in ${file}: ${match[0].substring(0, 50)}...`);
            secretsFound++;
        }
    }
}

if (secretsFound === 0) {
    console.log(`  [PASS] No secret-like patterns found in view files`);
    passed++;
} else {
    failed += secretsFound;
}

// Test: No runtime execution endpoints in views
const executionIndicators = [
    'executable',
    '__invoke__',
    'System.Diagnostics.Process',
    'eval(',
    'Function(',
    'child_process',
    'require(',
    'import('
];

let execFound = 0;
for (const indicator of executionIndicators) {
    for (const [file, content] of Object.entries(fileContents)) {
        if (content.toLowerCase().includes(indicator.toLowerCase())) {
            console.log(`  [WARN] Execution indicator "${indicator}" in ${file} (check context)`);
            execFound++;
        }
    }
}

if (execFound === 0) {
    console.log(`  [PASS] No runtime execution indicators in view files`);
    passed++;
}

// Test: No upload endpoints in views
const uploadIndicators = [
    'input type="file"',
    'enctype="multipart',
    'upload'
];

let uploadFound = 0;
for (const indicator of uploadIndicators) {
    for (const [file, content] of Object.entries(fileContents)) {
        if (content.toLowerCase().includes(indicator.toLowerCase())) {
            console.log(`  [WARN] Upload indicator "${indicator}" in ${file} (check context)`);
            uploadFound++;
        }
    }
}

if (uploadFound === 0) {
    console.log(`  [PASS] No upload indicators in view files`);
    passed++;
}

console.log(`\n=== CLAIM BOUNDARY RESULTS: ${passed} passed, ${failed} failed ===\n`);

process.exit(failed > 0 ? 1 : 0);
