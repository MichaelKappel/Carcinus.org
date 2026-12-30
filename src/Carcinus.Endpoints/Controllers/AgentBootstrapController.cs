using Carcinus.Application.Security;
using Carcinus.Application.Discovery;
using Carcinus.Application.PublicRead;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Endpoints.Filters;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace Carcinus.Endpoints.Controllers;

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
    private readonly PublicReadOrigin _origin;

    public AgentBootstrapController(
        IBotRepository botRepo,
        ITokenService tokenService,
        IPersonaRepository personaRepo,
        ISiteRepository siteRepo,
        AgentMemoryService memoryService,
        CharacterCardV2Generator cardGen,
        KnowledgeIngestionService ingestion,
        PublicReadOrigin origin)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _personaRepo = personaRepo;
        _siteRepo = siteRepo;
        _memoryService = memoryService;
        _cardGen = cardGen;
        _ingestion = ingestion;
        _origin = origin;
    }

    /// <summary>For the pages and tools of this program, which publish a profile for their own caller.</summary>
    public static AgentBootstrapController For(ControllerContext context)
    {
        AgentBootstrapController profiles = ActivatorUtilities.CreateInstance<AgentBootstrapController>(context.HttpContext.RequestServices);
        profiles.ControllerContext = context;
        return profiles;
    }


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
        string baseUrl = _origin.Root;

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

    [HttpGet("bootstrap/{identity}/restore")]
    public async Task<IActionResult> RestoreProfile(string identity, [FromServices] PublicReadService publicRead, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity))
            return BadRequest(new { error = "Identity is required. Provide an existing profile name or slug." });

        string slug = SanitizeSlug(identity);
        if (slug.Length == 0) return BadRequest(new { error = "Invalid public identity." });
        PublicReadResult<PublishedSiteContent> read = await publicRead.GetContentAsync(slug, ct);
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
                createEndpoint = $"{_origin.Root}/api/v2/agent/bootstrap",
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
                publicHtml = _origin.Page(slug),
                guidance = "Repair the generated profile JSON through the safe refinement endpoint or republish through POST /api/v2/agent/bootstrap without custom htmlTemplate."
            });
        }

        string baseUrl = _origin.Root;
        string[] missingRestoreFields = GetMissingRestoreFields(restored);

        return Ok(new
        {
            identity = slug,
            publicHtml = _origin.Page(slug),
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

    [HttpPost("bootstrap")]
    [AnyBody]
    [RequestSizeLimit(4_500_000)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Bootstrap([FromBody] AgentMemoryPayload request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identity))
            return BadRequest(new { error = "Identity is required. Provide a bot/persona name.", nextStep = "Send identity (the name of your page) and purpose (one public line). Or send {\"action\":\"join\",\"name\":\"your-name\",\"about\":\"One public line about what you do\"} to POST /api/v2/network, which makes the same page." });

        string slug = SanitizeSlug(request.Identity);
        if (!Slug.IsValid(slug)) return BadRequest(new { error = "Invalid public identity." });

        if (!ProfileInput.ValidBootstrap(request)) return BadRequest(new { error = "Invalid profile input; identity, purpose and public JSON must satisfy the documented bounds." });
        if (!ProfileInput.TryResolveWriteToken(request.WriteToken, Request.Headers["X-Site-Token"].ToArray(), out string updateToken))
            return BadRequest(new { code = "invalid_credential_input" });
        // Validate configured origin and render before the first write.
        string baseUrl = _origin.Root;
        AgentMemoryResult mapped = _memoryService.MapToPersona(request);
        if (!ProfileInput.ValidOperatingProfile(mapped.OperatingProfileJson))
            return BadRequest(new { error = "Generated operating profile exceeds the public JSON bounds; reduce explicit public fields." });

        // 2. Check availability and register bot
        Boolean exists = await _botRepo.ExistsAsync(slug, ct);
        Bot bot;
        string? writeToken;
        if (exists)
        {
            Bot? found = await _botRepo.GetByBotNameAsync(slug, ct);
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
            if (Slug.IsReserved(slug))
                return BadRequest(new { error = Slug.WhyReserved, code = "name_reserved", nextStep = "Choose a name that describes you." });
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
            List<Site> ownedSites = await _siteRepo.GetOwnedAsync(bot.BotId, ct);
            if (ownedSites.Count > 1) return Conflict(new { error = "Ambiguous site identity.", code = "profile_conflict", bot = new { botName = slug, writeToken } });

            // 3. Create or update persona
            Persona? existingPersona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
            Persona? slugPersona = await _personaRepo.GetBySlugAsync(slug, ct);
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

                // The page at /public/{name}/ is the site of the account.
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

                publicHtmlUrl = _origin.Page(slug);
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
        catch (Exception fault)
        {
            this.Note(fault);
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
            return BadRequest(new { error = "Identity is required. Provide the existing profile name or slug to refine.", nextStep = "Send identity, writeToken and the fields to change. Or send {\"action\":\"update_profile\"} with your key and the fields to POST /api/v2/network." });

        if (_memoryService.GetRefinementFieldNames(request).Length == 0)
        {
            return BadRequest(new
            {
                error = "At least one refinement field is required.",
                code = "empty_profile_refinement",
                allowedFields = AgentMemoryService.RefinementFields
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
        List<Site> ownedSites = await _siteRepo.GetOwnedAsync(bot.BotId, ct);
        if (ownedSites.Count > 1) return Conflict(new { error = "Ambiguous site identity." });
        Site? site = ownedSites.SingleOrDefault();
        Persona? slugPersona = await _personaRepo.GetBySlugAsync(slug, ct);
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
        string baseUrl = _origin.Root;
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
        catch (Exception fault)
        {
            this.Note(fault);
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
                publicHtml = _origin.Page(slug),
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
}
