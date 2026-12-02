using System.Security.Cryptography;
using System.Text;
using Citadel.Hub.Core.Interfaces;

namespace Citadel.Hub.Infrastructure.Security;

/// <summary>
/// Windows DPAPI-backed implementation of <see cref="ISecretStore"/> that encrypts secrets
/// scoped to the current Windows user (<see cref="DataProtectionScope.CurrentUser"/>).
/// </summary>
public sealed class DpapiSecretStore : ISecretStore
{
    private readonly string _secretsDirectory;

    /// <summary>
    /// Initializes a new <see cref="DpapiSecretStore"/>.
    /// </summary>
    /// <param name="secretsDirectory">Optional directory override (defaults to <c>%AppData%/Citadel/secrets</c>).</param>
    public DpapiSecretStore(string? secretsDirectory = null)
    {
        _secretsDirectory = string.IsNullOrWhiteSpace(secretsDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Citadel", "secrets")
            : secretsDirectory;
    }

    /// <inheritdoc />
    public async Task SetSecretAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows DPAPI secret storage is only supported on Windows.");
        }

        Directory.CreateDirectory(_secretsDirectory);
        var plaintext = Encoding.UTF8.GetBytes(value);
        var protectedBytes = ProtectedData.Protect(plaintext, optionalEntropy: null, DataProtectionScope.CurrentUser);

        await File.WriteAllBytesAsync(GetPathForKey(key), protectedBytes, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Windows DPAPI secret storage is only supported on Windows.");
        }

        var path = GetPathForKey(key);
        if (!File.Exists(path))
        {
            return null;
        }

        var protectedBytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var plaintext = ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(plaintext);
    }

    /// <inheritdoc />
    public Task<bool> DeleteSecretAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var path = GetPathForKey(key);
        if (!File.Exists(path))
        {
            return Task.FromResult(false);
        }

        File.Delete(path);
        return Task.FromResult(true);
    }

    private string GetPathForKey(string key)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        return Path.Combine(_secretsDirectory, $"{hash}.bin");
    }
}
