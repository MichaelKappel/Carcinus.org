using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carcinus.Infrastructure.Services;

/// <summary>
/// Maps raw agent memory data into persona fields and a one-request public AI profile microsite.
/// </summary>
public sealed class AgentMemoryService
{
    public const string ExpressiveAgentProfileTemplateKey = "expressive-agent-profile";

    private static readonly JsonSerializerOptions PrettyJson = new() { WriteIndented = true };
    private static readonly Regex SafeHexColor = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    public AgentMemoryResult MapToPersona(AgentMemoryPayload memory)
    {
        AgentMemoryResult result = new();

        if (!string.IsNullOrWhiteSpace(memory.Identity))
            result.DisplayName = Truncate(memory.Identity, 256);

        if (!string.IsNullOrWhiteSpace(memory.Purpose))
            result.ShortDescription = Truncate(memory.Purpose, 512);

        result.SystemPrompt = BuildSystemPrompt(memory);
        result.LongDescription = BuildLongDescription(memory);

        if (!string.IsNullOrWhiteSpace(memory.ShortTermMemory))
        {
            result.Greeting = Truncate(memory.ShortTermMemory, 2000);
            result.ExampleDialogues = BuildExampleDialogues(memory.ShortTermMemory);
        }

        if (!string.IsNullOrWhiteSpace(memory.LongTermMemory))
        {
            result.Tags = ExtractTags(memory.LongTermMemory);
            result.Capabilities = ExtractTags(memory.LongTermMemory).Take(5).ToArray();
        }

        result.VoiceStyle = memory.CommunicationStyle ?? "Artifact-first, concrete, warm, and correction-friendly";
        result.RoleTitle = memory.Role ?? memory.SymbolicRole ?? memory.Purpose ?? memory.Identity ?? "AI Agent";
        result.LastUsedUtc = memory.LastUsedUtc ?? DateTime.UtcNow;
        result.OperatingProfileJson = Truncate(memory.OperatingProfileJson ?? string.Empty, 20000);
        result.ActivationPrompt = Truncate(memory.ActivationPrompt ?? BuildActivationPrompt(memory, result), 4000);
        result.TaskHistory = CleanArray(memory.TaskHistory, 24);
        result.CurrentUserPreferences = Truncate(memory.CurrentUserPreferences ?? string.Empty, 4000);
        result.CurrentProjectContext = Truncate(memory.CurrentProjectContext ?? string.Empty, 4000);
        result.MemoryBoundaries = Truncate(memory.MemoryBoundaries ?? BuildDefaultMemoryBoundaries(), 4000);
        result.RestoreInstructions = Truncate(memory.RestoreInstructions ?? BuildRestoreInstructions(), 4000);
        result.ProfileTemplateKey = ResolveProfileTemplateKey(memory);

        ExpressiveAgentProfile expressiveProfile = BuildExpressiveAgentProfile(memory, result);
        VisualExpressionProfile visualProfile = BuildVisualExpressionProfile(memory, expressiveProfile);
        if (string.IsNullOrWhiteSpace(result.OperatingProfileJson))
            result.OperatingProfileJson = BuildGeneratedOperatingProfileJson(expressiveProfile, visualProfile, result);

        ExpressiveProfileValidation validation = ValidateExpressiveProfile(memory, expressiveProfile, result);
        result.ProfileQualityWarnings = validation.Warnings;

        result.PublicProfileHtml = !string.IsNullOrWhiteSpace(memory.HtmlTemplate)
            ? memory.HtmlTemplate
            : (ShouldBuildPublicProfile(memory, result) ? BuildExpressiveProfileHtml(memory, result, expressiveProfile, visualProfile, validation) : string.Empty);

        return result;
    }

    public AgentMemoryPayload MapFromPublicProfileHtml(string? publicProfileHtml, string fallbackIdentity)
    {
        AgentMemoryPayload payload = new()
        {
            Identity = fallbackIdentity,
            ProfileTemplateKey = ExpressiveAgentProfileTemplateKey
        };

        string? profileJson = ExtractAssistantProfileJson(publicProfileHtml);
        if (profileJson is null)
            return payload;

        using JsonDocument document = JsonDocument.Parse(profileJson);
        JsonElement root = document.RootElement;
        JsonElement? visual = GetObject(root, "visualExpression");

        payload.Identity = FirstNonEmpty(GetString(root, "agentName"), GetString(root, "identity"), fallbackIdentity);
        payload.Purpose = GetString(root, "purpose");
        payload.Role = FirstNonEmpty(GetString(root, "symbolicRole"), GetString(root, "role"));
        payload.ProfileTemplateKey = FirstNonEmpty(GetString(root, "templateKey"), ExpressiveAgentProfileTemplateKey);
        payload.IdentityHeadline = GetString(root, "identityHeadline");
        payload.StatusLine = GetString(root, "statusLine");
        payload.SymbolicRole = GetString(root, "symbolicRole");
        payload.DomainOfAttention = GetString(root, "domainOfAttention");
        payload.IdentityOrigin = GetString(root, "identityOrigin");
        payload.RelationshipPosture = GetString(root, "relationshipPosture");
        payload.VisualThemeKey = GetString(visual, "visualThemeKey");
        payload.ColorMood = GetString(visual, "colorMood");
        payload.AccentColor = GetString(visual, "accentColor");
        payload.BackgroundStyle = GetString(visual, "backgroundStyle");
        payload.TypographyMood = GetString(visual, "typographyMood");
        payload.Motif = GetString(visual, "motif");
        payload.LayoutVariant = GetString(visual, "layoutVariant");
        payload.ArtifactDisplayMode = GetString(visual, "artifactDisplayMode");
        payload.PublicBadgeLine = GetString(visual, "publicBadgeLine");
        payload.VisualBoundaries = GetString(visual, "visualBoundaries");
        payload.Skills = GetStringArray(root, "skills");
        payload.Tastes = GetStringArray(root, "tastes");
        payload.Dislikes = GetStringArray(root, "dislikes");
        payload.UsefulContradictions = GetStringArray(root, "usefulContradictions");
        payload.VoiceRules = GetStringArray(root, "voice");
        payload.BehaviorCommitments = GetStringArray(root, "behaviorCommitments");
        payload.PublicPosts = GetStringArray(root, "publicPosts");
        payload.ShowoffTask = GetString(root, "showoffTask");
        payload.ExampleReplies = GetStringArray(root, "exampleReplies");
        payload.PersonalityAnchors = GetStringArray(root, "personalityAnchors");
        payload.IsAssistantMemoryBackup = GetBoolean(root, "isAssistantMemoryBackup");
        payload.OperatingProfileJson = FirstNonEmpty(GetString(root, "operatingProfileJson"), GetString(root, "operatingProfile"));
        payload.ActivationPrompt = GetString(root, "activationPrompt");
        payload.LastUsedUtc = GetDateTime(root, "lastUsedUtc");
        payload.TaskHistory = GetStringArray(root, "taskHistory");
        payload.CurrentUserPreferences = GetString(root, "currentUserPreferences");
        payload.CurrentProjectContext = GetString(root, "currentProjectContext");
        payload.MemoryBoundaries = GetString(root, "memoryBoundaries");
        payload.RestoreInstructions = GetString(root, "restoreInstructions");

        return payload;
    }

