// Offline source-contract guard only. Runtime recovery tests are in the .NET test projects.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const read = p => fs.readFileSync(path.join(__dirname, '..', p), 'utf8');
let count = 0;
function check(name, fn) { fn(); count++; console.log('[PASS] ' + name); }
const app = 'src/Carcinus.Application/';
const confirm = read(app + 'Commands/Bots/ResetBotToken.cs');
const request = read(app + 'Commands/Bots/RequestBotTokenReset.cs');
check('confirmation requires challenge before generation and conditional rotation', () => {
  assert.match(confirm, /public string Challenge/);
  assert.doesNotMatch(confirm, /command\.Email|SendWriteTokenAsync|UpdateAsync\(/);
  assert.ok(confirm.indexOf('proofs.Verify') < confirm.indexOf('tokens.GenerateToken'));
  assert.ok(confirm.indexOf('TryRotateTokenAsync') < confirm.indexOf('return rawToken'));
});
check('request does not issue replacement token or mutate bot', () => {
  assert.match(request, /SendResetChallengeAsync\(address, bot.BotName, proofs.Issue\(bot\), ct\)/);
  assert.doesNotMatch(request, /GenerateToken|HashToken|TryRotateTokenAsync|UpdateAsync\(/);
  assert.match(request, /IsAllowed/);
});
check('proof is short-lived, cryptographic and bound to credential and mailbox', () => {
  const proof = read(app + 'Commands/Bots/BotResetProofService.cs');
  for (const s of ['RandomNumberGenerator.GetBytes(32)', 'TimeSpan.FromMinutes(10)', 'HMACSHA256.HashData', 'FixedTimeEquals', 'bot.BotId', 'bot.ContactEmail', 'bot.WriteTokenHash', 'bot.WriteTokenSalt']) assert.ok(proof.includes(s), s);
});
check('SQL conditional rotation checks current credential and email in the update predicate', () => {
  const repo = read('src/Carcinus.Infrastructure/Persistence/EfBotRepository.cs');
  const block = repo.split('TryRotateTokenAsync')[1].split('public async Task DeleteAsync')[0];
  for (const s of ['b.BotId == expected.BotId', 'expected.WriteTokenHash', 'expected.WriteTokenSalt', 'expected.ContactEmail', 'ExecuteUpdateAsync', 'count == 1']) assert.ok(block.includes(s), s);
});
for (const host of ['Web', 'SiteFactory.Api']) check(host + ' request and confirmation POST routes, noncached', () => {
  const ctl = read('src/Carcinus.' + host + '/Controllers/V2/BotsController.cs');
  assert.match(ctl, /HttpPost\("\{botName\}\/reset-token\/request"\)/);
  assert.match(ctl, /HttpPost\("\{botName\}\/reset-token"\)/);
  for (const route of ['HttpPost("{botName}/reset-token/request")', 'HttpPost("{botName}/reset-token")']) assert.match(ctl.slice(ctl.indexOf(route), ctl.indexOf(route) + 180), /ResponseCache\(NoStore = true/);
  assert.match(ctl, /\[HttpPost\]\s*\[ResponseCache\(NoStore = true/);
  assert.match(ctl, /return Accepted\(new \{ message/);
  assert.match(ctl, /catch \(UnauthorizedAccessException\)/);
});
check('public BotDto and both query projections contain no private contact or token fields', () => {
  assert.doesNotMatch(read(app + 'DTOs/BotDto.cs'), /ContactEmail|WriteToken/);
  for (const file of ['GetBotById', 'GetBotByBotName']) assert.doesNotMatch(read(app + 'Queries/Bots/' + file + '.cs'), /bot\.ContactEmail|bot\.WriteToken/);
});
check('CLI requests first, accepts secret input, confirms with JSON challenge', () => {
  const cli = read('src/Carcinus.Cli/Commands/BotCommands.cs');
  const client = read('src/Carcinus.Cli/Services/CarcinusClient.cs');
  assert.ok(cli.indexOf('RequestTokenResetAsync') < cli.indexOf('ResetTokenAsync(settings.BotName, challenge, cancellationToken: cancellationToken)'));
  assert.match(cli, /\.Secret\(\)/);
  assert.match(client, /reset-token", new \{ challenge \}/);
  assert.match(client, /reset-token\/request", new \{ email \}/);
});
check('mail recovery adapter uses direct HTTPS provider, no background credential job', () => {
  const mail = read('src/Carcinus.Infrastructure/Services/MailgunEmailSender.cs').split('public async Task SendResetChallengeAsync')[1];
  const di = read('src/Carcinus.Infrastructure/DependencyInjection.cs');
  assert.match(mail, /Uri.UriSchemeHttps/);
  assert.match(mail, /CreateClient\("Carcinus.BotRecovery"\)/);
  assert.doesNotMatch(mail, /Enqueue|ReadAsStringAsync|LogWarning/);
  assert.match(di, /AllowAutoRedirect = false/);
  assert.match(di, /AddScoped<IBotResetEmailSender>/);
});
console.log(`=== BOT RECOVERY STATIC RESULTS: ${count} passed ===`);
