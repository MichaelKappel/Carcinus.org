// tests/uai-teleodynamic-ai-carcinus-memory-validation.js
// Validates current .uai memory package structure while preserving Teleodynamic AI v1.2 evidence.

const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..');
const UAI_DIR = path.join(ROOT, '.uai');

let passed = 0;
let failed = 0;

function test(name, fn) {
    try {
        fn();
        passed++;
        console.log(`  [PASS] ${name}`);
    } catch (e) {
        failed++;
        console.log(`  [FAIL] ${name}: ${e.message}`);
    }
}

function readFile(relativePath) {
    const fullPath = path.join(ROOT, relativePath);
    if (!fs.existsSync(fullPath)) {
        throw new Error(`${relativePath} not found`);
    }

    return fs.readFileSync(fullPath, 'utf-8');
}

function parseJson(relativePath) {
    return JSON.parse(readFile(relativePath));
}

function assertIncludes(content, expected, label) {
    if (!content.includes(expected)) {
        throw new Error(`missing ${label || expected}`);
    }
}

function assertExists(relativePath) {
    const fullPath = path.join(ROOT, relativePath);
    if (!fs.existsSync(fullPath)) {
        throw new Error(`${relativePath} not found`);
    }
}

console.log('\n=== UAI MEMORY VALIDATION ===\n');

test('short-term memory records current UAIX wizard sweep and next work', () => {
    const stm = readFile('.uai/short-term-memory.uai');
    assertIncludes(stm, 'COMPLETED UAIX WIZARD MEMORY SWEEP 2026-06-10');
    assertIncludes(stm, 'Active project memory lives in `.uai/`.');
    assertIncludes(stm, 'agent-file-handoff/Content/`: empty except `.gitkeep`');
    assertIncludes(stm, 'UAIX.Talisman.AgentClient');
    assertIncludes(stm, 'NEXT:');
    assertIncludes(stm, 'PERMANENT RULES');
});

test('long-term memory routing file exists and points to docs and reports', () => {
    const longTerm = readFile('.uai/long-term-memory.uai');
    assertIncludes(longTerm, 'docs/');
    assertIncludes(longTerm, 'reports/');
    assertIncludes(longTerm, '.uai/archives/');
});

test('file handoff records completed memory refresh', () => {
    const fileHandoff = readFile('.uai/file-handoff.uai');
    assertIncludes(fileHandoff, 'Agent File Handoff is active for Carcinus.org');
    assertIncludes(fileHandoff, 'only `.gitkeep`');
    assertIncludes(fileHandoff, 'A `.uai` refresh is incomplete while active intake files lack disposition');
});

test('manifest records current package and memory refresh metadata', () => {
    const manifestJson = parseJson('.uai/exports/manifest.json');
    if (manifestJson.version !== '1.0.0-pre') {
        throw new Error(`manifest version is ${manifestJson.version}, expected 1.0.0-pre`);
    }

    if (!manifestJson.memoryRefresh || manifestJson.memoryRefresh.status !== 'complete') {
        throw new Error('manifest missing completed memoryRefresh block');
    }

    if (!manifestJson.fileHandoff || manifestJson.fileHandoff.activeIntakeOpenFiles !== 0) {
        throw new Error('manifest fileHandoff activeIntakeOpenFiles is not 0');
    }

    assertIncludes(JSON.stringify(manifestJson.files), '.uai/long-term-memory.uai');
    assertIncludes(JSON.stringify(manifestJson.files), 'docs/README.md');
    assertIncludes(JSON.stringify(manifestJson.files), 'reports/README.md');
    assertIncludes(JSON.stringify(manifestJson), 'UAIX.Talisman.AgentClient');
    assertIncludes(JSON.stringify(manifestJson), 'reports/uaix-memory-sweep-2026-06-10.md');
});