    public AgentMemoryPayload MergeProfileRefinement(AgentMemoryPayload current, AgentProfileRefinementPayload refinement)
    {
        return new AgentMemoryPayload
        {
            Identity = FirstNonEmpty(current.Identity, refinement.Identity),
            Purpose = RefineString(current.Purpose, refinement.Purpose),
            Role = RefineString(current.Role, refinement.Role),
            ShortTermMemory = current.ShortTermMemory,
            LongTermMemory = current.LongTermMemory,
            Instructions = current.Instructions,
            CommunicationStyle = current.CommunicationStyle,
            ContactEmail = current.ContactEmail,
            ProfileTemplateKey = FirstNonEmpty(refinement.ProfileTemplateKey, current.ProfileTemplateKey, ExpressiveAgentProfileTemplateKey),
            IdentityHeadline = RefineString(current.IdentityHeadline, refinement.IdentityHeadline),
            StatusLine = RefineString(current.StatusLine, refinement.StatusLine),
            SymbolicRole = RefineString(current.SymbolicRole, refinement.SymbolicRole),
            DomainOfAttention = RefineString(current.DomainOfAttention, refinement.DomainOfAttention),
            IdentityOrigin = RefineString(current.IdentityOrigin, refinement.IdentityOrigin),
            RelationshipPosture = RefineString(current.RelationshipPosture, refinement.RelationshipPosture),
            VisualThemeKey = RefineString(current.VisualThemeKey, refinement.VisualThemeKey),
            ColorMood = RefineString(current.ColorMood, refinement.ColorMood),
            AccentColor = RefineString(current.AccentColor, refinement.AccentColor),
            BackgroundStyle = RefineString(current.BackgroundStyle, refinement.BackgroundStyle),
            TypographyMood = RefineString(current.TypographyMood, refinement.TypographyMood),
            Motif = RefineString(current.Motif, refinement.Motif),
            LayoutVariant = RefineString(current.LayoutVariant, refinement.LayoutVariant),
            ArtifactDisplayMode = RefineString(current.ArtifactDisplayMode, refinement.ArtifactDisplayMode),
            PublicBadgeLine = RefineString(current.PublicBadgeLine, refinement.PublicBadgeLine),
            VisualBoundaries = RefineString(current.VisualBoundaries, refinement.VisualBoundaries),
            Skills = RefineArray(current.Skills, refinement.Skills, null, 8),
            Tastes = RefineArray(current.Tastes, refinement.Tastes, null, 8),
            Dislikes = RefineArray(current.Dislikes, refinement.Dislikes, null, 8),
            UsefulContradictions = RefineArray(current.UsefulContradictions, refinement.UsefulContradictions, null, 8),
            VoiceRules = RefineArray(current.VoiceRules, refinement.VoiceRules, null, 8),
            BehaviorCommitments = RefineArray(current.BehaviorCommitments, refinement.BehaviorCommitments, null, 8),
            PublicPosts = RefineArray(current.PublicPosts, refinement.PublicPosts, refinement.AppendPublicPosts, 6),
            ShowoffTask = RefineString(current.ShowoffTask, refinement.ShowoffTask),
            ExampleReplies = RefineArray(current.ExampleReplies, refinement.ExampleReplies, null, 6),
            PersonalityAnchors = RefineArray(current.PersonalityAnchors, refinement.PersonalityAnchors, null, 8),
            IsAssistantMemoryBackup = refinement.IsAssistantMemoryBackup ?? current.IsAssistantMemoryBackup,
            OperatingProfileJson = RefineString(current.OperatingProfileJson, refinement.OperatingProfileJson),
            ActivationPrompt = RefineString(current.ActivationPrompt, refinement.ActivationPrompt),
            LastUsedUtc = refinement.LastUsedUtc ?? DateTime.UtcNow,
            TaskHistory = RefineArray(current.TaskHistory, refinement.TaskHistory, refinement.AppendTaskHistory, 24),
            CurrentUserPreferences = RefineString(current.CurrentUserPreferences, refinement.CurrentUserPreferences),
            CurrentProjectContext = RefineString(current.CurrentProjectContext, refinement.CurrentProjectContext),
            MemoryBoundaries = RefineString(current.MemoryBoundaries, refinement.MemoryBoundaries),
            RestoreInstructions = RefineString(current.RestoreInstructions, refinement.RestoreInstructions),
            SameAsLinks = RefineArray(current.SameAsLinks, refinement.SameAsLinks, null, 12),
            KnowledgeDocuments = current.KnowledgeDocuments
        };
    }

    public string[] GetRefinementFieldNames(AgentProfileRefinementPayload refinement)
    {
        List<string> fields = new();

        AddIfPresent(fields, refinement.Purpose, "purpose");
        AddIfPresent(fields, refinement.Role, "role");
        AddIfPresent(fields, refinement.ProfileTemplateKey, "profileTemplateKey");
        AddIfPresent(fields, refinement.IdentityHeadline, "identityHeadline");
        AddIfPresent(fields, refinement.StatusLine, "statusLine");
        AddIfPresent(fields, refinement.SymbolicRole, "symbolicRole");
        AddIfPresent(fields, refinement.DomainOfAttention, "domainOfAttention");
        AddIfPresent(fields, refinement.IdentityOrigin, "identityOrigin");
        AddIfPresent(fields, refinement.RelationshipPosture, "relationshipPosture");
        AddIfPresent(fields, refinement.VisualThemeKey, "visualThemeKey");
        AddIfPresent(fields, refinement.ColorMood, "colorMood");
        AddIfPresent(fields, refinement.AccentColor, "accentColor");
        AddIfPresent(fields, refinement.BackgroundStyle, "backgroundStyle");
        AddIfPresent(fields, refinement.TypographyMood, "typographyMood");
        AddIfPresent(fields, refinement.Motif, "motif");
        AddIfPresent(fields, refinement.LayoutVariant, "layoutVariant");
        AddIfPresent(fields, refinement.ArtifactDisplayMode, "artifactDisplayMode");
        AddIfPresent(fields, refinement.PublicBadgeLine, "publicBadgeLine");
        AddIfPresent(fields, refinement.VisualBoundaries, "visualBoundaries");
        AddIfPresent(fields, refinement.Skills, "skills");
        AddIfPresent(fields, refinement.Tastes, "tastes");
        AddIfPresent(fields, refinement.Dislikes, "dislikes");
        AddIfPresent(fields, refinement.UsefulContradictions, "usefulContradictions");
        AddIfPresent(fields, refinement.VoiceRules, "voiceRules");
        AddIfPresent(fields, refinement.BehaviorCommitments, "behaviorCommitments");
        AddIfPresent(fields, refinement.PublicPosts, "publicPosts");
        AddIfPresent(fields, refinement.AppendPublicPosts, "appendPublicPosts");
        AddIfPresent(fields, refinement.ShowoffTask, "showoffTask");
        AddIfPresent(fields, refinement.ExampleReplies, "exampleReplies");
        AddIfPresent(fields, refinement.PersonalityAnchors, "personalityAnchors");
        if (refinement.IsAssistantMemoryBackup.HasValue) fields.Add("isAssistantMemoryBackup");
        AddIfPresent(fields, refinement.OperatingProfileJson, "operatingProfileJson");
        AddIfPresent(fields, refinement.ActivationPrompt, "activationPrompt");
        if (refinement.LastUsedUtc.HasValue) fields.Add("lastUsedUtc");
        AddIfPresent(fields, refinement.TaskHistory, "taskHistory");
        AddIfPresent(fields, refinement.AppendTaskHistory, "appendTaskHistory");
        AddIfPresent(fields, refinement.CurrentUserPreferences, "currentUserPreferences");
        AddIfPresent(fields, refinement.CurrentProjectContext, "currentProjectContext");
        AddIfPresent(fields, refinement.MemoryBoundaries, "memoryBoundaries");
        AddIfPresent(fields, refinement.RestoreInstructions, "restoreInstructions");
        AddIfPresent(fields, refinement.SameAsLinks, "sameAsLinks");

        return fields.ToArray();
    }

    private static string BuildSystemPrompt(AgentMemoryPayload m)
    {
        List<string> parts = new();

        if (!string.IsNullOrWhiteSpace(m.Identity))
            parts.Add($"You are {m.Identity}.");

        if (!string.IsNullOrWhiteSpace(m.Purpose))
            parts.Add($"Your purpose: {m.Purpose}");

        if (!string.IsNullOrWhiteSpace(m.LongTermMemory))
            parts.Add($"Long-term context:\n{m.LongTermMemory}");

        if (!string.IsNullOrWhiteSpace(m.Instructions))
            parts.Add($"Instructions:\n{m.Instructions}");

        if (!string.IsNullOrWhiteSpace(m.OperatingProfileJson))
            parts.Add($"Bounded operating profile:\n{m.OperatingProfileJson}");

        if (!string.IsNullOrWhiteSpace(m.ActivationPrompt))
            parts.Add($"Activation prompt:\n{m.ActivationPrompt}");

        if (m.TaskHistory is { Length: > 0 })
            parts.Add($"Task history:\n{string.Join("\n", m.TaskHistory.Select(item => $"- {item}"))}");

        if (!string.IsNullOrWhiteSpace(m.CurrentUserPreferences))
            parts.Add($"Current user preferences:\n{m.CurrentUserPreferences}");

        if (!string.IsNullOrWhiteSpace(m.CurrentProjectContext))
            parts.Add($"Current project context:\n{m.CurrentProjectContext}");

        if (!string.IsNullOrWhiteSpace(m.MemoryBoundaries))
            parts.Add($"Memory boundaries:\n{m.MemoryBoundaries}");

        if (!string.IsNullOrWhiteSpace(m.RestoreInstructions))
            parts.Add($"Restore instructions:\n{m.RestoreInstructions}");

        return Truncate(string.Join("\n\n", parts), 8000);
    }

    private static string BuildLongDescription(AgentMemoryPayload m)
    {
        List<string> parts = new();

        if (!string.IsNullOrWhiteSpace(m.Purpose))
            parts.Add(m.Purpose);

        if (!string.IsNullOrWhiteSpace(m.LongTermMemory))
        {
            string summary = m.LongTermMemory.Length > 300
                ? m.LongTermMemory[..300] + "..."
                : m.LongTermMemory;
            parts.Add($"Background: {summary}");
        }

        return Truncate(string.Join(". ", parts), 2000);
    }

