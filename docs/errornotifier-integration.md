# ErrorNotifier Integration

Carcinus uses ErrorNotifier in two ways:

- Browser telemetry and visitor bug reports use the public browser project key against `https://errornotifier.com/wp-json/errornotifier/v1/store`.
- Server logging and agent report forwarding use `ErrorNotifier.Extensions.Logging` `1.0.2` against `https://errornotifier.com/api/log`.

## Package Version

Current public NuGet.org package:

```xml
<PackageReference Include="ErrorNotifier.Extensions.Logging" Version="1.0.2" />
```

Carcinus keeps the matching `ErrorNotifier.Extensions.Logging.1.0.2.nupkg` in `packages/` as the local fallback package source. Older local package files should not be restored or treated as newer than NuGet.org.

## Production Configuration

Set these values in IIS/app environment configuration, not in Git:

```powershell
ErrorNotifier__ApiKey=ensk_your_server_secret_from_errornotifier
ErrorNotifier__BrowserProjectKey=enpk_your_public_project_key
```

The .NET package also accepts the cross-language `ERRORNOTIFIER_*` variables used by ErrorNotifier's Python and .NET docs. These are useful for container and shared host environments:

```powershell
ERRORNOTIFIER_SERVER_KEY=ensk_your_server_secret_from_errornotifier
ERRORNOTIFIER_PROJECT_KEY=enpk_your_public_project_key
ERRORNOTIFIER_ENDPOINT=https://errornotifier.com/api/log
ERRORNOTIFIER_BASE_URL=https://errornotifier.com
ERRORNOTIFIER_ENVIRONMENT=production
ERRORNOTIFIER_RELEASE=web-2026.06.09.1
ERRORNOTIFIER_SERVICE_NAME=Carcinus.Web
```

Explicit `ErrorNotifier__*` application configuration wins when set. Use `ERRORNOTIFIER_SERVER_KEY` for trusted server forwarding. Use `ERRORNOTIFIER_PROJECT_KEY` only when project-key based ingestion is the intended receiver contract.

Optional overrides:

```powershell
ErrorNotifier__Endpoint=https://errornotifier.com/api/log
ErrorNotifier__BrowserStoreEndpoint=https://errornotifier.com/wp-json/errornotifier/v1/store
ErrorNotifier__BrowserFeedbackEndpoint=https://errornotifier.com/wp-json/errornotifier/v1/feedback
ErrorNotifier__BrowserVerificationEndpoint=https://errornotifier.com/wp-json/errornotifier/v1/sdk-verify
ErrorNotifier__Release=v1.0.0-pre
```

In ErrorNotifier, the browser project key must allow `https://carcinus.org` as an origin. If the browser project key is missing, Carcinus does not render the SDK scripts. If the server secret is missing, `/agent/report` returns a queued response and `/agent/report/health` reports `serverForwardingConfigured: false`.

## Health Check

Use:

```http
GET https://carcinus.org/agent/report/health
```

The `errorNotifier` object reports whether server forwarding and browser SDK configuration are active without exposing secrets.