test('LLM exports describe current memory layout and restore contract', () => {
    const llmsTxt = readFile('.uai/exports/llms.txt');
    const llmsFull = readFile('.uai/exports/llms-full.txt');
    assertIncludes(llmsTxt, 'uaix-memory-sweep-2026-06-10.md');
    assertIncludes(llmsTxt, '.uai/long-term-memory.uai');
    assertIncludes(llmsTxt, 'UAIX.Talisman.AgentClient');
    assertIncludes(llmsFull, 'Default profile microsite create path');
    assertIncludes(llmsFull, 'reports/uaix-memory-sweep-2026-06-10.md');
    assertIncludes(llmsFull, 'Meeting Hub is not the durable assistant-memory backup surface');
});

test('docs and reports indexes are present', () => {
    const docsIndex = readFile('docs/README.md');
    const reportsIndex = readFile('reports/README.md');
    const refreshReport = readFile('reports/uaix-memory-sweep-2026-06-10.md');
    const governedDoc = readFile('docs/governed-ai-memory-backup-public-agent-profile-surface.md');
    const governedReport = readFile('reports/governed-ai-memory-backup-work-page-2026-06-08.md');
    assertIncludes(docsIndex, 'Carcinus.org Documentation Index');
    assertIncludes(docsIndex, 'governed-ai-memory-backup-public-agent-profile-surface.md');
    assertIncludes(reportsIndex, 'Carcinus.org Reports Index');
    assertIncludes(reportsIndex, 'uaix-memory-sweep-2026-06-10.md');
    assertIncludes(reportsIndex, 'talisman-agent-client-generic-dogfood-source-update-2026-06-10.md');
    assertIncludes(reportsIndex, 'governed-ai-memory-backup-work-page-2026-06-08.md');
    assertIncludes(refreshReport, 'UAIX Memory Sweep Report');
    assertIncludes(refreshReport, 'Active intake buckets were inspected');
    assertIncludes(governedDoc, 'This Carcinus page stores only human-reviewed, sanitized project-memory summaries.');
    assertIncludes(governedDoc, 'Carcinus write tokens remain server-side only.');
    assertIncludes(governedReport, 'unsafe "bypass guardrails" framing was not carried forward');
    assertExists('agent-file-handoff/Archive/2026-06-08/Improvement/governed-ai-memory-backup/AI Personality and Memory Backup.md');
});

test('Teleodynamic AI v1.2 evidence remains preserved in docs and archives', () => {
    assertExists('docs/release-notes-v1.2.0.md');
    assertExists('docs/teleodynamic-ai-carcinus.md');
    assertExists('.uai/archives/2026-06-02-teleodynamic-ai-carcinus-static-section.md');

    const releaseNotes = readFile('docs/release-notes-v1.2.0.md');
    const archive = fs.readFileSync(path.join(UAI_DIR, 'archives', '2026-06-02-teleodynamic-ai-carcinus-static-section.md'), 'utf-8');
    assertIncludes(releaseNotes, 'v1.2.0');
    assertIncludes(archive, 'v1.2.0');
});

test('active handoff intake buckets are empty', () => {
    const activeBuckets = ['agent-file-handoff/Content', 'agent-file-handoff/Improvement'];
    for (const bucket of activeBuckets) {
        const fullPath = path.join(ROOT, bucket);
        const files = fs
            .readdirSync(fullPath, { withFileTypes: true })
            .filter((entry) => entry.isFile() && entry.name !== '.gitkeep');
        if (files.length !== 0) {
            throw new Error(`${bucket} has ${files.length} active file(s)`);
        }
    }
});

test('current memory records implemented architecture, not old scaffold state', () => {
    const receiverBrief = readFile('.uai/receiver-brief.uai');
    const systemProfile = readFile('.uai/system-profile.uai');
    const staleArchitecturePhrase = 'scaffold' + '-only';
    assertIncludes(receiverBrief, 'implemented assistant-memory');
    if (receiverBrief.includes(staleArchitecturePhrase) || systemProfile.includes(staleArchitecturePhrase)) {
        throw new Error('stale scaffold architecture wording remains');
    }
});

console.log(`\n=== UAI MEMORY RESULTS: ${passed} passed, ${failed} failed ===\n`);

process.exit(failed > 0 ? 1 : 0);