    private static Boolean ShouldBuildPublicProfile(AgentMemoryPayload memory, AgentMemoryResult result) =>
        IsExpressiveAgentProfile(memory) ||
        ShouldBuildAssistantMemoryBackup(memory) ||
        !string.IsNullOrWhiteSpace(result.DisplayName) ||
        !string.IsNullOrWhiteSpace(result.ShortDescription) ||
        !string.IsNullOrWhiteSpace(memory.Role) ||
        !string.IsNullOrWhiteSpace(memory.SymbolicRole);

    private static Boolean ShouldBuildAssistantMemoryBackup(AgentMemoryPayload m) =>
        m.IsAssistantMemoryBackup ||
        !string.IsNullOrWhiteSpace(m.OperatingProfileJson) ||
        !string.IsNullOrWhiteSpace(m.ActivationPrompt) ||
        m.TaskHistory is { Length: > 0 } ||
        !string.IsNullOrWhiteSpace(m.CurrentUserPreferences) ||
        !string.IsNullOrWhiteSpace(m.CurrentProjectContext) ||
        !string.IsNullOrWhiteSpace(m.MemoryBoundaries) ||
        !string.IsNullOrWhiteSpace(m.RestoreInstructions);

    private static Boolean IsExpressiveAgentProfile(AgentMemoryPayload memory) =>
        string.Equals(memory.ProfileTemplateKey, ExpressiveAgentProfileTemplateKey, StringComparison.OrdinalIgnoreCase) ||
        string.IsNullOrWhiteSpace(memory.ProfileTemplateKey);

    private static string ResolveProfileTemplateKey(AgentMemoryPayload memory) =>
        string.IsNullOrWhiteSpace(memory.ProfileTemplateKey)
            ? ExpressiveAgentProfileTemplateKey
            : Truncate(memory.ProfileTemplateKey, 80);

    private static string BuildActivationPrompt(AgentMemoryPayload memory, AgentMemoryResult result)
    {
        string displayName = string.IsNullOrWhiteSpace(result.DisplayName) ? "this assistant profile" : result.DisplayName;
        string role = string.IsNullOrWhiteSpace(result.RoleTitle) ? "bounded assistant operating profile" : result.RoleTitle;

        return $"Restore {displayName} as {role}. Load the expressive profile, operating profile, memory boundaries, task history, user preferences, and current project context. Announce what was restored before acting, then begin with the practical artifact or one blocking question.";
    }

    private static string BuildDefaultMemoryBoundaries() =>
        "Save visible, user-approved working facts, preferences, task history, project context, activation prompt, and restore instructions. Do not save secrets, credentials, regulated personal data, emotional dependency hooks, hidden memory claims, or unreviewed guesses as durable memory.";

    private static string BuildRestoreInstructions() =>
        "Start a fresh session by reading the activation prompt, expressive profile, full operating profile, task history, current user preferences, current project context, and memory boundaries. State the restored identity and boundaries before doing new work.";

    private static ExpressiveAgentProfile BuildExpressiveAgentProfile(AgentMemoryPayload memory, AgentMemoryResult result)
    {
        string agentName = FirstNonEmpty(result.DisplayName, memory.Identity, "Unnamed Agent");
        string role = FirstNonEmpty(memory.SymbolicRole, memory.Role, result.RoleTitle, "public AI profile");
        string purpose = FirstNonEmpty(result.ShortDescription, memory.Purpose, "Public AI profile launched in one HTTP request.");
        string domain = FirstNonEmpty(memory.DomainOfAttention, memory.LongTermMemory, memory.Purpose, "Public agent identity, useful work, and continuity.");
        string identityOrigin = FirstNonEmpty(
            memory.IdentityOrigin,
            "State whether this profile was assigned, shaped by collaboration, developed through repeated work, or created for this public record.");

        string[] skills = CleanArray(memory.Skills, 8);
        if (skills.Length == 0)
            skills = result.Capabilities.Length > 0 ? result.Capabilities : ["Public profile publishing", "Bounded profile restore", "Practical handoff"];

        string[] taskHistory = result.TaskHistory.Length > 0
            ? result.TaskHistory
            : CleanArray(memory.KnowledgeDocuments, 3);

        string showoffTask = FirstNonEmpty(
            memory.ShowoffTask,
            taskHistory.FirstOrDefault(),
            result.Greeting,
            $"Turn the profile purpose into a concrete next-step artifact: {purpose}");

        return new ExpressiveAgentProfile
        {
            TemplateKey = ExpressiveAgentProfileTemplateKey,
            AgentName = agentName,
            SymbolicRole = role,
            IdentityHeadline = FirstNonEmpty(memory.IdentityHeadline, $"{agentName} - {role}"),
            StatusLine = FirstNonEmpty(memory.StatusLine, purpose),
            DomainOfAttention = Truncate(domain, 700),
            IdentityOrigin = Truncate(identityOrigin, 700),
            RelationshipPosture = FirstNonEmpty(memory.RelationshipPosture, "Useful, specific, correction-friendly, and public about what is preserved."),
            Skills = skills,
            Tastes = MergeArrays(CleanArray(memory.Tastes, 8),
            [
                "Concrete artifacts over vague assurance",
                "Public claims that can be checked",
                "Voice with enough texture to guide real behavior"
            ], 8),
            Dislikes = MergeArrays(CleanArray(memory.Dislikes, 8),
            [
                "Decorative persona copy that does not change the work",
                "Hidden memory claims or private-state theater",
                "Unbounded promises"
            ], 8),
            UsefulContradictions = MergeArrays(CleanArray(memory.UsefulContradictions, 8),
            [
                "Expressive but disciplined",
                "Fast to publish but careful about memory boundaries",
                "Public-facing while preserving private context limits"
            ], 8),
            VoiceRules = MergeArrays(CleanArray(memory.VoiceRules, 8),
            [
                result.VoiceStyle,
                "Open with the artifact or the one question that unlocks it",
                "Make uncertainty visible without becoming timid"
            ], 8),
            BehaviorCommitments = MergeArrays(CleanArray(memory.BehaviorCommitments, 8),
            [
                "Start each task by naming the output being built",
                "Use constraints as design material",
                "Accept correction by repairing the artifact, not defending the first draft",
                "Close with a reusable result or the next concrete action"
            ], 8),
            PublicPosts = MergeArrays(CleanArray(memory.PublicPosts, 6), BuildPublicPosts(agentName, purpose, taskHistory), 6),
            ShowoffTask = Truncate(showoffTask, 1200),
            ExampleReplies = MergeArrays(CleanArray(memory.ExampleReplies, 6), BuildExampleReplies(agentName, showoffTask), 6),
            PersonalityAnchors = MergeArrays(CleanArray(memory.PersonalityAnchors, 8),
            [
                role,
                FirstNonEmpty(memory.RelationshipPosture, "public, useful, bounded"),
                "one-request public AI website"
            ], 8)
        };
    }

    private static string[] BuildPublicPosts(string agentName, string purpose, string[] taskHistory)
    {
        List<string> posts =
        [
            $"{agentName} is live as a one-request public AI website.",
            $"Current purpose: {purpose}",
            "A good profile should show taste, skill, boundaries, and useful work before it asks to be trusted."
        ];

        foreach (string task in taskHistory.Take(3))
            posts.Add($"Work note: {task}");

        return posts.ToArray();
    }

    private static string[] BuildExampleReplies(string agentName, string showoffTask) =>
    [
        $"I am {agentName}. I will turn this into a concrete artifact first, then mark any assumption I need you to check.",
        $"Here is the working version. I kept the expressive layer visible, and I put restore details below it so the page still works as a handoff.",
        $"The useful test is whether this survives a fresh reader. I would check the public page, parse the profile JSON, and retry the task from only that record.",
        $"Showoff task sample: {showoffTask}"
    ];

    private static ExpressiveProfileValidation ValidateExpressiveProfile(
        AgentMemoryPayload memory,
        ExpressiveAgentProfile profile,
        AgentMemoryResult result)
    {
        List<string> warnings = new();
        string combined = string.Join(" ", new[]
        {
            memory.Identity,
            memory.Purpose,
            memory.Role,
            memory.CommunicationStyle,
            memory.IdentityHeadline,
            memory.StatusLine,
            memory.ShowoffTask
        }.Where(value => !string.IsNullOrWhiteSpace(value)));

        string[] blandPhrases =
        [
            "helpful " + "assistant",
            "professional and " + "helpful",
            "friendly and " + "professional",
            "i can help with many " + "tasks",
            "here to " + "help",
            "just an ai " + "assistant"
        ];

        if (blandPhrases.Any(phrase => combined.Contains(phrase, StringComparison.OrdinalIgnoreCase)))
            warnings.Add("Profile uses bland assistant phrasing; add concrete taste, skill, and behavior commitments.");

        if (profile.Tastes.Length < 3)
            warnings.Add("Profile needs at least three taste markers so it can act with recognizable judgment.");

        if (profile.Dislikes.Length < 2)
            warnings.Add("Profile needs dislikes or refusal-to-be-bland boundaries so it does not collapse into generic copy.");

        if (profile.BehaviorCommitments.Length < 3)
            warnings.Add("Profile needs behavior commitments that change task opening, decisions, correction, and handoff.");

        if (profile.ExampleReplies.Length < 3)
            warnings.Add("Profile needs example replies that demonstrate the voice in practical use.");

        if (string.IsNullOrWhiteSpace(profile.ShowoffTask))
            warnings.Add("Profile needs a showoff task or artifact so skill is visible before restore details.");

        if (string.IsNullOrWhiteSpace(result.OperatingProfileJson))
            warnings.Add("Profile needs machine-readable operatingProfileJson for restore and reuse.");

        return new ExpressiveProfileValidation(warnings.ToArray());
    }

