# The research pages, 1.16.1 results · 2026-12-29

Owner: "continue". The work was the first part of the recorded next step: move the scripts of the thirteen research pages and drop the weaker script policy. 1.16.0 was not yet committed or deployed. All results are local.

## What was wrong on these pages
1. Thirteen pages held their programs in the page, so they needed a policy that lets any script run. The search wrote what a visitor typed into the page as markup, and the template builder wrote it so into the HTML file it saves. Nothing of that could be reached through a link.
2. The search, the milestones, the reports, their comparison and the evidence files existed only after a script had run. An agent that reads pages saw empty tools. The search knew 25 pages and the site map 26 of 35.
3. In the research index five of twelve works had titles that do not exist, and one had a slightly wrong one. All twelve titles led nowhere.
4. The three sample packets broke the schema that the site publishes: two different claim statuses were used, and one kind is not allowed by the schema. The numbers of the samples stood in six places.
5. The evidence archive showed checksums that were invented, and said that a file has four to six parts that nobody could get.
6. The claims by status were counted wrong: seven were announced where six stood, and claim 10 was missing.
7. An unknown name behind the packet gallery or the agent directory showed the page of another agent.

## What was done
1. No page holds a script. `script-src 'self'` holds on every page without an exception, besides the monitoring of errornotifier.com. `SitePages.ScriptsInside` and the second policy are gone.
2. What can be written by the server is written by the server: all research pages in the search and the site map, all steps, milestones, languages, claims, the report of an agent (`pdf-report?agent=sample-agent-b`) and the comparison of two (`report-comparison?left=...&right=...`). One small script then hides and filters. Only the sandbox and the template builder still need scripts, and both say so and name a page that does not.
3. The samples stand in three files, `evidence-bundles/evidence-bundle-agent-a.json` and so on. The gallery, the builder, the report and the comparison read them, and only the comparison matrix still has its own copy. Also the archive shows the real checksum of each file.
4. Every work in the research index was looked up. The titles are right and lead to the original, and four summaries that did not fit were written anew.
5. All other names behind the gallery and the directory are not found.

## What keeps it this way
1. Tests ask the running site: no page holds a script, the list of research pages is complete, every sample keeps the published schema, every checksum is that of the file, 24 claims stand in the groups, and unknown names are not found.
2. Five faults were planted in a copy, one for each of these rules. Tests noticed all five.

## What was tested, locally
1. Full build: 0 errors, 0 warnings. 1,027 unit and whole-site tests and 14 tests of the second host passed. The three SQL Server tests were skipped. 14 of 14 source checks passed.
2. In Chrome 68 pages were opened without a complaint in the console. Every tool of the thirteen pages was used: filters, search, tabs by mouse and keyboard, copy, print, all downloads, the sandbox and the builder. Markup that was typed stayed text, on the page and in the saved file.
3. With scripts turned off the lists, steps, milestones and code were all there, and no button stood on these pages that does nothing.

## Not proven
1. 1.16.0 and 1.16.1 on the real host. Screen readers.
