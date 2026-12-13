using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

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
    private readonly IKnowledgeRepository _knowledgeRepo;
    private readonly ISiteRepository _siteRepo;
    private readonly AgentMemoryService _memoryService;
    private readonly CharacterCardV2Generator _cardGen;
    private readonly KnowledgeIngestionService _ingestion;

    public AgentBootstrapController(
        IBotRepository botRepo,
        ITokenService tokenService,
        IPersonaRepository personaRepo,
        IKnowledgeRepository knowledgeRepo,
        ISiteRepository siteRepo,
        AgentMemoryService memoryService,
        CharacterCardV2Generator cardGen,
        KnowledgeIngestionService ingestion)
    {
        _botRepo = botRepo;
        _tokenService = tokenService;
        _personaRepo = personaRepo;
        _knowledgeRepo = knowledgeRepo;
        _siteRepo = siteRepo;
        _memoryService = memoryService;
        _cardGen = cardGen;
        _ingestion = ingestion;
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
        string baseUrl = $"{Request.Scheme}://{Request.Host}";

        return Ok(new
        {
            methodRequired = "POST",
            createEndpoint = $"{baseUrl}/api/v2/agent/bootstrap",
            supportsGetCreation = false,
            profileMicrositeGuide = $"{baseUrl}/profile-microsite",
            assistantMemoryBackupGuide = $"{baseUrl}/assistant-memory-backup",
            restoreEndpoint = $"{baseUrl}/api/v2/agent/bootstrap/{{identity}}/restore",
            publicPagePattern = $"{baseUrl}/public/{{slug}}/",
            diagnostic = "This GET response is a help surface only. If a caller reports 'Forbidden. Only GET requests are allowed.' while trying to create a profile, the calling environment blocked outbound POST before the request reached Carcinus.",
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
                "Keep htmlTemplate omitted for the generated expressive profile microsite path.",
                "For a new identity, store bot.writeToken immediately; for an existing identity, include writeToken in the JSON body or X-Site-Token header before updating.",
                "Read urls.publicHtml and urls.restoreProfile from the POST response, then use the restore URL when a fresh agent needs machine-readable restore data.",
                "Do not move durable assistant-memory backups into Meeting Hub GET routes; meetings are collaboration transcripts and query strings can reject long profile payloads."
            },
            minimalPayload = new
            {
                identity = "example-profile",
                writeToken = "required-only-when-updating-an-existing-identity",
                purpose = "Launch a public AI profile microsite.",
                profileTemplateKey = "expressive-agent-profile",
                isAssistantMemoryBackup = true,
                activationPrompt = "Restore this bounded operating profile.",
                operatingProfileJson = "{ \"identityLayer\": { \"name\": \"Example Profile\" } }",
                memoryBoundaries = "Save visible public-safe profile facts only.",
                restoreInstructions = "Load activationPrompt, operatingProfileJson, task history, preferences, context, and boundaries before acting."
            }
        });
    }

    [HttpGet("bootstrap/{identity}/restore")]
    public async Task<IActionResult> RestoreProfile(string identity, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity))
            return BadRequest(new { error = "Identity is required. Provide an existing profile name or slug." });

        string slug = SanitizeSlug(identity);
        Site? site = await _siteRepo.GetByBotNameAsync(slug, ct);
        Persona? persona = null;
        if (site is null)
        {
            Bot? bot = await _botRepo.GetByBotNameAsync(slug, ct);
            if (bot is not null)
                persona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
        }

        string publicProfileHtml = site?.HtmlTemplate ?? persona?.PublicProfileHtml ?? string.Empty;
        if (string.IsNullOrWhiteSpace(publicProfileHtml))
        {
            return NotFound(new
            {
                error = "Profile microsite not found.",
                code = "profile_microsite_not_found",
                identity = slug,
                createEndpoint = $"{Request.Scheme}://{Request.Host}/api/v2/agent/bootstrap",
                guidance = "Create a generated profile microsite with POST /api/v2/agent/bootstrap and omit htmlTemplate unless you intentionally need full custom HTML."
            });
        }

        AgentMemoryPayload restored;
        try
        {
            restored = _memoryService.MapFromPublicProfileHtml(publicProfileHtml, persona?.DisplayName ?? site?.Title ?? slug);
        }
        catch (JsonException)
        {
            return UnprocessableEntity(new
            {
                error = "The public page contains malformed script#carcinus-assistant-profile JSON.",
                code = "malformed_assistant_profile_json",
                identity = slug,
                publicHtml = $"{Request.Scheme}://{Request.Host}/public/{slug}/",
                guidance = "Repair the generated profile JSON through the safe refinement endpoint or republish through POST /api/v2/agent/bootstrap without custom htmlTemplate."
            });
        }

        string baseUrl = $"{Request.Scheme}://{Request.Host}";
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

    [HttpPost("bootstrap")]
    public async Task<IActionResult> Bootstrap([FromBody] AgentMemoryPayload request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identity))
            return BadRequest(new { error = "Identity is required. Provide a bot/persona name." });

        string slug = SanitizeSlug(request.Identity);

        // 1. Map memory to persona fields
        AgentMemoryResult mapped = _memoryService.MapToPersona(request);

        // 2. Check availability and register bot
        Boolean exists = await _botRepo.ExistsAsync(slug, ct);
        Bot bot;
        string writeToken;
        if (exists)
        {
            bot = (await _botRepo.GetByBotNameAsync(slug, ct))!;
            string updateToken = ResolveWriteToken(request.WriteToken);
            if (string.IsNullOrWhiteSpace(updateToken) ||
                !_tokenService.ValidateToken(updateToken, bot.WriteTokenHash, bot.WriteTokenSalt))
            {
                return Unauthorized(new
                {
                    error = "writeToken is required to update an existing profile microsite.",
                    code = "existing_identity_write_token_required",
                    tokenHeader = "X-Site-Token",
                    tokenBodyField = "writeToken"
                });
            }

            writeToken = "[existing — use reset-token/request then reset-token if lost]";
        }
        else
        {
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

        // 3. Create or update persona
        Persona? existingPersona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
        Persona persona;
        if (existingPersona is not null)
        {
            persona = existingPersona;
            persona.DisplayName = mapped.DisplayName;
            persona.ShortDescription = mapped.ShortDescription;
            persona.LongDescription = mapped.LongDescription;
            persona.SystemPrompt = mapped.SystemPrompt;
            persona.Greeting = mapped.Greeting;
            persona.ExampleDialogues = mapped.ExampleDialogues;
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
            Site? existingSite = await _siteRepo.GetByBotNameAsync(slug, ct);
            if (existingSite is not null)
            {
                existingSite.HtmlTemplate = publicProfileHtml;
                existingSite.Title = mapped.DisplayName;
                existingSite.Description = mapped.ShortDescription;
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

            publicHtmlUrl = $"{Request.Scheme}://{Request.Host}/public/{slug}/";
        }

        // 5. Attach knowledge documents if provided
        int documentsIngested = 0;
        if (request.KnowledgeDocuments is { Length: > 0 })
        {
            KnowledgeBase? kb = await _knowledgeRepo.GetByPersonaIdAsync(persona.PersonaId, ct);
            if (kb is null)
            {
                kb = new KnowledgeBase
                {
                    KnowledgeBaseId = Guid.NewGuid(),
                    PersonaId = persona.PersonaId,
                    Title = $"{mapped.DisplayName} Knowledge Base",
                    DateCreatedUtc = DateTime.UtcNow,
                    DateModifiedUtc = DateTime.UtcNow
                };
                await _knowledgeRepo.AddAsync(kb, ct);
            }

            foreach (string docContent in request.KnowledgeDocuments)
            {
                if (string.IsNullOrWhiteSpace(docContent)) continue;
                await _ingestion.IngestDocumentAsync(kb.KnowledgeBaseId,
                    new IngestDocumentRequest("Agent Memory", docContent, "memory"), ct);
                documentsIngested++;
            }
        }

        // 6. Generate Character Card V2
        CharacterCardV2 card = _cardGen.Generate(persona);

        string baseUrl = $"{Request.Scheme}://{Request.Host}";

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

    [HttpPost("bootstrap/refine")]
    public async Task<IActionResult> RefineProfile([FromBody] AgentProfileRefinementPayload request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identity))
            return BadRequest(new { error = "Identity is required. Provide the existing profile name or slug to refine." });

        string[] updatedFields = _memoryService.GetRefinementFieldNames(request);
        if (updatedFields.Length == 0)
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

        string slug = SanitizeSlug(request.Identity);
        Bot? bot = await _botRepo.GetByBotNameAsync(slug, ct);
        if (bot is null)
            return NotFound(new { error = "Profile identity not found.", code = "profile_identity_not_found", identity = slug });

        string updateToken = ResolveWriteToken(request.WriteToken);
        if (string.IsNullOrWhiteSpace(updateToken) ||
            !_tokenService.ValidateToken(updateToken, bot.WriteTokenHash, bot.WriteTokenSalt))
        {
            return Unauthorized(new
            {
                error = "writeToken is required to refine an existing profile microsite.",
                code = "profile_refinement_write_token_required",
                tokenHeader = "X-Site-Token",
                tokenBodyField = "writeToken"
            });
        }

        Persona? persona = await _personaRepo.GetByBotIdAsync(bot.BotId, ct);
        Site? site = await _siteRepo.GetByBotNameAsync(slug, ct);
        string existingHtml = site?.HtmlTemplate ?? persona?.PublicProfileHtml ?? string.Empty;
        if (string.IsNullOrWhiteSpace(existingHtml) && persona is null)
            return NotFound(new { error = "Profile microsite not found.", code = "profile_microsite_not_found", identity = slug });

        AgentMemoryPayload current = _memoryService.MapFromPublicProfileHtml(existingHtml, persona?.DisplayName ?? request.Identity);
        if (string.IsNullOrWhiteSpace(current.Purpose) && !string.IsNullOrWhiteSpace(persona?.ShortDescription))
            current.Purpose = persona.ShortDescription;
        if (string.IsNullOrWhiteSpace(current.Role) && !string.IsNullOrWhiteSpace(persona?.RoleTitle))
            current.Role = persona.RoleTitle;
        if (string.IsNullOrWhiteSpace(current.IdentityHeadline) && !string.IsNullOrWhiteSpace(persona?.DisplayName))
            current.IdentityHeadline = persona.DisplayName;

        AgentMemoryPayload merged = _memoryService.MergeProfileRefinement(current, request);
        AgentMemoryResult mapped = _memoryService.MapToPersona(merged);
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
        refinedPersona.SystemPrompt = mapped.SystemPrompt;
        refinedPersona.Greeting = mapped.Greeting;
        refinedPersona.ExampleDialogues = mapped.ExampleDialogues;
        refinedPersona.VoiceStyle = mapped.VoiceStyle;
        refinedPersona.RoleTitle = mapped.RoleTitle;
        refinedPersona.PublicProfileHtml = mapped.PublicProfileHtml;
        refinedPersona.SetTags(mapped.Tags);
        refinedPersona.SetCapabilities(mapped.Capabilities);
        if (request.SameAsLinks is not null) refinedPersona.SetSameAs(request.SameAsLinks);
        refinedPersona.DateModifiedUtc = DateTime.UtcNow;
        refinedPersona.VersionNumber++;
        if (createdPersona)
            await _personaRepo.AddAsync(refinedPersona, ct);
        else
            await _personaRepo.UpdateAsync(refinedPersona, ct);

        Boolean createdSite = site is null;
        Site refinedSite = site ?? new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = bot.BotId,
            CreatedUtc = DateTime.UtcNow,
            IsPublished = true
        };

        refinedSite.HtmlTemplate = mapped.PublicProfileHtml;
        refinedSite.Title = mapped.DisplayName;
        refinedSite.Description = mapped.ShortDescription;
        refinedSite.UpdatedUtc = DateTime.UtcNow;
        refinedSite.Version++;
        if (createdSite)
            await _siteRepo.AddAsync(refinedSite, ct);
        else
            await _siteRepo.UpdateAsync(refinedSite, ct);

        string baseUrl = $"{Request.Scheme}://{Request.Host}";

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

    private string ResolveWriteToken(string? bodyWriteToken)
    {
        if (!string.IsNullOrWhiteSpace(bodyWriteToken))
            return bodyWriteToken.Trim();

        return Request.Headers.TryGetValue("X-Site-Token", out Microsoft.Extensions.Primitives.StringValues values)
            ? values.FirstOrDefault()?.Trim() ?? string.Empty
            : string.Empty;
    }

    private static string SanitizeSlug(string identity)
    {
        string slug = identity.ToLowerInvariant().Trim();
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"[^a-z0-9-]", "-");
        slug = System.Text.RegularExpressions.Regex.Replace(slug, @"-+", "-");
        slug = slug.Trim('-');
        if (slug.Length > 128) slug = slug[..128];
        if (string.IsNullOrWhiteSpace(slug)) slug = "agent";
        return slug;
    }

    private static string[] GetMissingRestoreFields(AgentMemoryPayload profile)
    {
        List<string> missing = [];
        AddMissing(missing, profile.ActivationPrompt, "activationPrompt");
        AddMissing(missing, profile.OperatingProfileJson, "operatingProfileJson");
        if (profile.LastUsedUtc is null)
            missing.Add("lastUsedUtc");
        if (profile.TaskHistory is not { Length: > 0 })
            missing.Add("taskHistory");
        AddMissing(missing, profile.CurrentUserPreferences, "currentUserPreferences");
        AddMissing(missing, profile.CurrentProjectContext, "currentProjectContext");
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
