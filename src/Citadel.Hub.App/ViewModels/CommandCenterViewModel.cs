using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.App.Localization;
using Citadel.Hub.App.Theming;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Infrastructure.Discovery;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Citadel.Hub.App.ViewModels;

/// <summary>
/// Primary ViewModel for the Citadel Hub Command Center, orchestrating the Personal North Star,
/// quick-capture ingest, and aggregated module projections.
/// </summary>
public partial class CommandCenterViewModel : ObservableObject
{
    private readonly INorthStarStore _northStarStore;
    private readonly IModuleRegistry _registry;
    private readonly IHubAggregator _aggregator;
    private readonly IIngestRouter _ingestRouter;
    private readonly IThemeEngine _themeEngine;
    private readonly ILocalizationService _localization;
    private readonly LocalModuleDiscoveryService? _discoveryService;
    private readonly IModuleClient? _moduleClient;

    private NorthStarProfile _profile = NorthStarProfile.CreateDefault();

    [ObservableProperty]
    private string _dailyFocusInput = string.Empty;

    [ObservableProperty]
    private string _quickCaptureText = string.Empty;

    [ObservableProperty]
    private string? _selectedIngestModuleId;

    [ObservableProperty]
    private bool _hasModules;

    [ObservableProperty]
    private bool _hasSidebarModules;

    [ObservableProperty]
    private ModuleRegistration? _selectedSidebarModule;

    [ObservableProperty]
    private string? _selectedSidebarUri;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private CitadelThemeDefinition _selectedTheme;

    [ObservableProperty]
    private CultureInfo _selectedCulture;

    /// <summary>
    /// Initializes a new <see cref="CommandCenterViewModel"/>.
    /// </summary>
    public CommandCenterViewModel(
        INorthStarStore northStarStore,
        IModuleRegistry registry,
        IHubAggregator aggregator,
        IIngestRouter ingestRouter,
        IThemeEngine themeEngine,
        ILocalizationService localization,
        LocalModuleDiscoveryService? discoveryService = null,
        IModuleClient? moduleClient = null)
    {
        _northStarStore = northStarStore ?? throw new ArgumentNullException(nameof(northStarStore));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
        _ingestRouter = ingestRouter ?? throw new ArgumentNullException(nameof(ingestRouter));
        _themeEngine = themeEngine ?? throw new ArgumentNullException(nameof(themeEngine));
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _discoveryService = discoveryService;
        _moduleClient = moduleClient;

        _selectedTheme = _themeEngine.CurrentTheme;
        _selectedCulture = _localization.CurrentCulture;

        _localization.CultureChanged += (_, _) => NotifyLocalizedPropertiesChanged();
    }

    /// <summary>Available suite themes.</summary>
    public IReadOnlyList<CitadelThemeDefinition> AvailableThemes => _themeEngine.AvailableThemes;

    /// <summary>Supported UI cultures.</summary>
    public IReadOnlyList<CultureInfo> SupportedCultures => _localization.SupportedCultures;

    /// <summary>Aggregated tasks across enabled modules.</summary>
    public ObservableCollection<CompiledTaskDto> Tasks { get; } = [];

    /// <summary>Aggregated metric cards across enabled modules.</summary>
    public ObservableCollection<MetricCardDto> Metrics { get; } = [];

    /// <summary>Aggregated upcoming calendar events across enabled modules.</summary>
    public ObservableCollection<CalendarEventDto> CalendarEvents { get; } = [];

    /// <summary>Registered Citadel modules.</summary>
    public ObservableCollection<ModuleRegistration> Modules { get; } = [];

    /// <summary>Enabled modules advertising a <see cref="ModuleManifest.SidebarUrl"/>.</summary>
    public ObservableCollection<ModuleRegistration> SidebarModules { get; } = [];

    /// <summary>Tasks belonging to <see cref="SelectedSidebarModule"/>.</summary>
    public ObservableCollection<CompiledTaskDto> SelectedSidebarTasks { get; } = [];

    /// <summary>Metrics belonging to <see cref="SelectedSidebarModule"/>.</summary>
    public ObservableCollection<MetricCardDto> SelectedSidebarMetrics { get; } = [];

    /// <summary>Native declarative widgets loaded from <c>GET /citadel/sidebar/ui</c>.</summary>
    public ObservableCollection<SidebarWidgetViewModel> SidebarWidgets { get; } = [];

    /// <summary>Identifiers of enabled modules supporting <c>Ingest</c>.</summary>
    public ObservableCollection<string> IngestModuleIds { get; } = [];

    /// <summary>Per-module failures from the latest refresh.</summary>
    public ObservableCollection<ModuleFailure> Failures { get; } = [];

    /// <summary>Localized application title.</summary>
    public string AppTitle => _localization.GetString("AppTitle");

    /// <summary>Localized North Star section heading.</summary>
    public string NorthStarSectionTitle => _localization.GetString("NorthStarSectionTitle");