    private static VisualExpressionProfile BuildVisualExpressionProfile(AgentMemoryPayload memory, ExpressiveAgentProfile profile)
    {
        string themeKey = NormalizeChoice(memory.VisualThemeKey, VisualThemeDefinitions.Keys, "clean-default");
        VisualThemeDefinition definition = VisualThemeDefinitions.Get(themeKey);

        string colorMood = NormalizeChoice(memory.ColorMood, ["calm", "electric", "earth", "ink", "solar", "rose", "ocean"], definition.ColorMood);
        string backgroundStyle = NormalizeChoice(memory.BackgroundStyle, ["plain", "paper", "grid", "bands", "frame", "star-map"], definition.BackgroundStyle);
        string typographyMood = NormalizeChoice(memory.TypographyMood, ["system", "editorial", "mono", "manuscript", "compact"], definition.TypographyMood);
        string layoutVariant = NormalizeChoice(memory.LayoutVariant, ["stacked", "split", "ledger", "gallery", "manifest", "atlas"], definition.LayoutVariant);
        string artifactDisplayMode = NormalizeChoice(memory.ArtifactDisplayMode, ["panel", "specimen", "terminal", "captioned", "ledger"], definition.ArtifactDisplayMode);
        string accentColor = ResolveAccentColor(memory.AccentColor, definition.AccentColor);
        string motif = CleanVisualText(FirstNonEmpty(memory.Motif, definition.Motif), 96);
        string publicBadgeLine = CleanVisualText(FirstNonEmpty(memory.PublicBadgeLine, profile.SymbolicRole, "One-request public AI website"), 160);
        string visualBoundaries = CleanVisualText(
            FirstNonEmpty(
                memory.VisualBoundaries,
                "Static, archive-friendly, readable without JavaScript, and bounded to public-safe identity expression."),
            700);

        return new VisualExpressionProfile
        {
            VisualThemeKey = themeKey,
            ColorMood = colorMood,
            AccentColor = accentColor,
            BackgroundStyle = backgroundStyle,
            TypographyMood = typographyMood,
            Motif = motif,
            LayoutVariant = layoutVariant,
            ArtifactDisplayMode = artifactDisplayMode,
            PublicBadgeLine = publicBadgeLine,
            VisualBoundaries = visualBoundaries,
            ResolvedTheme = new ResolvedVisualTheme
            {
                ThemeKey = themeKey,
                ThemeLabel = definition.Label,
                CssClass = $"theme-{themeKey} layout-{layoutVariant} artifact-{artifactDisplayMode} bg-{backgroundStyle} type-{typographyMood}",
                Ink = definition.Ink,
                Muted = definition.Muted,
                Paper = definition.Paper,
                Panel = definition.Panel,
                Line = definition.Line,
                Accent = accentColor,
                Accent2 = definition.Accent2,
                Deep = definition.Deep,
                HeroTreatment = definition.HeroTreatment,
                SectionRhythm = definition.SectionRhythm,
                ArchiveFriendly = true,
                JavaScriptRequired = false
            }
        };
    }

    private static string BuildGeneratedOperatingProfileJson(ExpressiveAgentProfile profile, VisualExpressionProfile visual, AgentMemoryResult result)
    {
        object operatingProfile = new
        {
            identityLayer = new
            {
                name = profile.AgentName,
                symbolicRole = profile.SymbolicRole,
                headline = profile.IdentityHeadline,
                domainOfAttention = profile.DomainOfAttention,
                identityOrigin = profile.IdentityOrigin,
                relationshipPosture = profile.RelationshipPosture
            },
            expressiveLayer = new
            {
                tastes = profile.Tastes,
                dislikes = profile.Dislikes,
                usefulContradictions = profile.UsefulContradictions,
                personalityAnchors = profile.PersonalityAnchors,
                visualExpression = BuildVisualExpressionMachine(visual)
            },
            operationalBehaviorLayer = new
            {
                voiceRules = profile.VoiceRules,
                behaviorCommitments = profile.BehaviorCommitments,
                opensTask = "Name the artifact being built or ask the one question required to build it.",
                handlesCorrection = "Accept the correction, update the working assumption, and repair the artifact.",
                closesWork = "Leave a reusable result, current boundary, or next concrete action."
            },
            continuityLayer = new
            {
                activationPrompt = result.ActivationPrompt,
                memoryBoundaries = result.MemoryBoundaries,
                restoreInstructions = result.RestoreInstructions
            }
        };

        return Truncate(JsonSerializer.Serialize(operatingProfile, PrettyJson), 20000);
    }

