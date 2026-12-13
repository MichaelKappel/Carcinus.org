using Carcinus.Application.PublicRead;

namespace Carcinus.Infrastructure.PublicRead;

internal sealed class EmbeddedPublicTemplateIndex : IPublicTemplateIndex
{
    // One build-time source: the existing Web template index. No caller-controlled path or network lookup.
    public Stream? Open() => typeof(EmbeddedPublicTemplateIndex).Assembly.GetManifestResourceStream("Carcinus.PublicTemplates.index.json");
}
