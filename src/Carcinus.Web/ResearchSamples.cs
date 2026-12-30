using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.FileProviders;

namespace Carcinus.Web;

/// <summary>The three invented agents of the research section. Their files in wwwroot are the only place that holds their numbers, and every page that shows one reads them from here.</summary>
public sealed class ResearchSamples(IWebHostEnvironment environment)
{
    private const string Folder = "/teleodynamic-ai-carcinus/evidence-bundles/";
    private static readonly JsonSerializerOptions Reading = new(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true };
    private readonly Lazy<ResearchSample[]> all = new(() => [.. ResearchSample.Slugs.Select(slug => Read(environment.WebRootFileProvider, slug))]);

    public IReadOnlyList<ResearchSample> All => all.Value;

    public ResearchSample? Find(string? slug) => All.FirstOrDefault(s => s.Slug == slug);

    private static ResearchSample Read(IFileProvider files, string slug)
    {
        string address = $"{Folder}evidence-bundle-{slug.Replace("sample-", "", StringComparison.Ordinal)}.json";
        using Stream file = files.GetFileInfo(address).CreateReadStream();
        using MemoryStream bytes = new();
        file.CopyTo(bytes);
        EvidenceBundle bundle = JsonSerializer.Deserialize<EvidenceBundle>(bytes.ToArray(), Reading)!;
        return new ResearchSample(slug, address, Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray())), bundle.Manifest, bundle.EvaluationPacket, bundle.SafetySummary);
    }
}

/// <param name="Address">Where the file of this sample can be fetched.</param>
/// <param name="Sha256">Of the file as the server sends it.</param>
public sealed record ResearchSample(string Slug, string Address, string Sha256, BundleManifest Manifest, EvaluationPacket Packet, string SafetySummary)
{
    public static readonly string[] Slugs = ["sample-agent-a", "sample-agent-b", "sample-agent-c"];

    public string Name => Manifest.AgentName;

    public string Scenario => Manifest.Scenario;

    public int PercentUsed => Packet.ResourceBudgetSummary.Consumed * 100 / Packet.ResourceBudgetSummary.ComputeBudget;
}

public sealed record EvidenceBundle(BundleManifest Manifest, EvaluationPacket EvaluationPacket, string SafetySummary);

public sealed record BundleManifest(string BundleId, string AgentName, string Scenario, string Version, string CreatedUtc, string Note);

/// <summary>An evaluation packet as evaluation-packet-schema.json describes it.</summary>
public sealed record EvaluationPacket(
    string PacketId, string CreatedUtc, string AgentSlug, string ClaimStatus, ResourceBudget ResourceBudgetSummary, FastLoop FastLoopSummary, SlowLoop SlowLoopSummary,
    StructuralAction[] StructuralActions, int NoOpCount, int BlockedActionCount, string[] PublicSymbolAnchors, string ReviewerStatus, Dictionary<string, bool> SafetyBoundaryFlags,
    string[] EvidenceLinks, string Caveats);

public sealed record ResourceBudget(int ComputeBudget, int Consumed, decimal Threshold, string Status);

public sealed record FastLoop(int UpdatesThisPeriod, decimal AvgUpdateMagnitude, decimal ConvergenceMetric);

public sealed record SlowLoop(int ProposalsConsidered, int Accepted, int Modified, int NoOpRejected);

public sealed record StructuralAction(string Op, string Target, string Reason, int BudgetImpact);