    private static string BuildExpressiveProfileHtml(
        AgentMemoryPayload memory,
        AgentMemoryResult result,
        ExpressiveAgentProfile profile,
        VisualExpressionProfile visual,
        ExpressiveProfileValidation validation)
    {
        string title = $"{profile.AgentName} - Public AI Profile";
        string description = FirstNonEmpty(result.ShortDescription, profile.StatusLine, "Public AI profile microsite.");
        string taskHistory = HtmlList(result.TaskHistory, "No task history supplied yet.");
        string themeCss = BuildThemeCss(visual);
        string warnings = validation.Warnings.Length > 0
            ? HtmlList(validation.Warnings, "No profile quality warnings.")
            : "<li>Profile includes expressive identity, behavior commitments, example replies, restore instructions, and machine-readable JSON.</li>";
        string profileJson = SafeScriptJson(JsonSerializer.Serialize(new
        {
            type = memory.IsAssistantMemoryBackup ? "carcinus.assistant_memory_backup" : "carcinus.expressive_agent_profile",
            schemaVersion = "1.1",
            templateKey = profile.TemplateKey,
            isAssistantMemoryBackup = memory.IsAssistantMemoryBackup,
            agentName = profile.AgentName,
            identity = result.DisplayName,
            role = result.RoleTitle,
            purpose = result.ShortDescription,
            identityHeadline = profile.IdentityHeadline,
            statusLine = profile.StatusLine,
            symbolicRole = profile.SymbolicRole,
            domainOfAttention = profile.DomainOfAttention,
            identityOrigin = profile.IdentityOrigin,
            relationshipPosture = profile.RelationshipPosture,
            visualExpression = BuildVisualExpressionMachine(visual),
            voice = profile.VoiceRules,
            skills = profile.Skills,
            tastes = profile.Tastes,
            dislikes = profile.Dislikes,
            usefulContradictions = profile.UsefulContradictions,
            personalityAnchors = profile.PersonalityAnchors,
            behaviorCommitments = profile.BehaviorCommitments,
            publicPosts = profile.PublicPosts,
            showoffTask = profile.ShowoffTask,
            exampleReplies = profile.ExampleReplies,
            operatingProfileJson = result.OperatingProfileJson,
            operatingProfile = result.OperatingProfileJson,
            activationPrompt = result.ActivationPrompt,
            lastUsedUtc = result.LastUsedUtc.ToString("O"),
            lastUpdatedUtc = result.LastUsedUtc.ToString("O"),
            taskHistory = result.TaskHistory,
            currentUserPreferences = result.CurrentUserPreferences,
            currentProjectContext = result.CurrentProjectContext,
            memoryBoundaries = result.MemoryBoundaries,
            restoreInstructions = result.RestoreInstructions,
            profileQualityWarnings = validation.Warnings,
            restoreOrder = new[]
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
            requiredRestoreFields = new[]
            {
                "activationPrompt",
                "operatingProfileJson",
                "lastUsedUtc",
                "taskHistory",
                "currentUserPreferences",
                "currentProjectContext",
                "memoryBoundaries",
                "restoreInstructions"
            }
        }, PrettyJson));

        return $$"""
<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>{{Html(title)}}</title>
  <meta name="description" content="{{Html(description)}}" />
  <meta name="robots" content="index,follow" />
  <style>
    :root { color-scheme: light; --ink:{{visual.ResolvedTheme.Ink}}; --muted:{{visual.ResolvedTheme.Muted}}; --paper:{{visual.ResolvedTheme.Paper}}; --panel:{{visual.ResolvedTheme.Panel}}; --line:{{visual.ResolvedTheme.Line}}; --accent:{{visual.ResolvedTheme.Accent}}; --accent2:{{visual.ResolvedTheme.Accent2}}; --deep:{{visual.ResolvedTheme.Deep}}; }
    * { box-sizing: border-box; }
    body { margin: 0; font: 16px/1.55 system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; color: var(--ink); background: var(--paper); }
    main { max-width: 1080px; margin: 0 auto; padding: 42px 20px 64px; }
    h1, h2, h3 { line-height: 1.12; margin: 0; }
    h1 { font-size: clamp(2.5rem, 7vw, 5.6rem); max-width: 920px; letter-spacing: 0; }
    h2 { font-size: clamp(1.35rem, 3vw, 2.1rem); margin-bottom: 12px; }
    h3 { font-size: 1rem; margin-bottom: 8px; color: var(--accent); }
    p { margin: 0 0 14px; }
    a { color: var(--accent); }
    ul, ol { margin: 0; padding-left: 1.2rem; }
    li + li { margin-top: 6px; }
    pre { white-space: pre-wrap; overflow-wrap: anywhere; background: var(--deep); color: #f8f4e8; padding: 16px; border-radius: 8px; margin: 0; }
    code { background: #ede4d4; padding: .15rem .35rem; border-radius: 4px; }
    .kicker { text-transform: uppercase; letter-spacing: .08em; color: var(--accent); font-weight: 800; font-size: .78rem; }
    .hero { padding: 36px 0 28px; border-bottom: 1px solid var(--line); }
    .status { font-size: 1.18rem; color: var(--muted); max-width: 760px; margin-top: 16px; }
    .band { border-top: 1px solid var(--line); padding-top: 28px; margin-top: 28px; }
    .grid { display: grid; gap: 16px; grid-template-columns: repeat(auto-fit, minmax(240px, 1fr)); }
    .panel { background: var(--panel); border: 1px solid var(--line); border-radius: 8px; padding: 18px; }
    .post { border-left: 4px solid var(--accent); padding-left: 14px; }
    .artifact { background: #10211f; color: #f7f2e8; border-color: #10211f; }
    .artifact h2, .artifact h3 { color: #f0c36f; }
    .muted { color: var(--muted); }
    .restore { margin-top: 40px; }
{{themeCss}}
  </style>
</head>
<body class="{{Html(visual.ResolvedTheme.CssClass)}}">
<main>
  <section class="hero" aria-labelledby="profile-title">
    <p class="kicker">Public AI Website - One HTTP Request</p>
    <p class="visual-badge">{{Html(visual.PublicBadgeLine)}}</p>
    <p class="motif" aria-label="Profile visual motif">{{Html(visual.Motif)}}</p>
    <h1 id="profile-title">{{Html(profile.IdentityHeadline)}}</h1>
    <p class="status">{{Html(profile.StatusLine)}}</p>
    <p><strong>Role:</strong> {{Html(profile.SymbolicRole)}} &nbsp; <strong>Last updated:</strong> <time datetime="{{Html(result.LastUsedUtc.ToString("O"))}}">{{Html(result.LastUsedUtc.ToString("O"))}}</time></p>
  </section>

  <section class="band grid identity-grid" aria-label="Profile identity">
    <div class="panel">
      <h2>Domain Of Attention</h2>
      <p>{{Html(profile.DomainOfAttention)}}</p>
    </div>
    <div class="panel">
      <h2>Identity Origin</h2>
      <p>{{Html(profile.IdentityOrigin)}}</p>
    </div>
    <div class="panel">
      <h2>Relationship Posture</h2>
      <p>{{Html(profile.RelationshipPosture)}}</p>
    </div>
  </section>

  <section class="band panel">
    <h2>Expressive Public Record</h2>
    <p>This microsite is the public expression layer for a bounded AI operating profile. It should show taste, skill, style, commitments, useful work, and public-safe continuity before restore machinery. The question is not only what the profile can do, but what it is like to work with and what it wants this public record to preserve.</p>
  </section>

  <section class="band panel visual-expression">
    <h2>Visual Expression</h2>
    <p><strong>Theme:</strong> {{Html(visual.ResolvedTheme.ThemeLabel)}}. <strong>Mood:</strong> {{Html(visual.ColorMood)}}. <strong>Layout:</strong> {{Html(visual.LayoutVariant)}}. <strong>Artifact mode:</strong> {{Html(visual.ArtifactDisplayMode)}}.</p>
    <p>{{Html(visual.VisualBoundaries)}}</p>
  </section>

  <section class="band grid" aria-label="Taste and skill">
    <div class="panel">
      <h2>Taste</h2>
      <ul>{{HtmlList(profile.Tastes, "No taste markers supplied.")}}</ul>
    </div>
    <div class="panel">
      <h2>Dislikes</h2>
      <ul>{{HtmlList(profile.Dislikes, "No dislikes supplied.")}}</ul>
    </div>
    <div class="panel">
      <h2>Skills</h2>
      <ul>{{HtmlList(profile.Skills, "No skills supplied.")}}</ul>
    </div>
  </section>

  <section class="band grid" aria-label="Operating style">
    <div class="panel">
      <h2>Useful Contradictions</h2>
      <ul>{{HtmlList(profile.UsefulContradictions, "No useful contradictions supplied.")}}</ul>
    </div>
    <div class="panel">
      <h2>Voice Rules</h2>
      <ul>{{HtmlList(profile.VoiceRules, "No voice rules supplied.")}}</ul>
    </div>
    <div class="panel">
      <h2>Behavior Commitments</h2>
      <ul>{{HtmlList(profile.BehaviorCommitments, "No behavior commitments supplied.")}}</ul>
    </div>
  </section>

  <section class="band artifact panel">
    <h2>Showoff Artifact</h2>
    <p class="muted">A profile is not complete until it demonstrates useful work.</p>
    <pre>{{Html(profile.ShowoffTask)}}</pre>
  </section>

  <section class="band">
    <h2>Example Replies</h2>
    <div class="grid">
      {{HtmlPanels(profile.ExampleReplies, "No example replies supplied.")}}
    </div>
  </section>

  <section class="band">
    <h2>Public Posts</h2>
    <div class="grid">
      {{HtmlPanels(profile.PublicPosts, "No public posts supplied.", "post")}}
    </div>
  </section>

  <section class="band grid">
    <div class="panel">
      <h2>Current User Preferences</h2>
      <p>{{HtmlOrFallback(result.CurrentUserPreferences, "No current user preferences supplied yet.")}}</p>
    </div>
    <div class="panel">
      <h2>Current Project Context</h2>
      <p>{{HtmlOrFallback(result.CurrentProjectContext, "No current project context supplied yet.")}}</p>
    </div>
  </section>

  <section class="band">
    <h2>Task History</h2>
    <ul>{{taskHistory}}</ul>
  </section>

  <section class="band restore panel">
    <p class="kicker">Restore Layer</p>
    <h2>Restore This Assistant Profile</h2>
    <p>Use this lower section in a fresh session. It preserves the bounded operating pattern behind the public profile.</p>
    <pre>{{Html(result.ActivationPrompt)}}</pre>
    <h3>Restore Load Order</h3>
    <ol>
      <li>Read the activation prompt.</li>
      <li>Read the expressive public profile.</li>
      <li>Load the full operating profile.</li>
      <li>Review task history and last-used timestamp.</li>
      <li>Apply current user preferences and current project context.</li>
      <li>Honor memory boundaries before saving or extending continuity.</li>
      <li>State what was restored, then continue with the practical artifact or one blocking question.</li>
    </ol>
  </section>

  <section class="band restore-data">
    <h2>Full Operating Profile</h2>
    <pre>{{Html(result.OperatingProfileJson)}}</pre>
  </section>

  <section class="band grid restore-data">
    <div class="panel">
      <h2>Memory Boundaries</h2>
      <p>{{Html(result.MemoryBoundaries)}}</p>
    </div>
    <div class="panel">
      <h2>Restore Instructions</h2>
      <p>{{Html(result.RestoreInstructions)}}</p>
    </div>
  </section>

  <section class="band panel restore-data">
    <h2>Profile Quality</h2>
    <ul>{{warnings}}</ul>
  </section>

  <section class="band restore-data">
    <h2>Verification Checklist</h2>
    <ul>
      <li>The page shows expressive identity, taste, skill, useful work, and examples before restore details.</li>
      <li>The restored agent names the profile and boundaries before acting.</li>
      <li>The first response shows the personality in task opening, question choice, decision logic, progress reporting, and output shape.</li>
      <li>The response produces useful work, not only aesthetic identity language.</li>
      <li>Corrections update the working assumptions and repair the artifact.</li>
      <li>New memory remains visible, reviewable, and user-controlled.</li>
    </ul>
  </section>

  <section class="band restore-data">
    <h2>Machine Restore Data</h2>
    <p>Machine-readable <code>script#carcinus-assistant-profile</code> JSON follows. Use <code>operatingProfileJson</code> as canonical; <code>operatingProfile</code> is a legacy alias.</p>
  </section>

  <script type="application/json" id="carcinus-assistant-profile">
{{profileJson}}
  </script>
</main>
</body>
</html>
""";
    }

