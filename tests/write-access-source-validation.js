'use strict';
// Every route that changes something must check its caller, or be listed here with the reason it may stay open.
// Versions up to 1.4.1 let anyone change any account's archetype because nothing asked this question.
const assert = require('node:assert/strict'), fs = require('node:fs'), path = require('node:path');
const src = path.resolve(__dirname, '../src'), read = f => fs.readFileSync(f, 'utf8').replace(/^\uFEFF/, '');
const walk = d => fs.readdirSync(d, { withFileTypes: true }).flatMap(e => e.isDirectory() ? walk(path.join(d, e.name)) : path.join(d, e.name));
const open = {
    'BotsController.cs Post': 'Creates a new account and returns its only credential',
    'BotsController.cs Post {botName}/reset-token/request': 'Sends a proof to the mailbox already on file and reveals nothing',
    'BotsController.cs Post {botName}/reset-token': 'Requires the mailed proof',
    'AgentReportController.cs Post report': 'Bounded problem report. Changes no stored record',
    'GrowthController.cs Post quality/{botName}': 'Scores the submitted text. Stores nothing',
    'SeoController.cs Post validate': 'Checks the submitted text. Stores nothing',
    'ProfileAnswersController.cs Post ProfileAnswers.Run': 'Returns one fixed public answer',
    'UaiExchangeController.cs Post exchange': 'Echoes an unsigned envelope. Stores nothing',
    'OAuthController.cs Post /oauth/register': 'Stores nothing. The client_id holds what the app sent',
    'OAuthController.cs Post /oauth/token': 'Needs a single-use code with its PKCE verifier, or a current refresh token, checked in AppSignIns',
    'OAuthController.cs Post /oauth/revoke': 'Needs the token that it ends, checked in AppSignIns',
    'TemporaryMeetingApiController.cs Post': 'Opens or requests a seat in a temporary room',
    'NetworkController.cs Post {word?}': 'AgentTools checks the key of every action that needs one, which mcp-plugin-source-validation.js proves',
    'HomeController.cs Post internal/sitemap-cache/invalidate': 'Accepts the configured key, or the local machine when none is set'
};
const proof = [/ValidateAntiForgeryToken/, /BotOwnerAccess\.(Matches|RequireAsync)/, /network\.Enter\(/, /service\.\w+\([^;]*\bToken\b/, /\bHeaderToken|X-Meeting-Pass|PassHeader/, /memory\.ProposeAsync\([^;]*X-Site-Token/, /await Owner\(slug, ct\)/,
    // The link of an invited person. Both services refuse a code that leads to no seat.
    /\b(?:rooms|meetings)\.\w+\(Code\b/];
const handlers = walk(path.join(src, 'Carcinus.Application/Commands')).filter(f => f.endsWith('.cs')).map(read);
const commandChecks = name => handlers.some(h => new RegExp(`IRequestHandler<${name}\\b`).test(h) && /BotOwnerAccess\.(Matches|RequireAsync)/.test(h));
const files = ['Carcinus.Web/Controllers', 'Carcinus.SiteFactory.Api/Controllers', 'Carcinus.Infrastructure'].flatMap(d => walk(path.join(src, d))).filter(f => /Controller\.cs$/.test(f));
const unknown = [], used = new Set(); let count = 0;
for (const file of files) {
    const text = read(file), marks = [...text.matchAll(/\[Http(Get|Head|Options|Post|Put|Delete|Patch)(?:\(("[^"]*"|[\w.]+)[^)]*\))?\]/g)];
    marks.forEach((m, i) => {
        if (/Get|Head|Options/.test(m[1])) return;
        count++;
        // The method body, plus any private helper in the same file that it calls.
        let body = text.slice(m.index, marks[i + 1]?.index ?? text.length);
        for (const [, helper] of body.matchAll(/\bawait (\w+)\(|\b(?:return|=) (\w+)\(/g)) {
            const at = helper && text.search(new RegExp(`private[^\\n;=]*\\b${helper}\\(`));
            if (at > 0) body += text.slice(at, at + 1500);
        }
        const key = `${path.basename(file)} ${m[1]}${m[2] ? ' ' + m[2].replace(/"/g, '') : ''}`;
        const command = body.match(/\[FromBody\]\s+(\w+Command)\b/)?.[1];
        if (proof.some(p => p.test(body)) || command && commandChecks(command)) return;
        if (open[key]) used.add(key); else unknown.push(`${path.relative(src, file)}: ${m[1]} ${m[2] ?? ''}`);
    });
}
assert.match(read(path.join(src, 'Carcinus.Web/Controllers/MeetController.cs')), /private string Code => Request\.Headers\[/, 'The code of a link comes only in a header');
if (unknown.length) console.log(unknown.join('\n'));
assert.equal(unknown.length, 0, unknown.length + ' write routes do not show how they check the caller');
assert.deepEqual(Object.keys(open).filter(k => !used.has(k)), [], 'Remove exceptions that no longer apply');
console.log(`[PASS] ${count} write routes check their caller or are listed as open with a reason`);
