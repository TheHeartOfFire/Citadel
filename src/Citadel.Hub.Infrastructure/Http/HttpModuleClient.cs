using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;

namespace Citadel.Hub.Infrastructure.Http;

/// <summary>
/// HTTP/JSON implementation of <see cref="IModuleClient"/> that communicates with standalone
/// Citadel modules using <see cref="CitadelJsonOptions.Default"/> and <see cref="CitadelHeaders"/>.
/// </summary>
public sealed class HttpModuleClient : IModuleClient
{
    private readonly HttpClient _httpClient;
    private readonly Func<string?> _localeProvider;
    private readonly Func<string?> _defaultThemeProvider;

    /// <summary>
    /// Initializes a new <see cref="HttpModuleClient"/>.
    /// </summary>
    /// <param name="httpClient">Configured <see cref="HttpClient"/> instance.</param>
    /// <param name="localeProvider">Optional provider returning the active BCP 47 locale tag.</param>
    /// <param name="defaultThemeProvider">Optional provider returning the active suite theme ID.</param>
    public HttpModuleClient(
        HttpClient httpClient,
        Func<string?>? localeProvider = null,
        Func<string?>? defaultThemeProvider = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _localeProvider = localeProvider ?? (() => CultureInfo.CurrentUICulture.Name);
        _defaultThemeProvider = defaultThemeProvider ?? (() => null);
    }

    /// <inheritdoc />
    public async Task<ModuleHealthDto> GetHealthAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, module, "citadel/health", correlationId);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<ModuleHealthDto>(CitadelJsonOptions.Default, cancellationToken)
            ?? throw new InvalidOperationException($"Module '{module.ModuleId}' returned an empty health payload.");
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(
        ModuleRegistration module,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var path = $"citadel/calendar?from={Uri.EscapeDataString(fromUtc.ToString("O"))}&to={Uri.EscapeDataString(toUtc.ToString("O"))}";
        return GetListAsync<CalendarEventDto>(module, path, correlationId, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<CompiledTaskDto>(module, "citadel/tasks", correlationId, cancellationToken);

    /// <inheritdoc />
    public async Task<CompiledTaskDto?> ToggleTaskAsync(
        ModuleRegistration module,
        string taskId,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);

        using var request = CreateRequest(HttpMethod.Post, module, $"citadel/tasks/{Uri.EscapeDataString(taskId)}/toggle", correlationId);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CompiledTaskDto>(CitadelJsonOptions.Default, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<MetricCardDto>(module, "citadel/metrics", correlationId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> SendIngestAsync(
        ModuleRegistration module,
        IngestItemDto item,
        string correlationId,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync(module, "citadel/ingest", item, correlationId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> PublishEventAsync(
        ModuleRegistration module,
        CitadelEventEnvelope envelope,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync(module, "citadel/events", envelope, envelope.CorrelationId, cancellationToken);

    /// <inheritdoc />
    public async Task<SidebarPanelDto?> GetSidebarPanelAsync(
        ModuleRegistration module,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, module, "citadel/sidebar/ui", correlationId);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SidebarPanelDto>(CitadelJsonOptions.Default, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> InvokeSidebarActionAsync(
        ModuleRegistration module,
        string method,
        string actionPath,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionPath);

        var httpMethod = string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
            ? HttpMethod.Get
            : HttpMethod.Post;
        var relative = actionPath.TrimStart('/');
        using var request = CreateRequest(httpMethod, module, relative, correlationId);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(
        ModuleRegistration module,
        string relativePath,
        string correlationId,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, module, relativePath, correlationId);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var items = await response.Content.ReadFromJsonAsync<T[]>(CitadelJsonOptions.Default, cancellationToken);
        return items ?? [];
    }

    private async Task<bool> PostJsonAsync<TBody>(
        ModuleRegistration module,
        string relativePath,
        TBody body,
        string correlationId,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, module, relativePath, correlationId);
        request.Content = JsonContent.Create(body, options: CitadelJsonOptions.Default);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        ModuleRegistration module,
        string relativePath,
        string correlationId)
    {
        ArgumentNullException.ThrowIfNull(module);

        var targetUri = new Uri(module.BaseAddress, relativePath);
        var request = new HttpRequestMessage(method, targetUri);

        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            request.Headers.TryAddWithoutValidation(CitadelHeaders.CorrelationId, correlationId);
        }

        var locale = _localeProvider();
        if (!string.IsNullOrWhiteSpace(locale))
        {
            request.Headers.TryAddWithoutValidation(CitadelHeaders.AcceptLanguage, locale);
        }

        var theme = module.ThemeOverrideId ?? _defaultThemeProvider();
        if (!string.IsNullOrWhiteSpace(theme))
        {
            request.Headers.TryAddWithoutValidation(CitadelHeaders.ThemeId, theme);
        }

        return request;
    }
}
