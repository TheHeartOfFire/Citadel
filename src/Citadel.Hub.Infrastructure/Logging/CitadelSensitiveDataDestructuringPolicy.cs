using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace Citadel.Hub.Infrastructure.Logging;

/// <summary>
/// Serilog destructuring policy that masks sensitive user fields (journal text, financial amounts,
/// biometrics, raw payloads, and credentials) before structured log events are written to disk.
/// </summary>
public sealed class CitadelSensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private static readonly HashSet<string> SensitivePropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "RawText",
        "PayloadJson",
        "Body",
        "JournalBody",
        "Amount",
        "Balance",
        "HeartRate",
        "Hrv",
        "BiometricValue",
        "Secret",
        "ApiKey",
        "Token",
        "Password"
    };

    /// <inheritdoc />
    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        var type = value.GetType();
        if (type.IsPrimitive || value is string || value is decimal || value is DateTime || value is DateTimeOffset || value is Guid)
        {
            result = null;
            return false;
        }

        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        if (!properties.Any(p => SensitivePropertyNames.Contains(p.Name)))
        {
            result = null;
            return false;
        }

        var logProperties = new List<LogEventProperty>(properties.Length);
        foreach (var prop in properties)
        {
            if (prop.GetIndexParameters().Length > 0)
            {
                continue;
            }

            if (SensitivePropertyNames.Contains(prop.Name))
            {
                logProperties.Add(new LogEventProperty(prop.Name, new ScalarValue("[REDACTED]")));
            }
            else
            {
                var propValue = prop.GetValue(value);
                logProperties.Add(new LogEventProperty(prop.Name, propertyValueFactory.CreatePropertyValue(propValue, destructureObjects: true)));
            }
        }

        result = new StructureValue(logProperties, type.Name);
        return true;
    }
}
