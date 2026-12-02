using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Core.Interfaces;

/// <summary>
/// Persists and retrieves the user's <see cref="NorthStarProfile"/>.
/// </summary>
public interface INorthStarStore
{
    /// <summary>
    /// Retrieves the saved <see cref="NorthStarProfile"/>, or creates a default one if none exists.
    /// </summary>
    Task<NorthStarProfile> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists updates to the <see cref="NorthStarProfile"/>.
    /// </summary>
    Task SaveAsync(NorthStarProfile profile, CancellationToken cancellationToken = default);
}
