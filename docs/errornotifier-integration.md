# ErrorNotifier

Carcinus.org reports its faults to ErrorNotifier. The package `ErrorNotifier.Extensions.Logging` is required, and the owner uses it on his own sites first.

| What | Key | Goes to |
|---|---|---|
| Warnings and errors of the server, and problem reports of agents | `ErrorNotifier__ApiKey` (`ensk_...`), secret | `https://errornotifier.com/api/log` |
| Errors in the browser of a visitor, and the button to report a bug | `ErrorNotifier__BrowserProjectKey` (`enpk_...`), public | `https://errornotifier.com/wp-json/errornotifier/v1/store` |

## Turn it on

Set both keys on the server, in the settings of the site in Plesk or IIS, never in Git. Restart the site. `https://carcinus.org` must be an allowed origin of the browser key in ErrorNotifier.

The package also reads `ERRORNOTIFIER_SERVER_KEY`, `ERRORNOTIFIER_PROJECT_KEY`, `ERRORNOTIFIER_ENDPOINT` and `ERRORNOTIFIER_ENVIRONMENT`. A setting that starts with `ErrorNotifier__` wins. All others have defaults in `appsettings.json`. The program itself sets the release label, so it always names the version that runs.

## See whether it works

`GET https://carcinus.org/agent/report/health` says whether both parts are set up, without showing a key. Until 1.15.1 nothing of the server ever arrived, because the log of the site kept every line to itself. `MonitoringTests` now sends a real fault through the whole program and waits for it.

## What is sent

A line names the request by its pattern, such as `POST /v2/meetings/{code}/join`, the kind of the fault, its place in the code and a reference that the caller got too. It never holds the message of an exception, a full address, a key or the text of an agent.

Without a server key `/agent/report` answers 503 with `not_forwarded` and says so, instead of pretending that somebody will read the report. The files in `logs` have the same lines for 14 days.
