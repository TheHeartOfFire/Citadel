using System.Text.Json;
using System.Text.Json.Serialization;

namespace Citadel.Contracts.Conventions;

/// <summary>
/// Provides standardized <see cref="JsonSerializerOptions"/> shared between Citadel Hub and all modules.
/// </summary>
public static class CitadelJsonOptions
{
    /// <summary>
    /// Gets the default camelCase, string-enum JSON serializer options for Citadel HTTP/JSON contracts.
    /// </summary>
    public static JsonSerializerOptions Default { get; } = CreateDefault();

    private static JsonSerializerOptions CreateDefault()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