    /// <summary>Localized Daily Focus label.</summary>
    public string DailyFocusLabel => _localization.GetString("DailyFocusLabel");

    /// <summary>Localized Quick Capture placeholder.</summary>
    public string QuickCapturePlaceholder => _localization.GetString("QuickCapturePlaceholder");

    /// <summary>Localized Tasks section heading.</summary>
    public string TasksSectionTitle => _localization.GetString("TasksSectionTitle");

    /// <summary>Localized Metrics section heading.</summary>
    public string MetricsSectionTitle => _localization.GetString("MetricsSectionTitle");

    /// <summary>Localized Calendar section heading.</summary>
    public string CalendarSectionTitle => _localization.GetString("CalendarSectionTitle");

    /// <summary>Localized Modules section heading.</summary>
    public string ModulesSectionTitle => _localization.GetString("ModulesSectionTitle");

    /// <summary>Localized empty-state message when zero modules are registered.</summary>
    public string NoModulesMessage => _localization.GetString("NoModulesMessage");

    partial void OnSelectedThemeChanged(CitadelThemeDefinition value)
    {
        if (value is not null)
        {
            _themeEngine.ApplyTheme(value.Id);
        }
    }

    partial void OnSelectedCultureChanged(CultureInfo value)
    {
        if (value is not null && !string.Equals(value.Name, _localization.CurrentCulture.Name, StringComparison.OrdinalIgnoreCase))
        {
            _localization.SetCulture(value.Name);
        }
    }

    partial void OnSelectedSidebarModuleChanged(ModuleRegistration? value) =>
        RefreshSidebarSelection();

    /// <summary>Loads the North Star profile, registered modules, and all aggregated projections.</summary>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (_discoveryService is not null)
        {
            await _discoveryService.ScanAsync(cancellationToken: cancellationToken);
        }

        _profile = await _northStarStore.GetAsync(cancellationToken);
        DailyFocusInput = _profile.DailyFocus ?? string.Empty;

        var modules = await _registry.GetAllAsync(cancellationToken);
        ReplaceItems(Modules, modules);
        HasModules = modules.Count > 0;

        var ingestIds = modules
            .Where(m => m.IsEnabled && m.Supports(ModuleCapability.Ingest))
            .Select(m => m.ModuleId)
            .ToArray();
        ReplaceItems(IngestModuleIds, ingestIds);
        if (SelectedIngestModuleId is null || !ingestIds.Contains(SelectedIngestModuleId))
        {
            SelectedIngestModuleId = ingestIds.FirstOrDefault();
        }

        var correlationId = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;
        var tasksTask = _aggregator.GetTasksAsync(correlationId, cancellationToken);
        var metricsTask = _aggregator.GetMetricsAsync(correlationId, cancellationToken);
        var calendarTask = _aggregator.GetCalendarEventsAsync(now.Date, now.Date.AddDays(7), correlationId, cancellationToken);

        await Task.WhenAll(tasksTask, metricsTask, calendarTask);

        ReplaceItems(Tasks, tasksTask.Result.Items);
        ReplaceItems(Metrics, metricsTask.Result.Items);
        ReplaceItems(CalendarEvents, calendarTask.Result.Items);

        var failures = tasksTask.Result.Failures
            .Concat(metricsTask.Result.Failures)
            .Concat(calendarTask.Result.Failures)
            .Distinct()
            .ToArray();
        ReplaceItems(Failures, failures);

