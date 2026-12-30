# Carcinus.SiteFactory.Api

A second host for the API, without the pages of the site. It has no addresses of its own: all of them are in `Carcinus.Endpoints`, and `Carcinus.Web` serves the same ones under `/api`. Here they start with `/v2`.

It is not deployed, and the site does not need it. Live rooms, the agent network and MCP live in the memory of the site's process, so this host cannot offer them. The recommendation is to retire it. Until the owner decides, it is built and tested with everything else.

Do not create an app pool or an `/api` application for it without the owner's word and a plan.

Its settings are those of the site: `ConnectionStrings__DefaultConnection`, `Web__BaseUrl` and `Mailgun__ApiKey`.
