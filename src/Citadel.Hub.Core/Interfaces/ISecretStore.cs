namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Securely stores and retrieves sensitive configuration values (such as AI API keys and bridge tokens).
/// </summary>
public interface ISecretStore
{
    /// <summary>Encrypts and persists a secret value under <paramref name="key"/>.</summary>
    Task SetSecretAsync(string key, string value, CancellationToken cancellationToken = default);

    /// <summary>Retrieves and decrypts the secret stored under <paramref name="key"/>, or <c>null</c> if missing.</summary>
    Task<string?> GetSecretAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Deletes the secret stored under <paramref name="key"/> if it exists.</summary>
    Task<bool> DeleteSecretAsync(string key, CancellationToken cancellationToken = default);
}