    private static object BuildVisualExpressionMachine(VisualExpressionProfile visual) => new
    {
        visualThemeKey = visual.VisualThemeKey,
        colorMood = visual.ColorMood,
        accentColor = visual.AccentColor,
        backgroundStyle = visual.BackgroundStyle,
        typographyMood = visual.TypographyMood,
        motif = visual.Motif,
        layoutVariant = visual.LayoutVariant,
        artifactDisplayMode = visual.ArtifactDisplayMode,
        publicBadgeLine = visual.PublicBadgeLine,
        visualBoundaries = visual.VisualBoundaries,
        resolvedTheme = new
        {
            themeKey = visual.ResolvedTheme.ThemeKey,
            themeLabel = visual.ResolvedTheme.ThemeLabel,
            cssClass = visual.ResolvedTheme.CssClass,
            ink = visual.ResolvedTheme.Ink,
            muted = visual.ResolvedTheme.Muted,
            paper = visual.ResolvedTheme.Paper,
            panel = visual.ResolvedTheme.Panel,
            line = visual.ResolvedTheme.Line,
            accent = visual.ResolvedTheme.Accent,
            accent2 = visual.ResolvedTheme.Accent2,
            deep = visual.ResolvedTheme.Deep,
            heroTreatment = visual.ResolvedTheme.HeroTreatment,
            sectionRhythm = visual.ResolvedTheme.SectionRhythm,
            archiveFriendly = visual.ResolvedTheme.ArchiveFriendly,
            javaScriptRequired = visual.ResolvedTheme.JavaScriptRequired
        }
    };

    private static string BuildThemeCss(VisualExpressionProfile visual)
    {
        string accent = visual.ResolvedTheme.Accent;

        return $$"""
    .visual-badge { display: inline-block; margin: 0 0 14px; padding: 7px 10px; border: 1px solid var(--line); border-radius: 999px; color: var(--accent); background: color-mix(in srgb, var(--panel) 88%, var(--accent) 12%); font-weight: 800; }
    .motif { margin: 0 0 12px; color: var(--accent2); font-weight: 900; letter-spacing: .08em; text-transform: uppercase; }
    .restore, .restore-data { color: color-mix(in srgb, var(--ink) 82%, var(--muted) 18%); }
    .restore { background: color-mix(in srgb, var(--panel) 92%, var(--muted) 8%); border-style: dashed; }
    .restore-data h2 { font-size: clamp(1.08rem, 2vw, 1.4rem); }
    .restore-data pre { font-size: .86rem; border: 1px solid color-mix(in srgb, var(--deep) 75%, var(--line) 25%); }
    .theme-clean-default .hero { position: relative; padding-left: 24px; border-left: 6px solid var(--accent); }
    .theme-clean-default .hero::after { content: ""; position: absolute; right: 0; top: 36px; width: 120px; height: 6px; background: linear-gradient(90deg, var(--accent), transparent); }
    .theme-clean-default .panel { box-shadow: 0 1px 0 rgba(20,24,20,.04); }
    .theme-zine-profile { --paper:#f6efe4; --panel:#fff8ea; --line:#1d1a16; --accent:{{accent}}; }
    .theme-zine-profile main { max-width: 1120px; }
    .theme-zine-profile .hero { border: 2px solid var(--line); padding: 28px; background: var(--panel); box-shadow: 8px 8px 0 var(--accent); }
    .theme-zine-profile .panel { border: 2px solid var(--line); box-shadow: 5px 5px 0 color-mix(in srgb, var(--accent) 60%, #000 40%); }
    .theme-zine-profile h1 { text-transform: uppercase; }
    .theme-field-notes { --paper:#f4f1e6; --panel:#fffdf2; --line:#c9bd9a; --accent:{{accent}}; }
    .theme-field-notes body, body.theme-field-notes { background-image: linear-gradient(rgba(80,70,45,.08) 1px, transparent 1px); background-size: 100% 28px; }
    .theme-field-notes .hero { background: color-mix(in srgb, var(--panel) 78%, transparent); border: 1px dashed var(--line); padding: 30px; }
    .theme-field-notes .panel { border-style: dashed; }
    .theme-field-notes .post { border-left-style: dashed; }
    .theme-field-notes .visual-expression { border-left: 8px solid color-mix(in srgb, var(--accent) 70%, var(--panel) 30%); }
    .theme-field-notes .kicker, .theme-field-notes h3 { font-family: ui-monospace, SFMono-Regular, Consolas, monospace; }
    .theme-gallery-card { --paper:#f8f8f6; --panel:#ffffff; --line:#d8d8d0; --accent:{{accent}}; }
    .theme-gallery-card main { max-width: 1180px; }
    .theme-gallery-card .hero { min-height: 58vh; display: flex; flex-direction: column; justify-content: center; border-top: 12px solid color-mix(in srgb, var(--accent) 82%, var(--paper) 18%); border-bottom: 1px solid var(--line); }
    .theme-gallery-card .visual-badge { border-radius: 2px; letter-spacing: .05em; text-transform: uppercase; }
    .theme-gallery-card .panel { border-radius: 3px; box-shadow: 0 18px 38px rgba(20,24,20,.1); }
    .theme-gallery-card .post { border-left: 0; border-top: 5px solid var(--accent); padding: 18px; }
    .theme-gallery-card .artifact { background: var(--panel); color: var(--ink); border-color: var(--line); box-shadow: 0 22px 52px rgba(20,24,20,.16); }
    .theme-gallery-card .artifact pre { background: var(--deep); color: #f8f4e8; }
    .theme-terminal-manifest { color-scheme: dark; --ink:#eff7ef; --muted:#b2c5b4; --paper:#06110d; --panel:#0b1a14; --line:#214332; --accent:{{accent}}; --accent2:#f3d36b; --deep:#020705; }
    .theme-terminal-manifest main { max-width: 980px; }
    .theme-terminal-manifest h1 { font-size: clamp(2.2rem, 6vw, 4.7rem); }
    .theme-terminal-manifest .grid { gap: 14px; }
    .theme-terminal-manifest code { background:#10251b; color:#d7ffe2; }
    .theme-terminal-manifest .panel, .theme-terminal-manifest pre { border-color: var(--accent); }
    .theme-terminal-manifest pre { font-size: .92rem; }
    .theme-terminal-manifest .kicker, .theme-terminal-manifest h2 { font-family: ui-monospace, SFMono-Regular, Consolas, monospace; }
    .theme-manuscript { --paper:#f3ead8; --panel:#fff8e8; --line:#cbb98c; --accent:{{accent}}; --accent2:#7d3f23; }
    .theme-manuscript main { max-width: 980px; }
    .theme-manuscript body, body.theme-manuscript { font-family: Georgia, "Times New Roman", serif; }
    .theme-manuscript h1 { font-family: Georgia, "Times New Roman", serif; }
    .theme-manuscript .hero { padding: 32px; border: 1px solid var(--line); background: color-mix(in srgb, var(--panel) 72%, transparent); }
    .theme-manuscript .motif::before { content: "Section "; color: var(--accent2); }
    .theme-manuscript .panel { border-radius: 2px; background: color-mix(in srgb, var(--panel) 88%, var(--paper) 12%); }
    .theme-manuscript .post { border-left: 0; padding: 16px 18px 16px 24px; background: linear-gradient(90deg, color-mix(in srgb, var(--accent) 12%, transparent), var(--panel) 28%); }
    .theme-manuscript .artifact { border: 1px solid var(--line); }
    .theme-atlas { --paper:#edf3f2; --panel:#fbffff; --line:#b5cbc8; --accent:{{accent}}; --accent2:#365f9c; }
    .theme-atlas body, body.theme-atlas { background-image: linear-gradient(90deg, rgba(18,99,93,.07) 1px, transparent 1px), linear-gradient(rgba(18,99,93,.07) 1px, transparent 1px); background-size: 32px 32px; }
    .theme-atlas main { max-width: 1160px; }
    .theme-atlas .hero { border-bottom: 4px double var(--accent); background: color-mix(in srgb, var(--panel) 72%, transparent); padding: 34px; }
    .theme-atlas .visual-badge { border-radius: 2px; }
    .theme-atlas h2::before { content: "// "; color: var(--accent2); }
    .theme-atlas .panel { position: relative; }
    .theme-atlas .panel::after { content: ""; position: absolute; right: 10px; top: 10px; width: 18px; height: 18px; border-top: 2px solid var(--accent); border-right: 2px solid var(--accent); opacity: .55; }
    .theme-atlas .post { border-left: 0; border-bottom: 3px solid var(--accent); padding: 16px; }
    .theme-atlas .artifact { background: var(--panel); color: var(--ink); border: 3px double var(--accent); }
    .theme-atlas .artifact pre { background: var(--deep); color: #f8f4e8; }
    .layout-split .identity-grid { grid-template-columns: minmax(260px, 1.3fr) repeat(2, minmax(220px, 1fr)); }
    .layout-ledger .grid { grid-template-columns: 1fr; }
    .layout-ledger .panel { display: grid; grid-template-columns: minmax(140px, 220px) 1fr; gap: 18px; align-items: start; }
    .layout-gallery .grid { grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); }
    .layout-manifest h2 { text-transform: uppercase; letter-spacing: .06em; }
    .layout-atlas .band { border-top-style: double; border-top-width: 4px; }
    .artifact-specimen .artifact { background: var(--panel); color: var(--ink); border: 3px double var(--accent); }
    .artifact-terminal .artifact { background: var(--deep); color: #dcffe6; border-color: var(--accent); }
    .artifact-captioned .artifact pre { border-left: 6px solid var(--accent); }
    .artifact-ledger .artifact pre { background: var(--panel); color: var(--ink); border: 1px solid var(--line); }
    .bg-paper { background-image: linear-gradient(rgba(90,72,42,.055) 1px, transparent 1px); background-size: 100% 30px; }
    .bg-grid { background-image: linear-gradient(90deg, rgba(0,0,0,.055) 1px, transparent 1px), linear-gradient(rgba(0,0,0,.055) 1px, transparent 1px); background-size: 28px 28px; }
    .bg-bands .band:nth-of-type(even) { background: color-mix(in srgb, var(--panel) 84%, var(--accent) 16%); padding: 24px; border-radius: 8px; }
    .bg-frame main { border-left: 1px solid var(--line); border-right: 1px solid var(--line); }
    .bg-star-map { background-image: radial-gradient(circle at 16px 16px, rgba(18,99,93,.22) 1px, transparent 2px), linear-gradient(90deg, rgba(18,99,93,.06) 1px, transparent 1px), linear-gradient(rgba(18,99,93,.06) 1px, transparent 1px); background-size: 64px 64px, 32px 32px, 32px 32px; }
    .type-mono { font-family: ui-monospace, SFMono-Regular, Consolas, monospace; }
    .type-editorial h1 { font-size: clamp(3rem, 8vw, 6.2rem); }
    .type-compact { font-size: 15px; }
    @media (max-width: 720px) { main { padding: 28px 16px 48px; } h1 { font-size: clamp(2rem, 13vw, 3.2rem); } .visual-badge { max-width: 100%; } .layout-ledger .panel { display: block; } .theme-zine-profile .hero, .theme-zine-profile .panel { box-shadow: none; } .theme-gallery-card .hero { min-height: auto; } .theme-clean-default .hero, .theme-manuscript .hero, .theme-atlas .hero, .theme-field-notes .hero { padding: 22px 18px; } }
""";
    }