        var sidebarCandidates = modules
            .Where(m => m.IsEnabled && !string.IsNullOrWhiteSpace(m.Manifest.SidebarUrl))
            .ToArray();
        ReplaceItems(SidebarModules, sidebarCandidates);
        HasSidebarModules = sidebarCandidates.Length > 0;
        SelectedSidebarModule = sidebarCandidates.FirstOrDefault(m => m.ModuleId == SelectedSidebarModule?.ModuleId)
            ?? sidebarCandidates.FirstOrDefault();
        RefreshSidebarSelection();
    }

    /// <summary>Saves the user's current Daily Focus to the North Star store.</summary>
    [RelayCommand]
    private async Task SaveDailyFocusAsync(CancellationToken cancellationToken)
    {
        _profile = _profile.WithDailyFocus(DailyFocusInput, DateTimeOffset.UtcNow);
        await _northStarStore.SaveAsync(_profile, cancellationToken);
        DailyFocusInput = _profile.DailyFocus ?? string.Empty;
    }

    /// <summary>Toggles completion of a task on its owning module.</summary>
    [RelayCommand]
    private async Task ToggleTaskAsync(CompiledTaskDto? task, CancellationToken cancellationToken)
    {
        if (task is null)
        {
            return;
        }

        var updated = await _aggregator.ToggleTaskAsync(task.ModuleId, task.Id, cancellationToken: cancellationToken);
        if (updated is null)
        {
            return;
        }

        var index = Tasks.IndexOf(task);
        if (index >= 0)
        {
            Tasks[index] = updated;
        }

        RefreshSidebarSelection();
    }

    /// <summary>Opens the selected sidebar module's full UI (<c>LaunchUrl</c>).</summary>
    [RelayCommand]
    private void OpenFullModule()
    {
        if (SelectedSidebarModule is null)
        {
            return;
        }

        var url = string.IsNullOrWhiteSpace(SelectedSidebarModule.Manifest.LaunchUrl)
            ? SelectedSidebarModule.BaseAddress.ToString()
            : SelectedSidebarModule.Manifest.LaunchUrl;
        LaunchExternalUrl(url);
    }

    /// <summary>Opens the selected module's compact <c>SidebarUrl</c> in the browser.</summary>
    [RelayCommand]
    private void OpenSidebarInBrowser()
    {
        if (!string.IsNullOrWhiteSpace(SelectedSidebarUri))
        {
            LaunchExternalUrl(SelectedSidebarUri);
        }
    }

    /// <summary>Invokes an action declared by a native <see cref="SidebarWidgetViewModel"/>.</summary>
    [RelayCommand]
    private async Task InvokeSidebarWidgetAsync(SidebarWidgetViewModel? widget, CancellationToken cancellationToken)
    {
        if (widget is null || SelectedSidebarModule is null || _moduleClient is null || string.IsNullOrWhiteSpace(widget.Dto.ActionPath))
        {
            return;
        }

        var method = string.IsNullOrWhiteSpace(widget.Dto.ActionMethod) ? "POST" : widget.Dto.ActionMethod;
        await _moduleClient.InvokeSidebarActionAsync(
            SelectedSidebarModule,
            method,
            widget.Dto.ActionPath,
            Guid.NewGuid().ToString("N"),
            cancellationToken);

        await LoadAsync(cancellationToken);
    }

    /// <summary>Routes quick-capture text to the selected ingest-capable module.</summary>
    [RelayCommand]
    private async Task SubmitQuickCaptureAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(QuickCaptureText) || string.IsNullOrWhiteSpace(SelectedIngestModuleId))
        {
            return;
        }

        var item = new IngestItemDto(QuickCaptureText.Trim(), SelectedIngestModuleId);
        var result = await _ingestRouter.RouteAsync(item, cancellationToken: cancellationToken);
        if (result.Succeeded)
        {
            QuickCaptureText = string.Empty;
            StatusMessage = null;
        }
        else
        {
            StatusMessage = result.FailureReason;
        }
    }

    private void RefreshSidebarSelection()
    {
        if (SelectedSidebarModule is null)
        {
            SelectedSidebarUri = null;
            SelectedSidebarTasks.Clear();
            SelectedSidebarMetrics.Clear();
            SidebarWidgets.Clear();
            return;
        }

        var raw = SelectedSidebarModule.Manifest.SidebarUrl;
        SelectedSidebarUri = string.IsNullOrWhiteSpace(raw)
            ? null
            : new Uri(SelectedSidebarModule.BaseAddress, raw).ToString();

        ReplaceItems(SelectedSidebarTasks, Tasks.Where(t => t.ModuleId == SelectedSidebarModule.ModuleId));
        ReplaceItems(SelectedSidebarMetrics, Metrics.Where(m => m.ModuleId == SelectedSidebarModule.ModuleId));
        _ = LoadNativeSidebarWidgetsAsync(SelectedSidebarModule);
    }

    private async Task LoadNativeSidebarWidgetsAsync(ModuleRegistration module)
    {
        if (_moduleClient is null)
        {
            SidebarWidgets.Clear();
            return;
        }

        try
        {
            var panel = await _moduleClient.GetSidebarPanelAsync(module, Guid.NewGuid().ToString("N"));
            if (panel is null)
            {
                SidebarWidgets.Clear();
                return;
            }

            ReplaceItems(SidebarWidgets, panel.Widgets.Select(w => new SidebarWidgetViewModel(w)));
        }
        catch
        {
            SidebarWidgets.Clear();
        }
    }

    private static void LaunchExternalUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private void NotifyLocalizedPropertiesChanged()
    {
        OnPropertyChanged(nameof(AppTitle));
        OnPropertyChanged(nameof(NorthStarSectionTitle));
        OnPropertyChanged(nameof(DailyFocusLabel));
        OnPropertyChanged(nameof(QuickCapturePlaceholder));
        OnPropertyChanged(nameof(TasksSectionTitle));
        OnPropertyChanged(nameof(MetricsSectionTitle));
        OnPropertyChanged(nameof(CalendarSectionTitle));
        OnPropertyChanged(nameof(ModulesSectionTitle));
        OnPropertyChanged(nameof(NoModulesMessage));
    }

    private static void ReplaceItems<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
