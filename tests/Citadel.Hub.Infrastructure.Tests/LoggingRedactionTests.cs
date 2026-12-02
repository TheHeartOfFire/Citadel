using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Infrastructure.Logging;
using FluentAssertions;

namespace Citadel.Hub.Infrastructure.Tests;

public sealed class LoggingRedactionTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-logs-{Guid.NewGuid():N}");

    [Fact]
    public void CreateLogger_ShouldRedactSensitiveFieldsWhilePreservingCorrelationAndModuleMetadata()
    {
        var item = new IngestItemDto(
            RawText: "Spent $420 on private journal therapy",
            TargetModuleId: "journal",
            Priority: TaskPriority.High);

        using (var logger = CitadelLoggingFactory.CreateFileLogger(_tempDir))
        {
            logger.Information("Routing ingest {@Ingest} with {CorrelationId}", item, "corr-log-1");
        }

        var logFile = Directory.EnumerateFiles(_tempDir, "*.log").Single();
        var contents = File.ReadAllText(logFile);

        contents.Should().Contain("corr-log-1");
        contents.Should().Contain("journal");
        contents.Should().Contain("[REDACTED]");
        contents.Should().NotContain("Spent $420 on private journal therapy");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
