using Citadel.Hub.Infrastructure.Security;
using FluentAssertions;

namespace Citadel.Hub.Infrastructure.Tests;

public sealed class DpapiSecretStoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"citadel-sec-{Guid.NewGuid():N}");

    [Fact]
    public async Task SetGetDeleteSecret_ShouldEncryptAtRestOnWindowsAndThrowOnOtherPlatforms()
    {
        var store = new DpapiSecretStore(_tempDir);

        if (!OperatingSystem.IsWindows())
        {
            var act = () => store.SetSecretAsync("ai:openai:key", "sk-secret");
            await act.Should().ThrowAsync<PlatformNotSupportedException>();
            return;
        }

        await store.SetSecretAsync("ai:openai:key", "sk-super-secret-123");

        // Verify raw plaintext is NOT stored on disk
        var files = Directory.GetFiles(_tempDir);
        files.Should().ContainSingle();
        var rawBytes = await File.ReadAllTextAsync(files[0]);
        rawBytes.Should().NotContain("sk-super-secret-123");

        (await store.GetSecretAsync("ai:openai:key")).Should().Be("sk-super-secret-123");
        (await store.DeleteSecretAsync("ai:openai:key")).Should().BeTrue();
        (await store.GetSecretAsync("ai:openai:key")).Should().BeNull();
        (await store.DeleteSecretAsync("ai:openai:key")).Should().BeFalse();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
