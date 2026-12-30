using System.Text.Json;
using Carcinus.Domain.Uai;
using UAIX.UAI.Core;

namespace Carcinus.Web.Uai;

public static class UaixPackageEnvelopeValidator
{
    public const string PackageId = "UAIX.UAI";
    public const string PackageVersion = "1.0.5";

    public static UaixPackageEnvelopeValidation ValidateEnvelopeShape(UaiEnvelope envelope)
    {
        string json = JsonSerializer.Serialize(envelope, UaiEnvelopeFactory.JsonOptions);
        UaiJsonSerializer serializer = new UaiJsonSerializer();

        UaiMessage message = serializer.Deserialize<UaiMessage>(json);
        IReadOnlyList<string> errors = message.Validate();

        return new UaixPackageEnvelopeValidation(
            PackageId,
            PackageVersion,
            message.UaiVersion,
            message.Profile,
            errors.Count == 0,
            errors);
    }
}

public sealed record UaixPackageEnvelopeValidation(
    string PackageId,
    string PackageVersion,
    string UaiVersion,
    string Profile,
    bool IsValid,
    IReadOnlyList<string> Errors);
