# src (carcinus.org)

This source tree is reserved for **carcinus.org**.

For Mike's personal site, use:
- `sites/dev.michaelkappel.com/src`

Do not mix code between these sites.

## Live Deployment

- Web publish path: `E:\Sites\Carcinus.org\Carcinus.org`
- Target API publish path: `E:\Sites\Carcinus.org\Carcinus.Api`
- IIS site: `Carcinus.org`
- IIS app pools:
  - site root uses `Carcinus.org`
  - target split API app uses `Carcinus.Api`
- Observed live state on 2026-06-08: no `Carcinus.Api` app pool, `/api` IIS application, or `E:\Sites\Carcinus.org\Carcinus.Api` target existed; live `/api` routes were served by the Web host.
- Do not create a separate `/api` IIS application or `Carcinus.Api` app pool during routine publish without explicit owner approval and a migration plan.
- If the split API app is provisioned later, mount the API publish as `/api` under the `Carcinus.org` site. In-process ASP.NET Core hosting requires the root site and `/api` to use different app pools, and `IIS APPPOOL\Carcinus.Api` needs a login plus a user in the `Carcinus` database before the API can start under IIS.
