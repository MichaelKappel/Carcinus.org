namespace Carcinus.Domain.Interfaces;

public interface IJsonLdService
{
    string GenerateOrganizationSchema();
    string GenerateWebSiteSchema();
    string GenerateWebPageSchema(string title, string description, string url, string? lastUpdated = null);
    string GenerateProfilePageSchema(string name, string description, string url, string[]? sameAs = null);
    string GenerateBreadcrumbSchema(string[] pathSegments);
}
