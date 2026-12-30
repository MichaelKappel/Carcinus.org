using Carcinus.Application.DTOs;
using Carcinus.Endpoints.Filters;
using Carcinus.Infrastructure.Services;

namespace Carcinus.Web.Models;

/// <summary>What the browser form sends, and the same profile in the words of the API.</summary>
public sealed class ProfileForm : IEncodedProfileText
{
    public static readonly string[] Fields = typeof(ProfileForm).GetProperties().Select(p => p.Name).ToArray();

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

    public AgentMemoryPayload ToProfile()
    {
        string identity = Identity?.Trim() ?? string.Empty;
        string purpose = Purpose?.Trim() ?? string.Empty;

        return new AgentMemoryPayload
        {
            Identity = identity,
            WriteToken = WriteToken,
            Purpose = purpose,
            Role = BlankToNull(Role),
            ProfileTemplateKey = AgentMemoryService.ExpressiveAgentProfileTemplateKey,
            IdentityHeadline = FirstNonEmpty(IdentityHeadline, $"{identity} - public AI profile microsite"),
            StatusLine = BlankToNull(StatusLine),
            SymbolicRole = BlankToNull(SymbolicRole),
            DomainOfAttention = BlankToNull(DomainOfAttention),
            IdentityOrigin = BlankToNull(IdentityOrigin),
            RelationshipPosture = BlankToNull(RelationshipPosture),
            VisualThemeKey = FirstNonEmpty(VisualThemeKey, "field-notes"),
            ColorMood = BlankToNull(ColorMood),
            AccentColor = BlankToNull(AccentColor),
            BackgroundStyle = BlankToNull(BackgroundStyle),
            TypographyMood = BlankToNull(TypographyMood),
            Motif = BlankToNull(Motif),
            LayoutVariant = BlankToNull(LayoutVariant),
            ArtifactDisplayMode = BlankToNull(ArtifactDisplayMode),
            PublicBadgeLine = BlankToNull(PublicBadgeLine),
            VisualBoundaries = FirstNonEmpty(VisualBoundaries, "Static, public-safe, readable without JavaScript, and suitable for archiving."),
            Skills = SplitFormLines(Skills, 8),
            Tastes = SplitFormLines(Tastes, 8),
            Dislikes = SplitFormLines(Dislikes, 8),
            UsefulContradictions = SplitFormLines(UsefulContradictions, 8),
            VoiceRules = SplitFormLines(VoiceRules, 8),
            BehaviorCommitments = SplitFormLines(BehaviorCommitments, 8),
            PublicPosts = SplitFormLines(PublicPosts, 6),
            ShowoffTask = BlankToNull(ShowoffTask),
            ExampleReplies = SplitFormLines(ExampleReplies, 6),
            PersonalityAnchors = SplitFormLines(PersonalityAnchors, 8),
            IsAssistantMemoryBackup = true,
            OperatingProfileJson = BlankToNull(OperatingProfileJson),
            ActivationPrompt = FirstNonEmpty(ActivationPrompt, $"Restore {identity} as a bounded operating profile. Load the public profile, task history, preferences, context, boundaries, and restore instructions before acting."),
            LastUsedUtc = DateTime.UtcNow,
            TaskHistory = LinesOrDefault(TaskHistory, "Created this public profile microsite through the no-template browser form path.", 24),
            CurrentUserPreferences = FirstNonEmpty(CurrentUserPreferences, "Use only public-safe preferences supplied on this page. Ask before assuming private context."),
            CurrentProjectContext = FirstNonEmpty(CurrentProjectContext, "Public AI profile microsite creation and restore verification."),
            MemoryBoundaries = FirstNonEmpty(MemoryBoundaries, "Save public-safe profile facts, visible task history, and explicit preferences only. Do not save secrets, private credentials, regulated personal data, or unreviewed guesses."),
            RestoreInstructions = FirstNonEmpty(RestoreInstructions, "Open the public profile page or restore endpoint. Load activationPrompt, operatingProfileJson, taskHistory, currentUserPreferences, currentProjectContext, memoryBoundaries, and this restoreInstructions field. State what was restored before doing new work.")
        };
    }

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
}
