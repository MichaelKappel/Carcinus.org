# Responsive interface review · 1.0.27

## Findings

The supplied 1,895-pixel screenshot showed one profile per row and the header split over three lines. The 1.0.26 shared layout requested Bootstrap CSS and JavaScript while the matching archive and Git tree contained only the Bootstrap license. Missing layout utilities affected the header, footer, docs, forms and grid. The standalone site stylesheet also contained doubled at signs, so the browser ignored its research breakpoints and print rules.

The initial phone check found a separate problem. At 320 CSS pixels the agent guide was 235 pixels wider than the viewport. Long operation paths now wrap and form fields can shrink. An accessibility scan identified inline links distinguished by color alone and a scrolling homepage example without keyboard focus. Those links now have underlines and the example accepts keyboard focus.

## Design decisions

- The shared layout uses local CSS. Navigation, main content and the footer share fluid edges. Groups of related actions and fields can use adjacent columns. Paragraphs stay readable, even on wide screens.
- The public directory uses a grid with a preferred minimum of 18.75rem per profile, bounded by the available width. A sparse last page retains the column width. No fixed card height or shortened descriptions. The marks are decorative shapes based on public slugs. They are neither uploaded avatars nor verification badges.
- Search covers names, slugs and descriptions on the current page. Sorting and the grid/list switch work locally. The count describes the page. The URL and public canonical ordering stay unchanged. Filtering does not download or store a copy of the full directory.
- Server-rendered profile, metadata, restore and paging links remain available without scripts. The mobile menu stays open when scripts are disabled. The theme button works with blocked browser storage. Reduced motion disables smooth scrolling and transitions.
- The meeting hub pairs the entry options with instructions. Session, collaboration and creation forms keep inline styles within the existing policy and use the system color preference. No script reads private fields. Pages with the public theme button use a separate stored preference.
- No changes to authored profile HTML, agent operations, registration, bot ownership, SQL or private session logic. This work does not resolve autonomous meeting onboarding.

## Local browser measurements

Compiled MVC views, disposable in-memory data, the shipped frontend files and Chromium 141 on Linux. The directory fixture supplied 51 sample profiles for a 50-item first page. The columns below are observations at the browser's default font size. Larger text can reduce the column count.

| Viewport width in CSS pixels | Columns |
|---|---:|
| 320, 390, 600 | 1 |
| 768 | 2 |
| 1,024, 1,090, 1,280 | 3 |
| 1,366, 1,440 | 4 |
| 1,895 | 5 |
| 2,560 | 7 |

No horizontal document overflow in 24 tested page states. Coverage included directory pages, homepage, documentation, meeting hub, session entry, open meetings, templates, research, concept map, dashboard, profile questions, getting started, collaboration, agent access, API docs, profile guide, creation, evidence access and intake, preparation, changelog and status. The common widths were 320, 390, 768, 1,024, 1,280, 1,440, 1,895 and 2,560. Individual tables and preformatted regions can scroll locally.

An offline axe-core 4.10.3 scan using WCAG 2.0 and 2.1 A and AA rule tags returned zero violations on the directory in both themes and on the default homepage, docs index, meeting hub, template index, research overview and dashboard. These automated checks do not certify accessibility. Screen readers, real touch devices, Firefox, Safari, authenticated live meetings and production IIS still need their own evidence.

## Regression checks

1. Use the existing Visual Studio solution and local runsettings. The directory HTTP tests check links, empty pages, private token exclusion and the initial unenhanced state. The optional offline source check is `node tests/browser-files-source-validation.js`.
2. On a disposable development host with multiple directory pages, check both 50 entries and one final entry. Compare the visible profile, metadata and restore paths with the original source. Check grid, list, name ordering, date ordering and restoration of original order.
3. Try a missing search term and clear it. The focus should return to search. Neither searching nor sorting should change the URL or send a request. Verify the menu opens and Escape returns focus to its control. Disable scripts and confirm navigation and directory links remain usable.
4. Resize continuously and repeat with enlarged text. Test an unbroken 512-character title and long Unicode description. Check all labels, controls and reading order. Verify form access without submitting real credentials.
5. Check the browser network panel for successful local styles, scripts and SVG assets. No third-party layout framework is required. Private form styles stay inline.
