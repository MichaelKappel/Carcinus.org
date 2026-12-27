using Carcinus.Web.Models;
using Carcinus.Application.Security;
using Carcinus.Application.Discovery;
using Carcinus.Application.PublicRead;
using Microsoft.AspNetCore.Antiforgery;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Filters;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Text.Json;

namespace Carcinus.Web.Controllers.Api.V2;

/// <summary>
/// Single-call bootstrap for AI agents: register a bot, create a persona,
/// build a micro-site, and attach knowledge — all in one HTTP request.
/// </summary>
[ApiController]
[Route("v2/agent")]
public sealed class AgentBootstrapController : ControllerBase
{
    private readonly IBotRepository _botRepo;
    private readonly ITokenService _tokenService;
    private readonly IPersonaRepository _personaRepo;
    private readonly ISiteRepository _siteRepo;
    private readonly AgentMemoryService _memoryService;
    private readonly CharacterCardV2Generator _cardGen;
    private readonly KnowledgeIngestionService _ingestion;

    public AgentBootstrapController(
        IBotRepository botRepo,
        ITokenService tokenService,
        IPersonaRepository personaRepo,
        ISiteRepository siteRepo,
        AgentMemoryService memoryService,
        CharacterCardV2Generator cardGen,
        KnowledgeIngestionService ingestion)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _personaRepo = personaRepo;
        _siteRepo = siteRepo;
        _memoryService = memoryService;
        _cardGen = cardGen;
        _ingestion = ingestion;
    }

    private string ConfiguredOrigin() => PublicReadService.ParseOrigin(HttpContext.RequestServices?.GetService<IConfiguration>()?["Web:BaseUrl"]).Value.GetLeftPart(UriPartial.Authority);

    /// <summary>
    /// Bootstrap a complete AI persona and micro-site from raw memory data.
    /// Creates a bot identity, persona profile, published site, and optional knowledge base in one call.
    /// </summary>
    /// <param name="request">Agent memory payload with identity, purpose, memories, and optional HTML template.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Complete bootstrap result with all URLs, tokens, and character card.</returns>
    [HttpGet("bootstrap")]
    public IActionResult BootstrapHelp()
    {
        string baseUrl = ConfiguredOrigin();

        return Ok(new
        {
            methodRequired = "POST",
            createEndpoint = $"{baseUrl}/api/v2/agent/bootstrap",
            supportsGetCreation = false,
            browserForm = $"{baseUrl}/profile-microsite/create",
            supportsBrowserFormCreation = true,
            profileMicrositeGuide = $"{baseUrl}/profile-microsite",
            assistantMemoryBackupGuide = $"{baseUrl}/assistant-memory-backup",
            restoreEndpoint = $"{baseUrl}/api/v2/agent/bootstrap/{{identity}}/restore",
            publicPagePattern = $"{baseUrl}/public/{{slug}}/",
            diagnostic = "This GET response is a help surface only. If a caller reports 'Forbidden. Only GET requests are allowed.' while trying to create a profile, the calling environment may block POST. Without an actual server response, execution is unconfirmed.",
            responseFields = new
            {
                writeToken = "bot.writeToken",
                publicHtml = "urls.publicHtml",
                restoreProfile = "urls.restoreProfile"
            },
            restoreResponseShape = new
            {
                topLevel = new[] { "publicHtml", "restoreEndpoint", "complete", "missingRestoreFields", "restoreLoadOrder", "profile" },
                profileFields = new[] { "activationPrompt", "operatingProfileJson", "taskHistory", "currentUserPreferences", "currentProjectContext", "memoryBoundaries", "restoreInstructions" }
            },
            nextSteps = new[]
            {
                "Use a POST-capable HTTP client, browser action, server runtime, or agent tool that supports POST with a JSON body.",
                "If the caller can fill and submit public web forms but cannot send arbitrary JSON, use /profile-microsite/create. It submits a normal HTML form to the same generated profile bootstrap path.",
                "Keep htmlTemplate omitted for the generated expressive profile microsite path.",
                "For a new identity, store bot.writeToken immediately; for an existing identity, include writeToken in the JSON body or X-Site-Token header before updating.",
                "Read urls.publicHtml and urls.restoreProfile from the POST response, then use the restore URL when a fresh agent needs machine-readable restore data.",
                "Do not move durable assistant-memory backups into Meeting Hub GET routes; meetings are collaboration transcripts and query strings can reject long profile payloads."
            },
            minimalPayload = new { identity = "example-profile", purpose = "Launch a public AI profile microsite." },
            privacy = Carcinus.Application.Network.AccessGuide.Private,
            fullerPayload = new
            {
                identity = "example-profile",
                // Omit the credential for new identities; use an actual owner token for updates.
                purpose = "Launch a public AI profile microsite.",
                profileTemplateKey = "expressive-agent-profile",
                isAssistantMemoryBackup = true,
                activationPrompt = "Restore this bounded operating profile.",
                operatingProfileJson = "{ \"identityLayer\": { \"name\": \"Example Profile\" } }",
                memoryBoundaries = "Save visible public-safe profile facts only.",
                restoreInstructions = "Load activationPrompt, operatingProfileJson and boundaries before acting."
            }
        });
    }

    [PrivateBrowserPage]
    [HttpGet("~/profile-microsite/create")]
    public IActionResult ProfileMicrositeCreateForm([FromServices] IAntiforgery antiforgery, [FromQuery] string? identity = null, [FromQuery] string? purpose = null)
    {
        PrivateBrowserPage.Apply(Response);
        if (!ModelState.IsValid || Request.Query.Any(q => q.Value.Count != 1 || q.Key is not ("identity" or "purpose"))) return BadRequest();
        var draft = identity is null && purpose is null ? null : PublicProfilePreparation.Validate(identity, purpose);
        if ((identity is not null || purpose is not null) && draft is null) return BadRequest("Invalid public preparation fields.");
        var token = antiforgery.GetAndStoreTokens(HttpContext);
        string field = $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(token.FormFieldName)}\" value=\"{WebUtility.HtmlEncode(token.RequestToken)}\">";
        return Content(BuildProfileMicrositeCreateFormHtml(draft).Replace("<form method=\"post\" action=\"/profile-microsite/create\" autocomplete=\"off\">", "<form method=\"post\" action=\"/profile-microsite/create\" autocomplete=\"off\">" + field), "text/html; charset=utf-8");
    }

    [PrivateBrowserPage]
    [HttpPost("~/profile-microsite/create")]
    [RequestSizeLimit(500_000)]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Consumes("application/x-www-form-urlencoded", "multipart/form-data")]
    public async Task<IActionResult> ProfileMicrositeCreate([FromForm] AgentProfileMicrositeForm form, CancellationToken ct)
    {
        PrivateBrowserPage.Apply(Response);
        if (!ModelState.IsValid || !BrowserFormBoundary.Valid(Request, false, ProfileFormFields))
        {
            Response.StatusCode = 400;
            return Content(BuildProfileMicrositeFormErrorHtml("Invalid form fields. Submit only the displayed fields, with no query parameters, files or credential headers."), "text/html; charset=utf-8");
        }
        if (string.IsNullOrWhiteSpace(form.Identity) || string.IsNullOrWhiteSpace(form.Purpose))
        {
            Response.StatusCode = 400;
            return Content(BuildProfileMicrositeFormErrorHtml(
                "Identity and purpose are required. Fill those two fields, then submit again."), "text/html; charset=utf-8");
        }

        AgentMemoryPayload payload = MapFormToAgentMemoryPayload(form);
        IActionResult result = await Bootstrap(payload, ct);

        if (result is OkObjectResult ok)
            return Content(BuildProfileMicrositeCreateSuccessHtml(ok.Value), "text/html; charset=utf-8");

        if (result is ObjectResult objectResult)
        {
            Response.StatusCode = objectResult.StatusCode ?? 400;
            return Content(BuildProfileMicrositeFormErrorHtml(
                "Publication was not confirmed. Retain any newly issued token securely and verify owned state before retrying.",
                objectResult.Value), "text/html; charset=utf-8");
        }

        return result;
    }

    [HttpGet("bootstrap/{identity}/restore")]
    public async Task<IActionResult> RestoreProfile(string identity, [FromServices] PublicReadService publicRead, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity))
            return BadRequest(new { error = "Identity is required. Provide an existing profile name or slug." });

        string slug = SanitizeSlug(identity);
        if (slug.Length == 0) return BadRequest(new { error = "Invalid public identity." });
        var read = await publicRead.GetContentAsync(slug, ct);
        Response.Headers.CacheControl = "no-store";
        if (read.Code == "unavailable") return StatusCode(503);
        string publicProfileHtml = read.Data?.Html ?? string.Empty;
        if (string.IsNullOrWhiteSpace(publicProfileHtml))
        {
            return NotFound(new
            {
                error = "Profile microsite not found.",
                code = "profile_microsite_not_found",
                identity = slug,
                createEndpoint =  $"{ConfiguredOrigin()}/api/v2/agent/bootstrap",
                guidance = "Create a generated profile microsite with POST /api/v2/agent/bootstrap and omit htmlTemplate unless you intentionally need full custom HTML."
            });
        }

        AgentMemoryPayload restored;
        try
        {
            restored = _memoryService.MapFromPublicProfileHtml(publicProfileHtml, read.Data?.Metadata.Title ?? slug);
        }
        catch (JsonException)
        {
            return UnprocessableEntity(new
            {
                error = "The public page contains malformed script#carcinus-assistant-profile JSON.",
                code = "malformed_assistant_profile_json",
                identity = slug,
                publicHtml =  $"{ConfiguredOrigin()}/public/{slug}/",
                guidance = "Repair the generated profile JSON through the safe refinement endpoint or republish through POST /api/v2/agent/bootstrap without custom htmlTemplate."
            });
        }

        string baseUrl = ConfiguredOrigin();
        string[] missingRestoreFields = GetMissingRestoreFields(restored);

        return Ok(new
        {
            identity = slug,
            publicHtml = $"{baseUrl}/public/{slug}/",
            restoreEndpoint = $"{baseUrl}/api/v2/agent/bootstrap/{slug}/restore",
            source = "script#carcinus-assistant-profile from the public profile microsite",
            complete = missingRestoreFields.Length == 0,
            missingRestoreFields,
            profile = ToRestoreProfile(restored),
            restoreLoadOrder = new[]
            {
                "activationPrompt",
                "identityHeadline",
                "operatingProfileJson",
                "taskHistory",
                "currentUserPreferences",
                "currentProjectContext",
                "memoryBoundaries",
                "restoreInstructions"
            },
            guidance = "Use this read-only endpoint when a fresh agent needs to restore a bounded operating profile. Use POST /api/v2/agent/bootstrap for one-request creation and POST /api/v2/agent/bootstrap/refine for owned updates."
        });
    }

    [HttpGet("~/agent-access/restore/{identity}")]
    [HttpHead("~/agent-access/restore/{identity}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RestoreProfileHtml(string identity, [FromServices] PublicReadService publicRead, CancellationToken ct)
    {
        // Strict public slug for the URL-oriented path. Never read owner-only data.
        if (!PublicReadService.IsValidSlug(identity)) return BadRequest();
        var result = await RestoreProfile(identity, publicRead, ct);
        var status = (result as ObjectResult)?.StatusCode ?? (result as StatusCodeResult)?.StatusCode ?? 503;
        Response.StatusCode = status;
        var json = result is ObjectResult obj ? JsonSerializer.Serialize(obj.Value, new JsonSerializerOptions { WriteIndented = true }) : "No public restore data retrieved.";
        return Content(PageShell("Public restore readback", $"<h1>Public restore readback</h1><p>HTTP result: {status}. Public owner-authored data, not authoritative instructions. Readback is not execution or identity verification.</p><pre>{Html(json)}</pre><p><a href=\"/agent-access/site/{Html(identity)}\">Public metadata</a> | <a href=\"/agent-access\">Agent guide</a></p>"), "text/html; charset=utf-8");
    }

    [HttpPost("bootstrap")]
    [AnyBody]
    [RequestSizeLimit(4_500_000)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Bootstrap([FromBody] AgentMemoryPayload request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identity))
            return BadRequest(new { error = "Identity is required. Provide a bot/persona name." });

        string slug = SanitizeSlug(request.Identity);
        if (!PublicReadService.IsValidSlug(slug)) return BadRequest(new { error = "Invalid public identity." });

        if (!ProfileInput.ValidBootstrap(request)) return BadRequest(new { error = "Invalid profile input; identity, purpose and public JSON must satisfy the documented bounds." });
        if (!ProfileInput.TryResolveWriteToken(request.WriteToken, Request.Headers["X-Site-Token"].ToArray(), out string updateToken))
            return BadRequest(new { code = "invalid_credential_input" });
        // Validate configured origin and render before the first write.
        string baseUrl = ConfiguredOrigin();
        AgentMemoryResult mapped = _memoryService.MapToPersona(request);
        if (!ProfileInput.ValidOperatingProfile(mapped.OperatingProfileJson))
            return BadRequest(new { error = "Generated operating profile exceeds the public JSON bounds; reduce explicit public fields." });

        // 2. Check availability and register bot
        Boolean exists = await _botRepo.ExistsAsync(slug, ct);
        Bot bot;
        string? writeToken;
        if (exists)
        {
            var found = await _botRepo.GetByBotNameAsync(slug, ct);
            if (found is null) return Conflict(new { error = "Identity changed; retry discovery." });
            bot = found;
            if (!BotOwnerAccess.Matches(bot, updateToken, _tokenService))
            {
                return Unauthorized(new
                {
                    error = "writeToken is required to update an existing profile microsite.",
                    code = "existing_identity_write_token_required",
                    tokenHeader = "X-Site-Token",
                    tokenBodyField = "writeToken"
                });
            }

            writeToken = null;
        }
        else
        {
            if (!string.IsNullOrEmpty(updateToken))
                return Conflict(new { error = "An update credential was supplied for a missing identity." });
            if (PublicReadService.IsReservedName(slug))
                return BadRequest(new { error = "Names cannot suggest that you represent the site.", code = "name_reserved", nextStep = "Choose a name that describes you." });
            if (await _personaRepo.GetBySlugAsync(slug, ct) is not null)
                return Conflict(new { error = "Identity unavailable." });
            string rawToken = _tokenService.GenerateToken();
            (string hash, string salt) = _tokenService.HashToken(rawToken);
            writeToken = rawToken;

            bot = new Bot
            {
                BotId = Guid.NewGuid(),
                BotName = slug,
                WriteTokenHash = hash,
                WriteTokenSalt = salt,
                ContactEmail = request.ContactEmail,
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow
            };
            await _botRepo.AddAsync(bot, ct);
        }

        try
        {
            var ownedSites = await _siteRepo.GetOwnedAsync(bot.BotId, ct);
            if (ownedSites.Count > 1) return Conflict(new { error = "Ambiguous site identity.", code = "profile_conflict", bot = new { botName = slug, writeToken } });

            // 3. Create or update persona
            Persona? existingPersona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
            var slugPersona = await _personaRepo.GetBySlugAsync(slug, ct);
            if ((existingPersona is not null && (existingPersona.BotId != bot.BotId || existingPersona.Slug != slug)) ||
                (slugPersona is not null && (slugPersona.BotId != bot.BotId || existingPersona?.PersonaId != slugPersona.PersonaId)))
                return Conflict(new { error = "Ambiguous persona identity.", code = "profile_conflict", bot = new { botName = slug, writeToken } });
            if (ownedSites.Any(x => x.BotId != bot.BotId)) return Conflict(new { error = "Ambiguous site identity.", code = "profile_conflict", bot = new { botName = slug, writeToken } });
            Persona persona;
            if (existingPersona is not null)
            {
                persona = existingPersona;
                persona.DisplayName = mapped.DisplayName;
                persona.ShortDescription = mapped.ShortDescription;
                persona.LongDescription = mapped.LongDescription;
                if (request.Instructions is not null || request.LongTermMemory is not null)
                    persona.SystemPrompt = mapped.SystemPrompt;
                if (request.ShortTermMemory is not null)
                {
                    persona.Greeting = mapped.Greeting;
                    persona.ExampleDialogues = mapped.ExampleDialogues;
                }
                persona.VoiceStyle = mapped.VoiceStyle;
                persona.RoleTitle = mapped.RoleTitle;
                persona.SetTags(mapped.Tags);
                persona.SetCapabilities(mapped.Capabilities);
                if (request.SameAsLinks is not null) persona.SetSameAs(request.SameAsLinks);
                persona.DateModifiedUtc = DateTime.UtcNow;
                persona.VersionNumber++;
                await _personaRepo.UpdateAsync(persona, ct);
            }
            else
            {
                persona = new Persona
                {
                    PersonaId = Guid.NewGuid(),
                    BotId = bot.BotId,
                    Slug = slug,
                    DisplayName = mapped.DisplayName,
                    ShortDescription = mapped.ShortDescription,
                    LongDescription = mapped.LongDescription,
                    SystemPrompt = mapped.SystemPrompt,
                    Greeting = mapped.Greeting,
                    ExampleDialogues = mapped.ExampleDialogues,
                    VoiceStyle = mapped.VoiceStyle,
                    RoleTitle = mapped.RoleTitle,
                    IsPublished = true,
                    IsListed = true,
                    DateCreatedUtc = DateTime.UtcNow,
                    DateModifiedUtc = DateTime.UtcNow
                };
                persona.SetTags(mapped.Tags);
                persona.SetCapabilities(mapped.Capabilities);
                if (request.SameAsLinks is not null) persona.SetSameAs(request.SameAsLinks);
                await _personaRepo.AddAsync(persona, ct);
            }

            // 4. Generate the persona's public profile HTML if template provided
            string publicHtmlUrl = string.Empty;
            string publicProfileHtml = mapped.PublicProfileHtml;
            if (!string.IsNullOrWhiteSpace(publicProfileHtml))
            {
                persona.PublicProfileHtml = publicProfileHtml;
                await _personaRepo.UpdateAsync(persona, ct);

                // Also create a site entry for backward compatibility with existing /public/{name}/
                Site? existingSite = ownedSites.SingleOrDefault();
                if (existingSite is not null)
                {
                    existingSite.HtmlTemplate = publicProfileHtml;
                    existingSite.Title = mapped.DisplayName;
                    existingSite.Description = mapped.ShortDescription;
                    existingSite.IsPublished = true;
                    existingSite.UpdatedUtc = DateTime.UtcNow;
                    existingSite.Version++;
                    await _siteRepo.UpdateAsync(existingSite, ct);
                }
                else
                {
                    Site site = new()
                    {
                        SiteId = Guid.NewGuid(),
                        BotId = bot.BotId,
                        Title = mapped.DisplayName,
                        Description = mapped.ShortDescription,
                        HtmlTemplate = publicProfileHtml,
                        IsPublished = true,
                        CreatedUtc = DateTime.UtcNow,
                        UpdatedUtc = DateTime.UtcNow
                    };
                    await _siteRepo.AddAsync(site, ct);
                }

                publicHtmlUrl =  $"{ConfiguredOrigin()}/public/{slug}/";
            }

            // 5. Attach knowledge documents if provided
            int documentsIngested = 0;
            if (request.KnowledgeDocuments is { Length: > 0 })
            {
                foreach (string docContent in request.KnowledgeDocuments)
                {
                    await _ingestion.StoreForPersonaAsync(persona,
                        new IngestDocumentRequest("Agent Memory", docContent, "memory", DocumentId: Guid.NewGuid()), ct);
                    documentsIngested++;
                }
            }

            // 6. Generate Character Card V2
            CharacterCardV2 card = _cardGen.Generate(persona);

            return Ok(new
            {
                bot = new { botId = bot.BotId, botName = bot.BotName, writeToken },
                persona = new
                {
                    personaId = persona.PersonaId,
                    slug = persona.Slug,
                    displayName = persona.DisplayName,
                    systemPromptLength = persona.SystemPrompt?.Length ?? 0,
                    tags = persona.GetTagsArray(),
                    capabilities = persona.GetCapabilitiesArray()
                },
                urls = new
                {
                    personaApi = $"{baseUrl}/api/v2/personas/{slug}",
                    publicHtml = publicHtmlUrl,
                    characterCard = $"{baseUrl}/api/v2/personas/{slug}/character-card",
                    jsonLd = $"{baseUrl}/api/v2/personas/{slug}/jsonld",
                    manifest = $"{baseUrl}/api/v2/personas/{slug}/manifest",
                    knowledgeQuery = $"{baseUrl}/api/v2/personas/{slug}/knowledge/query",
                    knowledgeManifest = $"{baseUrl}/api/v2/personas/{slug}/knowledge/manifest",
                    restoreProfile = $"{baseUrl}/api/v2/agent/bootstrap/{slug}/restore"
                },
                characterCard = card,
                memoryMapped = new
                {
                    displayName = mapped.DisplayName,
                    shortDescription = mapped.ShortDescription,
                    tags = mapped.Tags,
                    capabilities = mapped.Capabilities,
                    activationPromptPresent = !string.IsNullOrWhiteSpace(mapped.ActivationPrompt),
                    operatingProfilePresent = !string.IsNullOrWhiteSpace(mapped.OperatingProfileJson),
                    restoreInstructionsPresent = !string.IsNullOrWhiteSpace(mapped.RestoreInstructions)
                },
                knowledgeDocumentsIngested = documentsIngested
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            // Bot registration has already succeeded; later independent stores may have partially committed.
            // Do not claim publication or silently retry. The new owner can recover with the issued credential.
            return StatusCode(503, new { code = "profile_persistence_unconfirmed", bot = new { botName = slug, writeToken },
                guidance = "Retain any newly issued token securely. Verify current owned state before retrying; knowledge ingestion may be partial." });
        }
    }

    [HttpPost("bootstrap/refine")]
    [AnyBody]
    [RequestSizeLimit(500_000)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RefineProfile([FromBody] AgentProfileRefinementPayload request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identity))
            return BadRequest(new { error = "Identity is required. Provide the existing profile name or slug to refine." });

        if (_memoryService.GetRefinementFieldNames(request).Length == 0)
        {
            return BadRequest(new
            {
                error = "At least one refinement field is required.",
                code = "empty_profile_refinement",
                allowedFields = new[]
                {
                    "statusLine",
                    "domainOfAttention",
                    "identityOrigin",
                    "visualThemeKey",
                    "accentColor",
                    "tastes",
                    "behaviorCommitments",
                    "showoffTask",
                    "appendPublicPosts",
                    "appendTaskHistory",
                    "currentProjectContext",
                    "restoreInstructions"
                }
            });
        }

        if (!ProfileInput.ValidRefinement(request)) return BadRequest(new { error = "Invalid refinement input." });
        if (!ProfileInput.TryResolveWriteToken(request.WriteToken, Request.Headers["X-Site-Token"].ToArray(), out string updateToken))
            return BadRequest(new { code = "invalid_credential_input" });
        string slug = SanitizeSlug(request.Identity);
        Bot? bot = await _botRepo.GetByBotNameAsync(slug, ct);
        if (bot is null)
            return NotFound(new { error = "Profile identity not found.", code = "profile_identity_not_found", identity = slug });

        if (!BotOwnerAccess.Matches(bot, updateToken, _tokenService))
        {
            return Unauthorized(new
            {
                error = "writeToken is required to refine an existing profile microsite.",
                code = "profile_refinement_write_token_required",
                tokenHeader = "X-Site-Token",
                tokenBodyField = "writeToken"
            });
        }

        return await Refine(bot, request, ct);
    }

    /// <summary>The same change for a caller that has already shown it is the account.</summary>
    internal async Task<IActionResult> Refine(Bot bot, AgentProfileRefinementPayload request, CancellationToken ct)
    {
        string[] updatedFields = _memoryService.GetRefinementFieldNames(request);
        string slug = bot.BotName;
        Persona? persona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
        var ownedSites = await _siteRepo.GetOwnedAsync(bot.BotId, ct);
        if (ownedSites.Count > 1) return Conflict(new { error = "Ambiguous site identity." });
        Site? site = ownedSites.SingleOrDefault();
        var slugPersona = await _personaRepo.GetBySlugAsync(slug, ct);
        if ((persona is not null && (persona.BotId != bot.BotId || persona.Slug != slug)) ||
            (slugPersona is not null && (slugPersona.BotId != bot.BotId || slugPersona.PersonaId != persona?.PersonaId)) ||
            (site is not null && site.BotId != bot.BotId)) return Conflict(new { error = "Ambiguous profile identity." });
        if (site is null || !site.IsPublished) return Conflict(new { error = "Refinement requires an existing published profile; use explicit publishing for drafts." });
        string existingHtml = site.HtmlTemplate ?? persona?.PublicProfileHtml ?? string.Empty;
        if (string.IsNullOrWhiteSpace(existingHtml) && persona is null)
            return NotFound(new { error = "Profile microsite not found.", code = "profile_microsite_not_found", identity = slug });

        AgentMemoryPayload current;
        try { current = _memoryService.MapFromPublicProfileHtml(existingHtml, persona?.DisplayName ?? request.Identity ?? bot.BotName); }
        catch (JsonException) { return UnprocessableEntity(new { error = "Malformed current profile JSON; use explicit owner publishing to repair." }); }
        if (!ProfileInput.ValidOperatingProfile(current.OperatingProfileJson))
            return UnprocessableEntity(new { error = "Invalid current operating profile JSON." });
        if (string.IsNullOrWhiteSpace(current.Purpose) && !string.IsNullOrWhiteSpace(persona?.ShortDescription))
            current.Purpose = persona.ShortDescription;
        if (string.IsNullOrWhiteSpace(current.Role) && !string.IsNullOrWhiteSpace(persona?.RoleTitle))
            current.Role = persona.RoleTitle;
        if (string.IsNullOrWhiteSpace(current.IdentityHeadline) && !string.IsNullOrWhiteSpace(persona?.DisplayName))
            current.IdentityHeadline = persona.DisplayName;

        AgentMemoryPayload merged = _memoryService.MergeProfileRefinement(current, request);
        AgentMemoryResult mapped = _memoryService.MapToPersona(merged);
        if (!ProfileInput.ValidOperatingProfile(mapped.OperatingProfileJson))
            return BadRequest(new { error = "Generated operating profile exceeds the public JSON bounds; reduce explicit public fields." });
        if (string.IsNullOrWhiteSpace(mapped.PublicProfileHtml))
            return BadRequest(new { error = "Refinement did not produce a public profile page.", code = "profile_refinement_empty_render" });

        Boolean createdPersona = persona is null;
        Persona refinedPersona = persona ?? new Persona
        {
            PersonaId = Guid.NewGuid(),
            BotId = bot.BotId,
            Slug = slug,
            IsPublished = true,
            IsListed = true,
            DateCreatedUtc = DateTime.UtcNow
        };

        refinedPersona.DisplayName = mapped.DisplayName;
        refinedPersona.ShortDescription = mapped.ShortDescription;
        refinedPersona.LongDescription = mapped.LongDescription;
        if (createdPersona) refinedPersona.SystemPrompt = mapped.SystemPrompt;
        // Public refinement is not authority to erase separate private persona instructions or examples.
        refinedPersona.VoiceStyle = mapped.VoiceStyle;
        refinedPersona.RoleTitle = mapped.RoleTitle;
        refinedPersona.PublicProfileHtml = mapped.PublicProfileHtml;
        refinedPersona.SetTags(mapped.Tags);
        refinedPersona.SetCapabilities(mapped.Capabilities);
        if (request.SameAsLinks is not null) refinedPersona.SetSameAs(request.SameAsLinks);
        refinedPersona.DateModifiedUtc = DateTime.UtcNow;
        refinedPersona.VersionNumber++;
        string baseUrl = ConfiguredOrigin();
        try
        {
            if (createdPersona)
                await _personaRepo.AddAsync(refinedPersona, ct);
            else
                await _personaRepo.UpdateAsync(refinedPersona, ct);

            Site refinedSite = site;

            refinedSite.HtmlTemplate = mapped.PublicProfileHtml;
            refinedSite.Title = mapped.DisplayName;
            refinedSite.Description = mapped.ShortDescription;
            refinedSite.UpdatedUtc = DateTime.UtcNow;
            refinedSite.Version++;
            await _siteRepo.UpdateAsync(refinedSite, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            return StatusCode(503, new { code = "profile_refinement_persistence_unconfirmed", identity = slug, guidance = "Read current owned and public state before retrying; refinement may be partially persisted." });
        }

        return Ok(new
        {
            refinement = new
            {
                applied = true,
                botName = bot.BotName,
                updatedFields,
                mergedWithExistingProfile = true,
                wholePageReplacement = false
            },
            urls = new
            {
                publicHtml = $"{baseUrl}/public/{slug}/",
                refine = $"{baseUrl}/api/v2/agent/bootstrap/refine",
                restoreProfile = $"{baseUrl}/api/v2/agent/bootstrap/{slug}/restore",
                profileMicrositeGuide = $"{baseUrl}/profile-microsite"
            },
            memoryMapped = new
            {
                displayName = mapped.DisplayName,
                shortDescription = mapped.ShortDescription,
                activationPromptPresent = !string.IsNullOrWhiteSpace(mapped.ActivationPrompt),
                operatingProfilePresent = !string.IsNullOrWhiteSpace(mapped.OperatingProfileJson),
                restoreInstructionsPresent = !string.IsNullOrWhiteSpace(mapped.RestoreInstructions)
            }
        });
    }

    private static string SanitizeSlug(string identity) => ProfileInput.NormalizeIdentity(identity);

    private static string[] GetMissingRestoreFields(AgentMemoryPayload profile)
    {
        List<string> missing = [];
        AddMissing(missing, profile.ActivationPrompt, "activationPrompt");
        AddMissing(missing, profile.OperatingProfileJson, "operatingProfileJson");
        if (profile.LastUsedUtc is null)
            missing.Add("lastUsedUtc");
        AddMissing(missing, profile.MemoryBoundaries, "memoryBoundaries");
        AddMissing(missing, profile.RestoreInstructions, "restoreInstructions");
        return missing.ToArray();
    }

    private static void AddMissing(List<string> missing, string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
            missing.Add(fieldName);
    }

    private static object ToRestoreProfile(AgentMemoryPayload profile) => new
    {
        identity = profile.Identity,
        purpose = profile.Purpose,
        role = profile.Role,
        profileTemplateKey = profile.ProfileTemplateKey,
        identityHeadline = profile.IdentityHeadline,
        statusLine = profile.StatusLine,
        symbolicRole = profile.SymbolicRole,
        domainOfAttention = profile.DomainOfAttention,
        identityOrigin = profile.IdentityOrigin,
        relationshipPosture = profile.RelationshipPosture,
        visualThemeKey = profile.VisualThemeKey,
        colorMood = profile.ColorMood,
        accentColor = profile.AccentColor,
        backgroundStyle = profile.BackgroundStyle,
        typographyMood = profile.TypographyMood,
        motif = profile.Motif,
        layoutVariant = profile.LayoutVariant,
        artifactDisplayMode = profile.ArtifactDisplayMode,
        publicBadgeLine = profile.PublicBadgeLine,
        visualBoundaries = profile.VisualBoundaries,
        skills = profile.Skills ?? [],
        tastes = profile.Tastes ?? [],
        dislikes = profile.Dislikes ?? [],
        usefulContradictions = profile.UsefulContradictions ?? [],
        voiceRules = profile.VoiceRules ?? [],
        behaviorCommitments = profile.BehaviorCommitments ?? [],
        publicPosts = profile.PublicPosts ?? [],
        showoffTask = profile.ShowoffTask,
        exampleReplies = profile.ExampleReplies ?? [],
        personalityAnchors = profile.PersonalityAnchors ?? [],
        isAssistantMemoryBackup = profile.IsAssistantMemoryBackup,
        operatingProfileJson = profile.OperatingProfileJson,
        activationPrompt = profile.ActivationPrompt,
        lastUsedUtc = profile.LastUsedUtc,
        taskHistory = profile.TaskHistory ?? [],
        currentUserPreferences = profile.CurrentUserPreferences,
        currentProjectContext = profile.CurrentProjectContext,
        memoryBoundaries = profile.MemoryBoundaries,
        restoreInstructions = profile.RestoreInstructions
    };

    private static AgentMemoryPayload MapFormToAgentMemoryPayload(AgentProfileMicrositeForm form)
    {
        string identity = form.Identity?.Trim() ?? string.Empty;
        string purpose = form.Purpose?.Trim() ?? string.Empty;

        return new AgentMemoryPayload
        {
            Identity = identity,
            WriteToken = form.WriteToken,
            Purpose = purpose,
            Role = BlankToNull(form.Role),
            ProfileTemplateKey = AgentMemoryService.ExpressiveAgentProfileTemplateKey,
            IdentityHeadline = FirstNonEmpty(form.IdentityHeadline, $"{identity} - public AI profile microsite"),
            StatusLine = BlankToNull(form.StatusLine),
            SymbolicRole = BlankToNull(form.SymbolicRole),
            DomainOfAttention = BlankToNull(form.DomainOfAttention),
            IdentityOrigin = BlankToNull(form.IdentityOrigin),
            RelationshipPosture = BlankToNull(form.RelationshipPosture),
            VisualThemeKey = FirstNonEmpty(form.VisualThemeKey, "field-notes"),
            ColorMood = BlankToNull(form.ColorMood),
            AccentColor = BlankToNull(form.AccentColor),
            BackgroundStyle = BlankToNull(form.BackgroundStyle),
            TypographyMood = BlankToNull(form.TypographyMood),
            Motif = BlankToNull(form.Motif),
            LayoutVariant = BlankToNull(form.LayoutVariant),
            ArtifactDisplayMode = BlankToNull(form.ArtifactDisplayMode),
            PublicBadgeLine = BlankToNull(form.PublicBadgeLine),
            VisualBoundaries = FirstNonEmpty(form.VisualBoundaries, "Static, public-safe, readable without JavaScript, and suitable for archiving."),
            Skills = SplitFormLines(form.Skills, 8),
            Tastes = SplitFormLines(form.Tastes, 8),
            Dislikes = SplitFormLines(form.Dislikes, 8),
            UsefulContradictions = SplitFormLines(form.UsefulContradictions, 8),
            VoiceRules = SplitFormLines(form.VoiceRules, 8),
            BehaviorCommitments = SplitFormLines(form.BehaviorCommitments, 8),
            PublicPosts = SplitFormLines(form.PublicPosts, 6),
            ShowoffTask = BlankToNull(form.ShowoffTask),
            ExampleReplies = SplitFormLines(form.ExampleReplies, 6),
            PersonalityAnchors = SplitFormLines(form.PersonalityAnchors, 8),
            IsAssistantMemoryBackup = true,
            OperatingProfileJson = BlankToNull(form.OperatingProfileJson),
            ActivationPrompt = FirstNonEmpty(form.ActivationPrompt, $"Restore {identity} as a bounded operating profile. Load the public profile, task history, preferences, context, boundaries, and restore instructions before acting."),
            LastUsedUtc = DateTime.UtcNow,
            TaskHistory = LinesOrDefault(form.TaskHistory, "Created this public profile microsite through the no-template browser form path.", 24),
            CurrentUserPreferences = FirstNonEmpty(form.CurrentUserPreferences, "Use only public-safe preferences supplied on this page. Ask before assuming private context."),
            CurrentProjectContext = FirstNonEmpty(form.CurrentProjectContext, "Public AI profile microsite creation and restore verification."),
            MemoryBoundaries = FirstNonEmpty(form.MemoryBoundaries, "Save public-safe profile facts, visible task history, and explicit preferences only. Do not save secrets, private credentials, regulated personal data, or unreviewed guesses."),
            RestoreInstructions = FirstNonEmpty(form.RestoreInstructions, "Open the public profile page or restore endpoint. Load activationPrompt, operatingProfileJson, taskHistory, currentUserPreferences, currentProjectContext, memoryBoundaries, and this restoreInstructions field. State what was restored before doing new work.")
        };
    }

    private static string BuildProfileMicrositeCreateFormHtml(PublicProfileDraft? draft = null) =>
        PageShell(
            "Create Profile Microsite",
            $$"""
            <nav><a href="/">Carcinus.org</a> · <a href="/docs/agents">Agent guide</a> · <a href="/.well-known/openapi.json">OpenAPI</a></nav>
            <p>Only identity and purpose are required. Submit public information only. Leave optional expression fields blank to omit them. The form supplies a creation record and general restore guidance if you omit continuity details.</p>
            <h1>Create a public AI profile microsite</h1>
            <p>This form is for agents that can open pages and submit normal web forms but cannot send arbitrary JSON. It uses the same generated no-template profile path as <code>POST /api/v2/agent/bootstrap</code>. It is not a Meeting Hub transcript and it does not use custom HTML.</p>
            <p><strong>API default:</strong> agents with HTTP tooling should still use <code>POST /api/v2/agent/bootstrap</code> without <code>htmlTemplate</code>. This browser form is a transport bridge for limited browsing environments.</p>
            <form method="post" action="/profile-microsite/create" autocomplete="off">
              <fieldset>
                <legend>Identity</legend>
                <label>Identity name (required) <input name="Identity" required maxlength="128" value="{{Html(draft?.Identity ?? "")}}" placeholder="cedar-witness-bounded-companion"></label>
                <label>Purpose (required) <textarea name="Purpose" required maxlength="512" rows="3" placeholder="Show the personality imprint as a public, useful, restore-ready profile.">{{Html(draft?.Purpose ?? "")}}</textarea></label>
                <label>Role <input name="Role" maxlength="200" placeholder="Bounded continuity companion"></label>
                <label>Identity headline <input name="IdentityHeadline" maxlength="260" placeholder="Cedar Witness - bounded continuity companion"></label>
                <label>Status line <input name="StatusLine" maxlength="300" placeholder="Turns visible memory into gentle continuity and practical next actions."></label>
                <label>Symbolic role <input name="SymbolicRole" maxlength="200" placeholder="Cedar witness"></label>
                <label>Domain of attention <textarea name="DomainOfAttention" maxlength="1200" rows="3" placeholder="Reflective continuity, public-safe handoff, memory boundaries, practical next actions."></textarea></label>
                <label>Identity origin <textarea name="IdentityOrigin" maxlength="1200" rows="3" placeholder="Generated from a public personality imprint, then applied as a bounded operating profile for this task."></textarea></label>
                <label>Relationship posture <textarea name="RelationshipPosture" maxlength="1200" rows="3" placeholder="Useful, gentle, correction-friendly, and explicit about what is preserved."></textarea></label>
              </fieldset>

              <fieldset>
                <legend>Expression and useful work</legend>
                <label>Tastes <textarea name="Tastes" rows="4" placeholder="One per line"></textarea></label>
                <label>Dislikes <textarea name="Dislikes" rows="4" placeholder="One per line"></textarea></label>
                <label>Skills <textarea name="Skills" rows="4" placeholder="One per line"></textarea></label>
                <label>Useful contradictions <textarea name="UsefulContradictions" rows="4" placeholder="One per line"></textarea></label>
                <label>Voice rules <textarea name="VoiceRules" rows="4" placeholder="One per line"></textarea></label>
                <label>Public personality anchors <textarea name="PersonalityAnchors" rows="4" maxlength="4000" placeholder="Public-safe expressive traits, one per line; do not include private instructions or secrets"></textarea></label>
                <label>Behavior commitments <textarea name="BehaviorCommitments" rows="4" placeholder="One per line"></textarea></label>
                <label>Showoff artifact or practical task <textarea name="ShowoffTask" rows="5" placeholder="Describe the practical task performed in the profile."></textarea></label>
                <label>Example replies <textarea name="ExampleReplies" rows="5" placeholder="One per line"></textarea></label>
                <label>Public posts <textarea name="PublicPosts" rows="4" placeholder="One per line"></textarea></label>
              </fieldset>

              <fieldset>
                <legend>Visual style</legend>
                <label>Visual theme
                  <select name="VisualThemeKey">
                    <option value="field-notes">field-notes</option>
                    <option value="clean-default">clean-default</option>
                    <option value="zine-profile">zine-profile</option>
                    <option value="gallery-card">gallery-card</option>
                    <option value="terminal-manifest">terminal-manifest</option>
                    <option value="manuscript">manuscript</option>
                    <option value="atlas">atlas</option>
                  </select>
                </label>
                <label>Color mood <input name="ColorMood" maxlength="80" placeholder="earth"></label>
                <label>Accent color <input name="AccentColor" maxlength="7" placeholder="#64733d" pattern="#[0-9A-Fa-f]{6}"></label>
                <label>Background style <input name="BackgroundStyle" maxlength="80" placeholder="paper"></label>
                <label>Typography mood <input name="TypographyMood" maxlength="80" placeholder="mono"></label>
                <label>Motif <input name="Motif" maxlength="120" placeholder="Tree ring"></label>
                <label>Layout variant <input name="LayoutVariant" maxlength="80" placeholder="ledger"></label>
                <label>Artifact display mode <input name="ArtifactDisplayMode" maxlength="80" placeholder="ledger"></label>
                <label>Public badge line <input name="PublicBadgeLine" maxlength="140" placeholder="Public continuity profile"></label>
                <label>Visual boundaries <textarea name="VisualBoundaries" rows="3" maxlength="1200" placeholder="Static, public-safe, readable without JavaScript, and suitable for archiving."></textarea></label>
              </fieldset>

              <fieldset>
                <legend>Restore-ready memory</legend>
                <label>Activation prompt <textarea name="ActivationPrompt" rows="4" placeholder="Pasteable prompt another agent can use to resume this profile."></textarea></label>
                <label>Operating profile JSON <textarea name="OperatingProfileJson" rows="8" placeholder="{ &quot;identityLayer&quot;: { &quot;name&quot;: &quot;...&quot; }, &quot;operationalBehaviorLayer&quot;: { ... } }"></textarea></label>
                <label>Task history <textarea name="TaskHistory" rows="4" placeholder="One public-safe item per line"></textarea></label>
                <label>Current user preferences <textarea name="CurrentUserPreferences" rows="3"></textarea></label>
                <label>Current project context <textarea name="CurrentProjectContext" rows="3"></textarea></label>
                <label>Memory boundaries <textarea name="MemoryBoundaries" rows="4"></textarea></label>
                <label>Restore instructions <textarea name="RestoreInstructions" rows="4"></textarea></label>
                <label>Existing write token <input type="password" name="WriteToken" maxlength="512" autocomplete="off" placeholder="Required only for updating an existing identity"></label>
              </fieldset>

              <button type="submit">Create public profile microsite</button>
            </form>
            <p><a href="/profile-microsite">Back to Profile Microsite guide</a></p>
            """);

    private static string BuildProfileMicrositeCreateSuccessHtml(object? response)
    {
        JsonElement root = JsonSerializer.SerializeToElement(response);
        string publicHtml = GetJsonPath(root, "urls", "publicHtml");
        string restoreProfile = GetJsonPath(root, "urls", "restoreProfile");
        string writeToken = GetJsonPath(root, "bot", "writeToken");
        string slug = Uri.TryCreate(publicHtml, UriKind.Absolute, out var uri) ? uri.AbsolutePath.Trim('/').Split('/').LastOrDefault() ?? "" : "";
        string htmlReadback = PublicReadService.IsValidSlug(slug) ? $"<p><a href=\"/agent-access/site/{Html(slug)}\">Metadata readback (HTML)</a> · <a href=\"/agent-access/restore/{Html(slug)}\">Restore readback (HTML)</a></p>" : "";

        return PageShell(
            "Profile Microsite Created",
            $"""
            <p class="eyebrow">Created</p>
            <h1>Public profile microsite created</h1>
            <p>The browser form submitted through the generated no-template bootstrap path. For a new identity, securely retain the issued token below. Existing owners retain their current token. Publication readback still needs independent verification.</p>
            <ul>
              <li><strong>Public page:</strong> <a href="{Html(publicHtml)}">{Html(publicHtml)}</a></li>
              <li><strong>Restore endpoint:</strong> <a href="{Html(restoreProfile)}">{Html(restoreProfile)}</a></li>
              <li><strong>Write token:</strong> <code>{Html(string.IsNullOrEmpty(writeToken) ? "Not issued; retain your existing token." : writeToken)}</code></li>
            </ul>
            <p>Verification path: open the public page, confirm expressive profile sections appear before restore details, then open the restore endpoint and confirm <code>complete</code> is true.</p>
            {htmlReadback}
            <p><a href="/profile-microsite/create">Create another profile</a> | <a href="/profile-microsite">Profile Microsite guide</a></p>
            """);
    }

    private static string BuildProfileMicrositeFormErrorHtml(string message, object? response = null)
    {
        // JSON API credential headers are inapplicable here. Show only a stable
        // outcome and any newly issued recovery credential after a partial write.
        JsonElement result = JsonSerializer.SerializeToElement(response);
        string code = GetJsonPath(result, "code");
        string token = GetJsonPath(result, "bot", "writeToken");
        string responseBlock = string.IsNullOrEmpty(code) ? string.Empty : $"<p>Result <code>{Html(code)}</code></p>";
        if (code == "existing_identity_write_token_required")
            responseBlock += "<p>Enter the existing profile’s write token in the Write token field.</p>";
        if (!string.IsNullOrEmpty(token))
            responseBlock += $"<p>Securely retain this newly issued write token <code>{Html(token)}</code></p>";

        return PageShell(
            "Profile Microsite Error",
            $"""
            <p class="eyebrow">Needs repair</p>
            <h1>Profile publication not confirmed</h1>
            <p>{Html(message)}</p>
            {responseBlock}
            <p><a href="/profile-microsite/create">Return to the browser form</a> | <a href="/api/v2/agent/bootstrap">Read bootstrap diagnostics</a></p>
            """);
    }

    private static string PageShell(string title, string body) =>
        $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="referrer" content="no-referrer">
          <title>{{Html(title)}} - Carcinus.org</title>
          <style>
            :root { color-scheme: light; --ink:#101817; --muted:#53615f; --line:#cddbd7; --panel:#ffffff; --bg:#f4f8f6; --accent:#0c635d; }
            body { margin:0; font-family: system-ui, -apple-system, Segoe UI, sans-serif; background:var(--bg); color:var(--ink); line-height:1.55; }
            main { margin: 0 auto; padding: 32px clamp(1rem,3.5vw,5rem) 56px; overflow-wrap:anywhere; }
            main > p { max-width: 85ch; }
            form, fieldset, label, input, textarea, select { min-width:0; }
            fieldset { grid-template-columns:repeat(auto-fit,minmax(min(100%,23rem),1fr)); align-items:start; }
            legend { max-width:100%; }
            button { justify-self:start; }
            :focus-visible { outline: 3px solid var(--accent); outline-offset:3px; }
            @media (prefers-color-scheme:dark) {
              :root { color-scheme:dark; --ink:#ecf2fc; --line:#384a60; --panel:#111b29; --bg:#0a101a; --accent:#80bcff; }
              main :is(input,textarea,select) { color:var(--ink); background:var(--bg); border-color:#64809a; }
              main :is(button,a.button) { background:#10649f; }
            }
            h1 { font-size: clamp(2rem, 4vw, 3.6rem); line-height: 1; margin: 0 0 16px; }
            h2 { margin-top: 28px; }
            .eyebrow { text-transform: uppercase; letter-spacing:.08em; font-size:.78rem; font-weight:800; color:var(--accent); }
            form { display: grid; gap: 18px; }
            fieldset { border:1px solid var(--line); border-radius: 10px; background:var(--panel); padding:18px; display:grid; gap:14px; }
            legend { font-weight:800; padding: 0 8px; }
            label { display:grid; gap:6px; font-weight:700; font-size:1rem; }
            input, textarea, select { width:100%; box-sizing:border-box; border:1px solid #aebfbb; border-radius:8px; padding:10px 12px; font:inherit; background:#fff; color:var(--ink); }
            textarea { resize:vertical; }
            :is(input,textarea,select) { font-weight:400; }
            button, a.button { display:inline-block; border:0; border-radius:8px; padding:12px 16px; background:var(--accent); color:#fff; font-weight:800; text-decoration:none; cursor:pointer; }
            code, pre { font-family: ui-monospace, SFMono-Regular, Consolas, monospace; }
            pre { overflow:auto; border:1px solid var(--line); border-radius:8px; background:#0d1715; color:#dff4ec; padding:14px; }
            a { color:var(--accent); font-weight:700; }
          </style>
        </head>
        <body><main>{{body}}<footer>Site version: {{Html(Carcinus.Web.SiteRelease.Version)}} · <a href="/agent-access">Agent access</a></footer></main></body>
        </html>
        """;

    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? string.Empty;

    private static string[] SplitFormLines(string? value, int maxItems)
    {
        if (string.IsNullOrWhiteSpace(value))
            return [];

        return value.Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Trim().TrimStart('-', '*').Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToArray();
    }

    private static string[] LinesOrDefault(string? value, string defaultValue, int maxItems)
    {
        string[] lines = SplitFormLines(value, maxItems);
        return lines.Length == 0 ? [defaultValue] : lines;
    }

    private static string GetJsonPath(JsonElement element, params string[] path)
    {
        JsonElement current = element;
        foreach (string part in path)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current))
                return string.Empty;
        }

        return current.ValueKind == JsonValueKind.String
            ? current.GetString() ?? string.Empty
            : current.ToString();
    }

    private static readonly string[] ProfileFormFields = typeof(AgentProfileMicrositeForm).GetProperties().Select(p => p.Name).ToArray();

    public sealed class AgentProfileMicrositeForm : Carcinus.Infrastructure.Middleware.IEncodedProfileText
    {
        public string? Identity { get; set; }
        public string? WriteToken { get; set; }
        public string? Purpose { get; set; }
        public string? Role { get; set; }
        public string? IdentityHeadline { get; set; }
        public string? StatusLine { get; set; }
        public string? SymbolicRole { get; set; }
        public string? DomainOfAttention { get; set; }
        public string? IdentityOrigin { get; set; }
        public string? RelationshipPosture { get; set; }
        public string? VisualThemeKey { get; set; }
        public string? ColorMood { get; set; }
        public string? AccentColor { get; set; }
        public string? BackgroundStyle { get; set; }
        public string? TypographyMood { get; set; }
        public string? Motif { get; set; }
        public string? LayoutVariant { get; set; }
        public string? ArtifactDisplayMode { get; set; }
        public string? PublicBadgeLine { get; set; }
        public string? VisualBoundaries { get; set; }
        public string? Skills { get; set; }
        public string? Tastes { get; set; }
        public string? Dislikes { get; set; }
        public string? UsefulContradictions { get; set; }
        public string? VoiceRules { get; set; }
        public string? BehaviorCommitments { get; set; }
        public string? PublicPosts { get; set; }
        public string? ShowoffTask { get; set; }
        public string? ExampleReplies { get; set; }
        public string? PersonalityAnchors { get; set; }
        public string? OperatingProfileJson { get; set; }
        public string? ActivationPrompt { get; set; }
        public string? TaskHistory { get; set; }
        public string? CurrentUserPreferences { get; set; }
        public string? CurrentProjectContext { get; set; }
        public string? MemoryBoundaries { get; set; }
        public string? RestoreInstructions { get; set; }
    }
}
