// Must match the seed tool's Hashable options byte for byte, or the same definition hashes
// differently and drift detection breaks. Duplicated so the seed tool stays out.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.CompetitionClasses;

public static class ClassDefinitionHashing
{
    /// <summary>
    /// Unindented, camelCase, nulls omitted: the form the content hash is taken over. Not the
    /// event options, whose decimal-as-string converter would change the hash.
    /// </summary>
    public static readonly JsonSerializerOptions HashableOptions = Build();

    /// <summary>
    /// The full lowercase SHA-256 hex digest, the definition's identity.
    /// </summary>
    public static string ComputeContentHash(ClassDefinition definition)
    {
        var canonical = JsonSerializer.Serialize(definition, HashableOptions);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(hash);
    }

    private static JsonSerializerOptions Build()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new NumberOrParamConverter());
        options.Converters.Add(new FlagOrParamConverter());
        return options;
    }
}
