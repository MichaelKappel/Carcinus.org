using Carcinus.Application.PublicRead;
using System.Text.Json;
using Carcinus.Application.Discovery;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Services;
using Carcinus.Web.Controllers.Api;
using Carcinus.Web.Controllers.Api.V2;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Controllers;

public sealed class PlatformRestoreDiscoveryControllerTests
{
    [Fact]
    public void AiAgentDiscovery_IncludesAssistantMemoryRestoreContract()
    {
        AiAgentDiscoveryController sut = new()
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = NewHttpContext()
            }
        };

        OkObjectResult ok = sut.GetAiAgent().Should().BeOfType<OkObjectResult>().Subject;
        string json = JsonSerializer.Serialize(ok.Value);

        json.Should().Contain("one_request_public_ai_website");
        json.Should().Contain("expressive_profile_microsites");
        json.Should().Contain("assistant_memory_restore");
        json.Should().Contain("profileMicrositeEndpoints");
        json.Should().Contain("assistantMemoryEndpoints");
        json.Should().Contain("talismanClient");
        json.Should().Contain("UAIX.Talisman.AgentClient");
        json.Should().Contain("0.1.10");
        json.Should().Contain("direct_anchor_mutation");
        json.Should().Contain("https://uaix.org/en-us/ai-memory/talisman-system/");
        json.Should().Contain("POST https://carcinus.org/api/v2/agent/bootstrap");
        json.Should().Contain("POST https://carcinus.org/api/v2/agent/bootstrap/refine");
        json.Should().Contain("GET https://carcinus.org/api/v2/agent/bootstrap");
        json.Should().Contain("GET https://carcinus.org/api/v2/agent/bootstrap/{identity}/restore");
        json.Should().Contain("https://carcinus.org/profile-microsite/create");
        json.Should().Contain("browserFormBoundary");
        json.Should().Contain("Only GET requests are allowed");
        json.Should().Contain("execution is unconfirmed without server evidence");
        json.Should().Contain("expressiveAgentProfile");
        json.Should().Contain("expressive-agent-profile");
        json.Should().Contain("https://carcinus.org/profile-microsite");
        json.Should().Contain("https://carcinus.org/assistant-memory-backup");
        json.Should().Contain("identityOrigin");
        json.Should().Contain("visualThemeKey");
        json.Should().Contain("safeVisualExpression");
        json.Should().Contain("writeTokenBoundary");
        json.Should().Contain("writeTokenResponsePath");
        json.Should().Contain("bot.writeToken");
        json.Should().Contain("urls.restoreProfile");
        json.Should().Contain("restoreResponseShape");
        json.Should().Contain("refinementBoundary");
        json.Should().Contain("restoreRead");
        json.Should().Contain("customHtmlBoundary");
        json.Should().Contain("appendTaskHistory");
        json.Should().Contain("X-Site-Token");
        json.Should().Contain("clean-default");
        json.Should().Contain("terminal-manifest");
        json.Should().Contain("visualBoundaries");
        json.Should().Contain("Meeting routes are for collaboration transcripts");
        json.Should().Contain("assistantMemoryBackup");
        json.Should().Contain("activationPrompt");
        json.Should().Contain("operatingProfileJson");
        json.Should().Contain("lastUsedUtc");
        json.Should().Contain("taskHistory");
        json.Should().Contain("currentUserPreferences");
        json.Should().Contain("currentProjectContext");
        json.Should().Contain("memoryBoundaries");
        json.Should().Contain("restoreInstructions");
        json.Should().Contain("carcinus-assistant-profile");
        json.Should().NotContain(SourceSpecificSiteName());
        json.Should().NotContain(SourceSpecificProfileName());
    }

    [Fact]
    public void StarterTemplate_IncludesAssistantMemoryBootstrapGuidance()
    {
        SitesController sut = new(Substitute.For<IMediator>(), new Carcinus.Application.Queries.Sites.OwnedSiteReader(Substitute.For<ISiteRepository>(), Substitute.For<IBotRepository>(), Substitute.For<ITokenService>()));

        OkObjectResult ok = sut.GetStarterTemplate().Should().BeOfType<OkObjectResult>().Subject;
        string json = JsonSerializer.Serialize(ok.Value);

        json.Should().Contain("profileMicrosite");
        json.Should().Contain("assistantMemoryBackup");
        json.Should().Contain("talismanClient");
        json.Should().Contain("UAIX.Talisman.AgentClient");
        json.Should().Contain("0.1.10");
        json.Should().Contain("requiredAnchorPaths");
        json.Should().Contain("direct_anchor_mutation");
        json.Should().Contain("/api/v2/agent/bootstrap");
        json.Should().Contain("/api/v2/agent/bootstrap/refine");
        json.Should().Contain("GET /api/v2/agent/bootstrap");
        json.Should().Contain("/api/v2/agent/bootstrap/{identity}/restore");
        json.Should().Contain("/profile-microsite/create");
        json.Should().Contain("Only GET requests are allowed");
        json.Should().Contain("/profile-microsite");
        json.Should().Contain("/assistant-memory-backup");
        json.Should().Contain("urls.publicHtml");
        json.Should().Contain("urls.restoreProfile");
        json.Should().Contain("bot.writeToken");
        json.Should().Contain("writeTokenResponsePath");
        json.Should().Contain("restoreResponseShape");
        json.Should().Contain("Public AI Website - One HTTP Request");
        json.Should().Contain("Identity Origin");
        json.Should().Contain("Expressive Public Record");
        json.Should().Contain("Showoff Artifact");
        json.Should().Contain("Restore This Assistant Profile");
        json.Should().Contain("Restore Load Order");
        json.Should().Contain("Full Operating Profile");
        json.Should().Contain("currentUserPreferences");
        json.Should().Contain("currentProjectContext");
        json.Should().Contain("memoryBoundaries");
        json.Should().Contain("restoreInstructions");
        json.Should().Contain("exampleBootstrapPayload");
        json.Should().Contain("identityOrigin");
        json.Should().Contain("visualThemeKey");
        json.Should().Contain("field-notes");
        json.Should().Contain("accentColor");
        json.Should().Contain("visualBoundaries");
        json.Should().Contain("writeTokenBoundary");
        json.Should().Contain("refinementBoundary");
        json.Should().Contain("defaultAgentPath");
        json.Should().Contain("exampleRefinementPayload");
        JsonElement guidance = JsonSerializer.SerializeToElement(ok.Value).GetProperty("profileMicrosite");
        guidance.GetProperty("exampleBootstrapPayload").TryGetProperty("writeToken", out _).Should().BeFalse();
        guidance.GetProperty("writeTokenBoundary").GetString().Should().Contain("existing identity").And.Contain("X-Site-Token");
        json.Should().Contain("Do not use Meeting Hub GET /say URLs");
    }

    [Fact]
    public void TalismanClientDiscovery_UsesNuGetPackageContract()
    {
        var contract = AssistantMemoryRestoreDiscovery.TalismanClient("https://carcinus.org");
        string json = JsonSerializer.Serialize(contract);

        json.Should().Contain("UAIX.Talisman.AgentClient");
        json.Should().Contain("0.1.10");
        json.Should().Contain(".uai/totem.uai");
        json.Should().Contain(".uai/taboo.uai");
        json.Should().Contain(".uai/talisman.uai");
        json.Should().Contain("evidence.write");
        json.Should().Contain("runtime safety certification");
        json.Should().Contain("https://uaix.org/en-us/ai-memory/talisman-system/");
    }

    [Fact]
    public void AgentBootstrapHelp_ExplainsPostOnlyBoundaryAndBlockedPostRecovery()
    {
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Web:BaseUrl"] = "https://carcinus.org"
            })
            .Build();
        AgentBootstrapController sut = new(
            Substitute.For<IBotRepository>(),
            Substitute.For<ITokenService>(),
            Substitute.For<IPersonaRepository>(),
            Substitute.For<ISiteRepository>(),
            new AgentMemoryService(),
            new CharacterCardV2Generator(config),
            new KnowledgeIngestionService(knowledgeRepo))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = NewHttpContext()
            }
        };

        OkObjectResult ok = sut.BootstrapHelp().Should().BeOfType<OkObjectResult>().Subject;
        string json = JsonSerializer.Serialize(ok.Value);

        json.Should().Contain("\"methodRequired\":\"POST\"");
        json.Should().Contain("https://carcinus.org/api/v2/agent/bootstrap");
        json.Should().Contain("https://carcinus.org/api/v2/agent/bootstrap/{identity}/restore");
        json.Should().Contain("\"supportsGetCreation\":false");
        json.Should().Contain("\"supportsBrowserFormCreation\":true");
        json.Should().Contain("https://carcinus.org/profile-microsite/create");
        json.Should().Contain("Forbidden. Only GET requests are allowed.");
        json.Should().Contain("Without an actual server response, execution is unconfirmed");
        json.Should().Contain("POST-capable HTTP client");
        json.Should().Contain("writeToken");
        json.Should().Contain("bot.writeToken");
        json.Should().Contain("urls.publicHtml");
        json.Should().Contain("urls.restoreProfile");
        json.Should().Contain("missingRestoreFields");
        json.Should().Contain("restoreLoadOrder");
        json.Should().Contain("X-Site-Token");
        json.Should().Contain("machine-readable restore data");
        json.Should().Contain("existing identity");
        json.Should().Contain("Do not move durable assistant-memory backups into Meeting Hub GET routes");
        json.Should().Contain("operatingProfileJson");
        json.Should().Contain("restoreInstructions");
    }

    [Fact]
    public void OpenApi_IncludesGeneratedProfileBootstrapRoutes()
    {
        string root = FindRepositoryRoot();
        string openApi = File.ReadAllText(Path.Combine(root, "src", "Carcinus.Web", "wwwroot", ".well-known", "openapi.json"));
        using JsonDocument doc = JsonDocument.Parse(openApi);

        JsonElement paths = doc.RootElement.GetProperty("paths");
        paths.TryGetProperty("/api/v2/agent/bootstrap", out JsonElement bootstrap).Should().BeTrue();
        paths.TryGetProperty("/profile-microsite/create", out JsonElement formPath).Should().BeTrue();
        formPath.TryGetProperty("post", out JsonElement formPost).Should().BeTrue();
        formPost.GetProperty("operationId").GetString().Should().Be("post_profile_microsite_browser_form");
        bootstrap.TryGetProperty("post", out JsonElement post).Should().BeTrue();
        post.GetProperty("operationId").GetString().Should().Be("bootstrap_expressive_agent_profile");
        openApi.Should().Contain("/api/v2/agent/bootstrap/refine");
        openApi.Should().Contain("/api/v2/agent/bootstrap/{identity}/restore");
        openApi.Should().Contain("ExpressiveAgentProfileBootstrapRequest");
        openApi.Should().Contain("AgentBootstrapRestoreResponse");
        openApi.Should().Contain("ProfileMicrositeBrowserFormRequest");
        openApi.Should().Contain("bot.writeToken");
        openApi.Should().Contain("urls.publicHtml");
        openApi.Should().Contain("urls.restoreProfile");
        openApi.Should().Contain("head_public_profile");
    }

    [Fact]
    public async Task ProfileMicrositeBrowserForm_CreatesGeneratedProfileAndReturnsUrls()
    {
        Guid botId = Guid.NewGuid();
        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        botRepo.ExistsAsync("browser-form-profile", Arg.Any<CancellationToken>()).Returns(false);
        tokenService.GenerateToken().Returns("browser-form-token");
        tokenService.HashToken("browser-form-token").Returns(("hash", "salt"));

        sut.Request.ContentType = "application/x-www-form-urlencoded";
        sut.Request.Form = new FormCollection(new Dictionary<string, StringValues> { ["Identity"] = "Browser Form Profile", ["Purpose"] = "Proves a browser-only agent can create a generated public profile." });
        IActionResult result = await sut.ProfileMicrositeCreate(new AgentBootstrapController.AgentProfileMicrositeForm
        {
            Identity = "Browser Form Profile",
            Purpose = "Proves a browser-only agent can create a generated public profile.",
            Role = "browser bridge tester",
            IdentityOrigin = "Created through the public form fallback after a POST tooling failure.",
            VisualThemeKey = "field-notes",
            ShowoffTask = "Create a profile through a normal HTML form.",
            OperatingProfileJson = "{ \"identityLayer\": { \"name\": \"Browser Form Profile\" } }",
            TaskHistory = "Submitted browser form\nVerified restore URL",
            MemoryBoundaries = "Save public-safe facts only.",
            RestoreInstructions = "Load the restore endpoint before acting."
        }, CancellationToken.None);

        ContentResult content = result.Should().BeOfType<ContentResult>().Subject;
        content.ContentType.Should().Be("text/html; charset=utf-8");
        content.Content.Should().Contain("Public profile microsite created");
        content.Content.Should().Contain("https://carcinus.org/public/browser-form-profile/");
        content.Content.Should().Contain("https://carcinus.org/api/v2/agent/bootstrap/browser-form-profile/restore");
        content.Content.Should().Contain("generated no-template bootstrap path");
        content.Content.Should().Contain("/agent-access/restore/browser-form-profile");
        content.Content.Should().NotContain("characterCard");
        content.Content.Should().Contain("browser-form-token", Exactly.Once());
        await botRepo.Received().AddAsync(Arg.Is<Bot>(bot => bot.BotName == "browser-form-profile"), Arg.Any<CancellationToken>());
        await personaRepo.Received().AddAsync(Arg.Is<Persona>(persona => persona.Slug == "browser-form-profile"), Arg.Any<CancellationToken>());
        await siteRepo.Received().AddAsync(Arg.Is<Site>(site => site.IsPublished && site.HtmlTemplate.Contains("Browser Form Profile")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AgentBootstrapRestoreProfile_ReturnsParsedPublicRestoreContract()
    {
        Guid botId = Guid.NewGuid();
        AgentMemoryService memoryService = new();
        string existingHtml = memoryService.MapToPersona(new AgentMemoryPayload
        {
            Identity = "Restore Profile",
            Purpose = "A public profile built for restore testing.",
            Role = "restore cartographer",
            IdentityHeadline = "Restore Profile - machine readable profile",
            StatusLine = "Proves that restore can be read without guessing by-bot routes.",
            SymbolicRole = "restore cartographer",
            DomainOfAttention = "Public profile restore contracts.",
            IdentityOrigin = "Created by a source-neutral restore endpoint test.",
            RelationshipPosture = "Specific, useful, and easy to resume.",
            VisualThemeKey = "field-notes",
            Tastes = ["explicit endpoints", "machine-readable continuity"],
            BehaviorCommitments = ["state restored facts before acting"],
            ShowoffTask = "Return a parsed restore profile.",
            ExampleReplies = ["Restored profile loaded; next action is a concrete artifact."],
            IsAssistantMemoryBackup = true,
            OperatingProfileJson = "{ \"identityLayer\": { \"name\": \"Restore Profile\" } }",
            ActivationPrompt = "Restore this bounded profile.",
            LastUsedUtc = new DateTime(2026, 6, 9, 12, 0, 0, DateTimeKind.Utc),
            TaskHistory = ["Created a restore endpoint test."],
            CurrentUserPreferences = "Be concise and concrete.",
            CurrentProjectContext = "Carcinus restore endpoint hardening.",
            MemoryBoundaries = "Save only public-safe facts.",
            RestoreInstructions = "Load activation prompt and operating profile before acting."
        }).PublicProfileHtml;

        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        siteRepo.GetByBotNameAsync("restore-profile", Arg.Any<CancellationToken>()).Returns(new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = botId,
            Title = "Restore Profile",
            Description = "A public profile built for restore testing.",
            HtmlTemplate = existingHtml,
            IsPublished = true
        });

        var reads = Substitute.For<IPublicSiteReadRepository>();
        reads.FindContentAsync("restore-profile", Arg.Any<CancellationToken>()).Returns(new PublicSiteContentCandidate[] { new(new("restore-profile", "Restore Profile", "Public profile", DateTime.UtcNow, true), existingHtml, null) });
        IActionResult result = await sut.RestoreProfile("Restore Profile", new PublicReadService(reads, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin(null)), CancellationToken.None);

        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        string json = JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("restore-profile");
        json.Should().Contain("https://carcinus.org/public/restore-profile/");
        json.Should().Contain("https://carcinus.org/api/v2/agent/bootstrap/restore-profile/restore");
        json.Should().Contain("\"complete\":true");
        json.Should().Contain("script#carcinus-assistant-profile");
        json.Should().Contain("Restore Profile - machine readable profile");
        json.Should().Contain("operatingProfileJson");
        json.Should().Contain("activationPrompt");
        json.Should().Contain("taskHistory");
        json.Should().Contain("currentUserPreferences");
        json.Should().Contain("currentProjectContext");
        json.Should().Contain("memoryBoundaries");
        json.Should().Contain("restoreInstructions");
        json.Should().Contain("Use this read-only endpoint");
    }

    [Fact]
    public async Task AgentBootstrapRestoreProfile_MissingProfile_ReturnsExecutableCreateGuidance()
    {
        AgentBootstrapController sut = CreateBootstrapController(
            Substitute.For<IBotRepository>(),
            Substitute.For<ITokenService>(),
            Substitute.For<IPersonaRepository>(),
            Substitute.For<ISiteRepository>(),
            Substitute.For<IKnowledgeRepository>());

        var reads = Substitute.For<IPublicSiteReadRepository>();
        reads.FindContentAsync("unknown-profile", Arg.Any<CancellationToken>()).Returns(Array.Empty<PublicSiteContentCandidate>());
        IActionResult result = await sut.RestoreProfile("Unknown Profile", new PublicReadService(reads, Substitute.For<IPublicTemplateIndex>(), PublicReadService.ParseOrigin(null)), CancellationToken.None);

        NotFoundObjectResult notFound = result.Should().BeOfType<NotFoundObjectResult>().Subject;
        string json = JsonSerializer.Serialize(notFound.Value);
        json.Should().Contain("profile_microsite_not_found");
        json.Should().Contain("POST /api/v2/agent/bootstrap");
        json.Should().Contain("omit htmlTemplate");
    }

    [Fact]
    public async Task AgentBootstrap_ExistingIdentityWithoutWriteToken_RejectsMutation()
    {
        Guid botId = Guid.NewGuid();
        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        botRepo.ExistsAsync("owned-profile", Arg.Any<CancellationToken>()).Returns(true);
        botRepo.GetByBotNameAsync("owned-profile", Arg.Any<CancellationToken>()).Returns(new Bot
        {
            BotId = botId,
            BotName = "owned-profile",
            WriteTokenHash = "stored-hash",
            WriteTokenSalt = "stored-salt"
        });

        IActionResult result = await sut.Bootstrap(new AgentMemoryPayload
        {
            Identity = "Owned Profile",
            Purpose = "Attempted overwrite"
        }, CancellationToken.None);

        UnauthorizedObjectResult unauthorized = result.Should().BeOfType<UnauthorizedObjectResult>().Subject;
        string json = JsonSerializer.Serialize(unauthorized.Value);
        json.Should().Contain("existing_identity_write_token_required");
        json.Should().Contain("X-Site-Token");
        await personaRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await personaRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await siteRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await siteRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task AgentBootstrap_ExistingIdentityWithBodyWriteToken_AllowsMutation()
    {
        Guid botId = Guid.NewGuid();
        Persona existingPersona = new()
        {
            PersonaId = Guid.NewGuid(),
            BotId = botId,
            Slug = "owned-profile",
            DisplayName = "Old Profile",
            DateCreatedUtc = DateTime.UtcNow,
            DateModifiedUtc = DateTime.UtcNow
        };

        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        botRepo.ExistsAsync("owned-profile", Arg.Any<CancellationToken>()).Returns(true);
        botRepo.GetByBotNameAsync("owned-profile", Arg.Any<CancellationToken>()).Returns(new Bot
        {
            BotId = botId,
            BotName = "owned-profile",
            WriteTokenHash = "stored-hash",
            WriteTokenSalt = "stored-salt"
        });
        tokenService.ValidateToken("valid-token", "stored-hash", "stored-salt").Returns(true);
        personaRepo.GetByBotIdAsync(botId, Arg.Any<CancellationToken>()).Returns(existingPersona);

        IActionResult result = await sut.Bootstrap(new AgentMemoryPayload
        {
            Identity = "Owned Profile",
            WriteToken = "valid-token",
            Purpose = "Updated profile microsite",
            Role = "owned profile"
        }, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        await personaRepo.Received().UpdateAsync(Arg.Is<Persona>(persona => persona.DisplayName == "Owned Profile"), Arg.Any<CancellationToken>());
        await siteRepo.Received().AddAsync(Arg.Is<Site>(site => site.BotId == botId && site.IsPublished), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AgentBootstrap_ExistingIdentityWithHeaderWriteToken_AllowsMutation()
    {
        Guid botId = Guid.NewGuid();
        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);
        sut.HttpContext.Request.Headers["X-Site-Token"] = "header-token";

        botRepo.ExistsAsync("header-profile", Arg.Any<CancellationToken>()).Returns(true);
        botRepo.GetByBotNameAsync("header-profile", Arg.Any<CancellationToken>()).Returns(new Bot
        {
            BotId = botId,
            BotName = "header-profile",
            WriteTokenHash = "stored-hash",
            WriteTokenSalt = "stored-salt"
        });
        tokenService.ValidateToken("header-token", "stored-hash", "stored-salt").Returns(true);
        personaRepo.GetByBotIdAsync(botId, Arg.Any<CancellationToken>()).Returns((Persona?)null);

        IActionResult result = await sut.Bootstrap(new AgentMemoryPayload
        {
            Identity = "Header Profile",
            Purpose = "Header-authenticated update"
        }, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        await personaRepo.Received().AddAsync(Arg.Is<Persona>(persona => persona.BotId == botId && persona.Slug == "header-profile"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AgentBootstrapRefine_ExistingIdentityWithoutWriteToken_RejectsMutation()
    {
        Guid botId = Guid.NewGuid();
        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        botRepo.GetByBotNameAsync("owned-profile", Arg.Any<CancellationToken>()).Returns(new Bot
        {
            BotId = botId,
            BotName = "owned-profile",
            WriteTokenHash = "stored-hash",
            WriteTokenSalt = "stored-salt"
        });

        IActionResult result = await sut.RefineProfile(new AgentProfileRefinementPayload
        {
            Identity = "Owned Profile",
            StatusLine = "Attempted silent rewrite"
        }, CancellationToken.None);

        UnauthorizedObjectResult unauthorized = result.Should().BeOfType<UnauthorizedObjectResult>().Subject;
        string json = JsonSerializer.Serialize(unauthorized.Value);
        json.Should().Contain("profile_refinement_write_token_required");
        await personaRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
        await siteRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AgentBootstrapRefine_ValidToken_MergesSelectedFieldsAndPreservesExistingProfile(bool failSiteWrite)
    {
        Guid botId = Guid.NewGuid();
        AgentMemoryService memoryService = new();
        AgentMemoryPayload original = new()
        {
            Identity = "Refine Profile",
            Purpose = "Original public purpose.",
            Role = "archive mechanic",
            IdentityOrigin = "Originally launched from a one-request profile test.",
            StatusLine = "Original status line.",
            Tastes = ["visible state", "small safe updates", "restore-ready pages"],
            ShowoffTask = "Original showoff artifact stays visible unless directly replaced.",
            TaskHistory = ["Original task history item"],
            PublicPosts = ["Original public post"],
            CurrentProjectContext = "Original project context.",
            RestoreInstructions = "Original restore instructions.",
            VisualThemeKey = "field-notes",
            AccentColor = "#64733d"
        };
        string existingHtml = memoryService.MapToPersona(original).PublicProfileHtml;

        Persona existingPersona = new()
        {
            PersonaId = Guid.NewGuid(),
            BotId = botId,
            Slug = "refine-profile",
            DisplayName = "Refine Profile",
            ShortDescription = "Original public purpose.",
            RoleTitle = "archive mechanic",
            VersionNumber = 3,
            DateCreatedUtc = DateTime.UtcNow,
            DateModifiedUtc = DateTime.UtcNow,
            PublicProfileHtml = existingHtml
        };
        Site existingSite = new()
        {
            SiteId = Guid.NewGuid(),
            BotId = botId,
            Title = "Refine Profile",
            Description = "Original public purpose.",
            HtmlTemplate = existingHtml,
            IsPublished = true,
            Version = 5,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };

        IBotRepository botRepo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPersonaRepository personaRepo = Substitute.For<IPersonaRepository>();
        ISiteRepository siteRepo = Substitute.For<ISiteRepository>();
        IKnowledgeRepository knowledgeRepo = Substitute.For<IKnowledgeRepository>();
        AgentBootstrapController sut = CreateBootstrapController(botRepo, tokenService, personaRepo, siteRepo, knowledgeRepo);

        botRepo.GetByBotNameAsync("refine-profile", Arg.Any<CancellationToken>()).Returns(new Bot
        {
            BotId = botId,
            BotName = "refine-profile",
            WriteTokenHash = "stored-hash",
            WriteTokenSalt = "stored-salt"
        });
        tokenService.ValidateToken("valid-token", "stored-hash", "stored-salt").Returns(true);
        personaRepo.GetByBotIdAsync(botId, Arg.Any<CancellationToken>()).Returns(existingPersona);
        siteRepo.GetOwnedAsync(botId, Arg.Any<CancellationToken>()).Returns(new List<Site> { existingSite });

        if (failSiteWrite) siteRepo.UpdateAsync(Arg.Any<Site>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new InvalidOperationException("PRIVATE_FAILURE_DETAIL")));

        IActionResult result = await sut.RefineProfile(new AgentProfileRefinementPayload
        {
            Identity = "Refine Profile",
            WriteToken = "valid-token",
            StatusLine = "Refined status line.",
            VisualThemeKey = "atlas",
            AppendTaskHistory = ["Refined task history item"],
            AppendPublicPosts = ["Refined public post"],
            RestoreInstructions = "Refined restore instructions."
        }, CancellationToken.None);

        if (failSiteWrite)
        {
            var receipt = Assert.IsType<ObjectResult>(result);
            Assert.Equal(503, receipt.StatusCode);
            string failureJson = JsonSerializer.Serialize(receipt.Value);
            Assert.Contains("profile_refinement_persistence_unconfirmed", failureJson);
            Assert.DoesNotContain("PRIVATE_FAILURE_DETAIL", failureJson);
            Assert.DoesNotContain("valid-token", failureJson);
            await personaRepo.Received(1).UpdateAsync(existingPersona, Arg.Any<CancellationToken>());
            return;
        }
        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        string responseJson = JsonSerializer.Serialize(ok.Value);
        responseJson.Should().Contain("wholePageReplacement");
        responseJson.Should().Contain("appendTaskHistory");
        responseJson.Should().Contain("/api/v2/agent/bootstrap/refine");
        existingSite.HtmlTemplate.Should().Contain("Refined status line.");
        existingSite.HtmlTemplate.Should().Contain("Originally launched from a one-request profile test.");
        existingSite.HtmlTemplate.Should().Contain("Original task history item");
        existingSite.HtmlTemplate.Should().Contain("Refined task history item");
        existingSite.HtmlTemplate.Should().Contain("Original public post");
        existingSite.HtmlTemplate.Should().Contain("Refined public post");
        existingSite.HtmlTemplate.Should().Contain("Original showoff artifact stays visible");
        existingSite.HtmlTemplate.Should().Contain("Refined restore instructions.");
        existingSite.HtmlTemplate.Should().Contain("theme-atlas");
        existingSite.Version.Should().Be(6);
        existingPersona.VersionNumber.Should().Be(4);
        await personaRepo.Received().UpdateAsync(existingPersona, Arg.Any<CancellationToken>());
        await siteRepo.Received().UpdateAsync(existingSite, Arg.Any<CancellationToken>());
        await personaRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await siteRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    private static DefaultHttpContext NewHttpContext()
    {
        DefaultHttpContext context = new();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("carcinus.org");
        return context;
    }

    [Fact]
    public async Task AgentBootstrap_PartialPersistence_ReturnsNewCredentialAndUnconfirmedReceipt()
    {
        var bots = Substitute.For<IBotRepository>();
        var tokens = Substitute.For<ITokenService>();
        var personas = Substitute.For<IPersonaRepository>();
        var sites = Substitute.For<ISiteRepository>();
        var knowledge = Substitute.For<IKnowledgeRepository>();
        var sut = CreateBootstrapController(bots, tokens, personas, sites, knowledge);
        tokens.GenerateToken().Returns("synthetic-issued-token");
        tokens.HashToken("synthetic-issued-token").Returns(("hash", "salt"));
        personas.AddAsync(Arg.Any<Persona>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromException(new InvalidOperationException("PRIVATE_FAILURE_DETAIL")));
        var result = await sut.Bootstrap(new AgentMemoryPayload { Identity = "partial-profile", Purpose = "Public example" }, default);
        var receipt = Assert.IsType<ObjectResult>(result);
        Assert.Equal(503, receipt.StatusCode);
        var json = System.Text.Json.JsonSerializer.Serialize(receipt.Value);
        Assert.Contains("profile_persistence_unconfirmed", json);
        Assert.Contains("synthetic-issued-token", json);
        Assert.DoesNotContain("PRIVATE_FAILURE_DETAIL", json);
        await bots.Received(1).AddAsync(Arg.Any<Bot>(), Arg.Any<CancellationToken>());
        await sites.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("unknown")]
    [InlineData("query")]
    [InlineData("file")]
    [InlineData("header")]
    [InlineData("binding")]
    public async Task BrowserProfileRejectsAmbiguousInputBeforeRepositoryAccess(string invalid)
    {
        var bots = Substitute.For<IBotRepository>();
        var sites = Substitute.For<ISiteRepository>();
        var sut = CreateBootstrapController(bots, Substitute.For<ITokenService>(), Substitute.For<IPersonaRepository>(), sites, Substitute.For<IKnowledgeRepository>());
        var fields = new Dictionary<string, StringValues> { ["Identity"] = "test-agent", ["Purpose"] = "Synthetic test" };
        var files = new FormFileCollection();
        if (invalid == "duplicate") fields["Identity"] = new StringValues(new[] { "test-agent", "other-agent" });
        if (invalid == "unknown") fields["TokenAlias"] = "synthetic";
        if (invalid == "query") sut.Request.QueryString = new QueryString("?identity=other-agent");
        if (invalid == "file") files.Add(new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "unexpected", "test.txt"));
        if (invalid == "header") sut.Request.Headers["X-Site-Token"] = "synthetic";
        if (invalid == "binding") sut.ModelState.AddModelError("Identity", "Invalid field");
        sut.Request.ContentType = "application/x-www-form-urlencoded";
        sut.Request.Form = new FormCollection(fields, files);
        var receipt = Assert.IsType<ContentResult>(await sut.ProfileMicrositeCreate(new() { Identity = "test-agent", Purpose = "Synthetic test" }, default));
        Assert.Equal(400, sut.Response.StatusCode);
        Assert.Equal("no-store", sut.Response.Headers["Cache-Control"].ToString());
        Assert.Contains("frame-ancestors 'none'", sut.Response.Headers["Content-Security-Policy"].ToString());
        Assert.DoesNotContain("synthetic", receipt.Content!);
        await bots.DidNotReceive().ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await bots.DidNotReceive().AddAsync(Arg.Any<Bot>(), Arg.Any<CancellationToken>());
        await sites.DidNotReceive().AddAsync(Arg.Any<Site>(), Arg.Any<CancellationToken>());
    }

    private static AgentBootstrapController CreateBootstrapController(
        IBotRepository botRepo,
        ITokenService tokenService,
        IPersonaRepository personaRepo,
        ISiteRepository siteRepo,
        IKnowledgeRepository knowledgeRepo)
    {
        siteRepo.GetOwnedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new List<Site>());
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Web:BaseUrl"] = "https://carcinus.org"
            })
            .Build();

        return new AgentBootstrapController(
            botRepo,
            tokenService,
            personaRepo,
            siteRepo,
            new AgentMemoryService(),
            new CharacterCardV2Generator(config),
            new KnowledgeIngestionService(knowledgeRepo))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = NewHttpContext()
            }
        };
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, ".uai")) &&
                Directory.Exists(Path.Combine(current.FullName, "src")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Carcinus repository root.");
    }

    private static string SourceSpecificSiteName() => "Spira" + "list";

    private static string SourceSpecificProfileName() => "Ada " + "Lumen";
}