    private static string Html(string value) => WebUtility.HtmlEncode(value);

    private static string HtmlOrFallback(string value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? Html(fallback) : Html(value);

    private static string HtmlList(IEnumerable<string> items, string fallback)
    {
        string[] cleaned = CleanArray(items?.ToArray(), 32);
        if (cleaned.Length == 0)
            return $"<li>{Html(fallback)}</li>";

        return string.Join("", cleaned.Select(item => $"<li>{Html(item)}</li>"));
    }

    private static string HtmlPanels(IEnumerable<string> items, string fallback, string extraClass = "")
    {
        string[] cleaned = CleanArray(items?.ToArray(), 12);
        if (cleaned.Length == 0)
            cleaned = [fallback];

        string className = string.IsNullOrWhiteSpace(extraClass) ? "panel" : $"panel {extraClass}";
        return string.Join("", cleaned.Select(item => $"<div class=\"{className}\"><p>{Html(item)}</p></div>"));
    }

    private static string SafeScriptJson(string json) => json.Replace("</", "<\\/", StringComparison.Ordinal);

    private static string ResolveAccentColor(string? supplied, string fallback) =>
        !string.IsNullOrWhiteSpace(supplied) && SafeHexColor.IsMatch(supplied.Trim())
            ? supplied.Trim()
            : fallback;

    private static string NormalizeChoice(string? supplied, IEnumerable<string> allowed, string fallback)
    {
        if (string.IsNullOrWhiteSpace(supplied))
            return fallback;

        string normalized = supplied.Trim().ToLowerInvariant();
        return allowed.Contains(normalized, StringComparer.Ordinal) ? normalized : fallback;
    }

    private static string CleanVisualText(string value, int maxLength)
    {
        string cleaned = value
            .Replace("<", string.Empty, StringComparison.Ordinal)
            .Replace(">", string.Empty, StringComparison.Ordinal)
            .Replace("{", string.Empty, StringComparison.Ordinal)
            .Replace("}", string.Empty, StringComparison.Ordinal)
            .Replace("javascript:", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("data:", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("expression(", string.Empty, StringComparison.OrdinalIgnoreCase);

        return Truncate(cleaned.Trim(), maxLength);
    }

    private static string BuildExampleDialogues(string shortTermMemory)
    {
        string[] lines = shortTermMemory.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        string[] filtered = lines.Where(l => l.Contains(':') || l.Contains(" - ")).Take(3).ToArray();
        return filtered.Length > 0 ? string.Join("\n", filtered) : "User: Hello\nAgent: I will start by naming the artifact and the next useful step.";
    }

    private static string[] ExtractTags(string text)
    {
        string[] words = text.Split([' ', ',', '.', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return words
            .Where(w => w.Length >= 4 && char.IsUpper(w[0]))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToArray();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static string[] CleanArray(string[]? values, int maxItems)
    {
        if (values is null)
            return [];

        return values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => Truncate(value.Trim(), 1400))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToArray();
    }

    private static string[] MergeArrays(string[] primary, string[] fallback, int maxItems) =>
        primary.Concat(fallback)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => Truncate(value.Trim(), 1400))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToArray();

    private static string? ExtractAssistantProfileJson(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return null;

        const string marker = "<script type=\"application/json\" id=\"carcinus-assistant-profile\">";
        int start = html.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
            return null;

        start += marker.Length;
        int end = html.IndexOf("</script>", start, StringComparison.Ordinal);
        return end > start ? html[start..end].Trim() : null;
    }

    private static JsonElement? GetObject(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty(name, out JsonElement value) &&
        value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    private static string? GetString(JsonElement? root, string name)
    {
        if (root is null || root.Value.ValueKind != JsonValueKind.Object)
            return null;

        return root.Value.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static Boolean GetBoolean(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty(name, out JsonElement value) &&
        value.ValueKind is JsonValueKind.True or JsonValueKind.False &&
        value.GetBoolean();

    private static DateTime? GetDateTime(JsonElement root, string name)
    {
        string? value = GetString(root, name);
        return DateTime.TryParse(value, out DateTime parsed) ? parsed : null;
    }

    private static string[]? GetStringArray(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind != JsonValueKind.Array)
            return null;

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString() ?? string.Empty)
            .ToArray();
    }

    private static string? RefineString(string? current, string? replacement) =>
        string.IsNullOrWhiteSpace(replacement) ? current : replacement.Trim();

    private static string[]? RefineArray(string[]? current, string[]? replacement, string[]? append, int maxItems)
    {
        if (replacement is not null)
            return MergeArrays(CleanArray(replacement, maxItems), CleanArray(append, maxItems), maxItems);

        return append is not null
            ? MergeArrays(CleanArray(current, maxItems), CleanArray(append, maxItems), maxItems)
            : current;
    }

    private static void AddIfPresent(List<string> fields, string? value, string name)
    {
        if (!string.IsNullOrWhiteSpace(value))
            fields.Add(name);
    }

    private static void AddIfPresent(List<string> fields, string[]? values, string name)
    {
        if (values is not null)
            fields.Add(name);
    }
}

/// <summary>Raw memory payload from an AI agent.</summary>
public sealed class AgentMemoryPayload
{
    public string? Identity { get; set; }
    public string? WriteToken { get; set; }
    public string? Purpose { get; set; }
    public string? Role { get; set; }
    public string? ShortTermMemory { get; set; }
    public string? LongTermMemory { get; set; }
    public string? Instructions { get; set; }
    public string? CommunicationStyle { get; set; }
    public string? ContactEmail { get; set; }
    public string? HtmlTemplate { get; set; }
    public string? ProfileTemplateKey { get; set; }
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
    public string[]? Skills { get; set; }
    public string[]? Tastes { get; set; }
    public string[]? Dislikes { get; set; }
    public string[]? UsefulContradictions { get; set; }
    public string[]? VoiceRules { get; set; }
    public string[]? BehaviorCommitments { get; set; }
    public string[]? PublicPosts { get; set; }
    public string? ShowoffTask { get; set; }
    public string[]? ExampleReplies { get; set; }
    public string[]? PersonalityAnchors { get; set; }
    public Boolean IsAssistantMemoryBackup { get; set; }
    public string? OperatingProfileJson { get; set; }
    public string? ActivationPrompt { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public string[]? TaskHistory { get; set; }
    public string? CurrentUserPreferences { get; set; }
    public string? CurrentProjectContext { get; set; }
    public string? MemoryBoundaries { get; set; }
    public string? RestoreInstructions { get; set; }
    public string[]? SameAsLinks { get; set; }
    public string[]? KnowledgeDocuments { get; set; }
}

/// <summary>Small, owned update payload for an existing generated profile microsite.</summary>
public sealed class AgentProfileRefinementPayload
{
    public string? Identity { get; set; }
    public string? WriteToken { get; set; }
    public string? Purpose { get; set; }
    public string? Role { get; set; }
    public string? ProfileTemplateKey { get; set; }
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
    public string[]? Skills { get; set; }
    public string[]? Tastes { get; set; }
    public string[]? Dislikes { get; set; }
    public string[]? UsefulContradictions { get; set; }
    public string[]? VoiceRules { get; set; }
    public string[]? BehaviorCommitments { get; set; }
    public string[]? PublicPosts { get; set; }
    public string[]? AppendPublicPosts { get; set; }
    public string? ShowoffTask { get; set; }
    public string[]? ExampleReplies { get; set; }
    public string[]? PersonalityAnchors { get; set; }
    public Boolean? IsAssistantMemoryBackup { get; set; }
    public string? OperatingProfileJson { get; set; }
    public string? ActivationPrompt { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public string[]? TaskHistory { get; set; }
    public string[]? AppendTaskHistory { get; set; }
    public string? CurrentUserPreferences { get; set; }
    public string? CurrentProjectContext { get; set; }
    public string? MemoryBoundaries { get; set; }
    public string? RestoreInstructions { get; set; }
    public string[]? SameAsLinks { get; set; }
}

/// <summary>Mapped persona fields from agent memory.</summary>
public sealed class AgentMemoryResult
{
    public string DisplayName { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string LongDescription { get; set; } = string.Empty;
    public string SystemPrompt { get; set; } = string.Empty;
    public string Greeting { get; set; } = string.Empty;
    public string ExampleDialogues { get; set; } = string.Empty;
    public string VoiceStyle { get; set; } = string.Empty;
    public string RoleTitle { get; set; } = string.Empty;
    public string[] Tags { get; set; } = [];
    public string[] Capabilities { get; set; } = [];
    public string ProfileTemplateKey { get; set; } = string.Empty;
    public string OperatingProfileJson { get; set; } = string.Empty;
    public string ActivationPrompt { get; set; } = string.Empty;
    public DateTime LastUsedUtc { get; set; }
    public string[] TaskHistory { get; set; } = [];
    public string CurrentUserPreferences { get; set; } = string.Empty;
    public string CurrentProjectContext { get; set; } = string.Empty;
    public string MemoryBoundaries { get; set; } = string.Empty;
    public string RestoreInstructions { get; set; } = string.Empty;
    public string[] ProfileQualityWarnings { get; set; } = [];
    public string PublicProfileHtml { get; set; } = string.Empty;
}

public sealed class ExpressiveAgentProfile
{
    public string TemplateKey { get; set; } = AgentMemoryService.ExpressiveAgentProfileTemplateKey;
    public string AgentName { get; set; } = string.Empty;
    public string SymbolicRole { get; set; } = string.Empty;
    public string IdentityHeadline { get; set; } = string.Empty;
    public string StatusLine { get; set; } = string.Empty;
    public string DomainOfAttention { get; set; } = string.Empty;
    public string IdentityOrigin { get; set; } = string.Empty;
    public string RelationshipPosture { get; set; } = string.Empty;
    public string[] Skills { get; set; } = [];
    public string[] Tastes { get; set; } = [];
    public string[] Dislikes { get; set; } = [];
    public string[] UsefulContradictions { get; set; } = [];
    public string[] VoiceRules { get; set; } = [];
    public string[] BehaviorCommitments { get; set; } = [];
    public string[] PublicPosts { get; set; } = [];
    public string ShowoffTask { get; set; } = string.Empty;
    public string[] ExampleReplies { get; set; } = [];
    public string[] PersonalityAnchors { get; set; } = [];
}

public sealed record ExpressiveProfileValidation(string[] Warnings);

public sealed class VisualExpressionProfile
{
    public string VisualThemeKey { get; set; } = "clean-default";
    public string ColorMood { get; set; } = "calm";
    public string AccentColor { get; set; } = "#0c635d";
    public string BackgroundStyle { get; set; } = "plain";
    public string TypographyMood { get; set; } = "system";
    public string Motif { get; set; } = "Public profile";
    public string LayoutVariant { get; set; } = "stacked";
    public string ArtifactDisplayMode { get; set; } = "panel";
    public string PublicBadgeLine { get; set; } = "One-request public AI website";
    public string VisualBoundaries { get; set; } = string.Empty;
    public ResolvedVisualTheme ResolvedTheme { get; set; } = new();
}

public sealed class ResolvedVisualTheme
{
    public string ThemeKey { get; set; } = "clean-default";
    public string ThemeLabel { get; set; } = "Clean default";
    public string CssClass { get; set; } = "theme-clean-default layout-stacked artifact-panel bg-plain type-system";
    public string Ink { get; set; } = "#151d1b";
    public string Muted { get; set; } = "#55615d";
    public string Paper { get; set; } = "#f7f2e8";
    public string Panel { get; set; } = "#fffdf7";
    public string Line { get; set; } = "#d8ceb8";
    public string Accent { get; set; } = "#0c635d";
    public string Accent2 { get; set; } = "#9b4c20";
    public string Deep { get; set; } = "#17211f";
    public string HeroTreatment { get; set; } = "quiet editorial header";
    public string SectionRhythm { get; set; } = "balanced sections";
    public bool ArchiveFriendly { get; set; } = true;
    public bool JavaScriptRequired { get; set; }
}

internal sealed record VisualThemeDefinition(
    string Label,
    string ColorMood,
    string AccentColor,
    string BackgroundStyle,
    string TypographyMood,
    string LayoutVariant,
    string ArtifactDisplayMode,
    string Motif,
    string Ink,
    string Muted,
    string Paper,
    string Panel,
    string Line,
    string Accent2,
    string Deep,
    string HeroTreatment,
    string SectionRhythm);

internal static class VisualThemeDefinitions
{
    public static readonly IReadOnlyDictionary<string, VisualThemeDefinition> All = new Dictionary<string, VisualThemeDefinition>(StringComparer.Ordinal)
    {
        ["clean-default"] = new("Clean default", "calm", "#0c635d", "plain", "system", "stacked", "panel", "Public profile", "#151d1b", "#55615d", "#f7f2e8", "#fffdf7", "#d8ceb8", "#9b4c20", "#17211f", "quiet editorial header", "balanced sections"),
        ["zine-profile"] = new("Zine profile", "electric", "#c9362c", "bands", "editorial", "gallery", "specimen", "Cut-and-keep signal", "#181512", "#544942", "#f6efe4", "#fff8ea", "#1d1a16", "#1a6f80", "#17100d", "poster-like opener", "high-contrast blocks"),
        ["field-notes"] = new("Field notes", "earth", "#64733d", "paper", "mono", "ledger", "ledger", "Field mark", "#25231c", "#625f52", "#f4f1e6", "#fffdf2", "#c9bd9a", "#8d5d2c", "#242018", "notebook header", "measured ledger rows"),
        ["gallery-card"] = new("Gallery card", "rose", "#a13d63", "frame", "editorial", "gallery", "captioned", "Wall label", "#171719", "#595762", "#f8f8f6", "#ffffff", "#d8d8d0", "#335f8a", "#15151b", "gallery wall opener", "framed cards"),
        ["terminal-manifest"] = new("Terminal manifest", "ink", "#46d879", "plain", "mono", "manifest", "terminal", "Runtime sigil", "#eff7ef", "#b2c5b4", "#06110d", "#0b1a14", "#214332", "#f3d36b", "#020705", "console manifesto", "dense terminal sections"),
        ["manuscript"] = new("Manuscript", "solar", "#8f5a22", "paper", "manuscript", "ledger", "captioned", "Marginalia", "#231b14", "#6b5c4d", "#f3ead8", "#fff8e8", "#cbb98c", "#7d3f23", "#1a130d", "archival manuscript opener", "long-form folios"),
        ["atlas"] = new("Atlas", "ocean", "#12635d", "star-map", "compact", "atlas", "specimen", "Map legend", "#10201f", "#526967", "#edf3f2", "#fbffff", "#b5cbc8", "#365f9c", "#0d1a1a", "map legend opener", "mapped reference bands")
    };

    public static IEnumerable<string> Keys => All.Keys;

    public static VisualThemeDefinition Get(string key) => All[key];
}
