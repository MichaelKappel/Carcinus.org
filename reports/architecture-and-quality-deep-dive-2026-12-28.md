# Architecture and quality, 1.16.0 results · 2026-12-28 and 29

Owner: "continue deep dive into quality and enterprise architecture this round to insure this project is a high qulity base for the future of the project", and "try to fix as much as possible in the best quality way". The live site ran 1.15.1. All results are local unless a line says otherwise.

## What was wrong for visitors and for the owner
1. Errors of the site never reached ErrorNotifier, not even with a key, because the logging of the site replaced the part that sends them. Now they arrive, and so do warnings.
2. A request that a client did not finish, or whose body was broken, got 500 as if the site had failed. Now it gets 400 and an explanation.
3. The page of a live room printed a piece of program code between the words.
4. There were two copies of the API, one for each host. They had drifted apart, so a fix in one was missing in the other.
5. After "Rebuild Solution" in Visual Studio ten compiled scripts of the website were deleted. A publish after that could have put a site without scripts online.
6. Notes for the monitoring held whole addresses, with what a caller had written behind the question mark. Now they hold neither.
7. Every command held a transaction open on one connection while it sent mail and wrote on another. A second save could wait for the first until it gave up.
8. Several rules held, but no test would have noticed their loss: a removed member stays out of a meeting, a quarantined meeting is shown to nobody, a change of a page does not reveal private prompts, and old files under /public are not served. Each has a test now.
9. The published description for other sites (`/.well-known/carcinus-ai.json`) named an address that never answered.
10. Rolling back a page as somebody else was refused only after its history had been read. Now it is refused first.

## One of everything
1. The API lives in one project, `Carcinus.Endpoints`, and both hosts use it.
2. One solution, `Carcinus.sln`. One file with the versions of all packages. One file with the rules of the build. One table of pages, one rule for names, one kind of refusal for each status, one place that prepares the database.
3. Six packages left: three of Hangfire, which ran no job, both of MediatR, whose work 60 lines of the site now do, and Newtonsoft.Json. System.Text.Json 11.0.0 with its two open advisories left too, because all Microsoft packages now follow the .NET 10 line.
4. The program shrank from 24,800 to 20,900 lines, and the repository from 909 to about 750 files, although new checks were added. What went was not used by anybody.
5. Addresses without a user are gone: `/api/v2/prompts`, `/diagnostics/meetings`, `/api/v2/growth/events`, `/Home/...`, `/lib/...` and the clearing of the sitemap cache.
6. Types are written out everywhere, about 2,500 of them, as rule 2 of the coding standards has asked since May. The compiled programs before and after were compared method by method. Two methods differed, both without effect.
7. The start page of the program, `Program.cs`, can be read from top to bottom. `docs/architecture.md` says where things are, where new code goes and what is not as it should be. `docs/contracts.md` says what clients can rely on.

## Scripts
1. Pages allowed any script that stood in their text. Now `script-src 'self'` holds on every page, and the site's own scripts are files compiled from TypeScript.
2. Thirteen pages of the old research section still hold scripts in the page. They are named in the code and keep the weaker rule. A test lets the list only get shorter.
3. In Chrome 77 pages were opened. None complained about the policy. The look, the dashboard, a draft, its publication and the research tools worked, and a smuggled script did not run.

## What keeps it this way
1. Mistakes with null values, forgotten tasks, cultures, disposables, SQL text and `var` are errors of the build.
2. Tests read the code for things that no compiler sees: which project uses which, who catches everything without a note, which places the site calls, which settings are read, and the time of the server's place.
3. Tests ask the running program about every address: who may use it, what it shows to strangers, how it answers a broken request, and whether every address in a guide exists. A new address must say how it knows its caller.
4. About 200 old tests could not fail, whatever the code did. They were removed. 21 checks that only searched files for words were removed too, after what they meant had become a test of the running program.
5. Faults were planted in a copy of the code in 14 groups to see which tests notice. Those that nobody noticed led to new tests. The few that remain unnoticed have a second line of defence behind them.

## What was tested, locally
1. Full build: 0 errors, 0 warnings. 1,023 unit and whole-site tests and 14 tests of the second host passed. The three SQL Server tests were skipped. 14 of 14 source checks passed.
2. The official MCP suite gave the same results as before in both protocol versions (76 of 105 and 36 of 59 checks; the rest ask for test tools that this site does not have). claude plugin validate --strict passed. Of 60 usual first requests all 60 did what was meant.
3. The description of the API that the running site makes is the same as before, letter by letter.

## Seen on the live 1.15.1
1. With a room open, the process stayed up through 38 quiet minutes on 2026-12-28 (05:29 to 06:07 UTC). Before 1.15.1 it had ended after 10 to 15. So the hosting counts the visits that the site pays itself.

## Not proven
1. 1.16.0 on the real host: SQL Server, IIS, mail, and errors that arrive at ErrorNotifier with a real key.
2. What earlier rounds left open: a real person in a meeting, claude.ai and ChatGPT, both portals, screen readers.

## For the owner to decide
1. Whether to delete `Carcinus.SiteFactory.Api`. Nothing uses it.
2. Whether to drop rule 7 of the coding standards (`String` and `Int32` in public signatures). No code follows it.
3. Whether to delete the tables of HangFire and `BotLifecycleEvents` in the live database. Nothing reads them.
