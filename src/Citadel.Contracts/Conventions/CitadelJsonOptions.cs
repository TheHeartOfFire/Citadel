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

    /// <summary>
    /// Applies the standard Citadel HTTP/JSON serialization settings to an existing <see cref="JsonSerializerOptions"/> instance.
    /// </summary>
    /// <param name="target">The serializer options instance to configure.</param>
    public static void ApplyTo(JsonSerializerOptions target)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        target.PropertyNameCaseInsensitive = true;
        target.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;

        if (!target.Converters.OfType<JsonStringEnumConverter>().Any())
        {
            target.Converters.Add(new JsonStringEnumConverter());
        }
    }

    private static JsonSerializerOptions CreateDefault()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ApplyTo(options);
        return options;
    }
}
