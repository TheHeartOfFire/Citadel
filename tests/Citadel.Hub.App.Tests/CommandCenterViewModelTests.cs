using Avalonia.Headless.XUnit;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.App.Localization;
using Citadel.Hub.App.Theming;
using Citadel.Hub.App.ViewModels;
using Citadel.Hub.App.Views;
using Citadel.Hub.Core.Interfaces;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Core.Services;
using FluentAssertions;

namespace Citadel.Hub.App.Tests;

public class CommandCenterViewModelTests
{
    [Fact]
    public async Task LoadCommand_WithZeroModules_ShouldLoadNorthStarAndShowEmptyState()
    {
        var store = new InMemoryNorthStarStore();
        var registry = new ModuleRegistry();
        var client = new StubClient();
        var vm = new CommandCenterViewModel(
            store,
            registry,
            new HubAggregator(registry, client),
            new IngestRouter(registry, client),
            new ThemeEngine(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))),
            new ResxLocalizationService());

        await vm.LoadCommand.ExecuteAsync(null);

        vm.HasModules.Should().BeFalse();
        vm.Tasks.Should().BeEmpty();
        vm.Metrics.Should().BeEmpty();
        vm.AppTitle.Should().Be("Citadel Command Center");
    }

    [Fact]
    public async Task SaveDailyFocus_And_QuickCapture_And_LanguageSwitch_ShouldUpdateState()
    {
        var store = new InMemoryNorthStarStore();
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(
            new Uri("http://localhost:5102"),
            new ModuleManifest("planner", "Planner", "0.1.0", "Planner", "http://localhost:5102",
                [ModuleCapability.Tasks, ModuleCapability.Ingest]),
            TestContext.Current.CancellationToken);

        var ingested = new List<IngestItemDto>();
        var client = new StubClient
        {
            OnIngest = item => { ingested.Add(item); return true; },
            Tasks = [new CompiledTaskDto("t1", "planner", "Initial task", false)]
        };

        var localization = new ResxLocalizationService();
        var vm = new CommandCenterViewModel(
            store,
            registry,
            new HubAggregator(registry, client),
            new IngestRouter(registry, client),
            new ThemeEngine(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))),
            localization);

        await vm.LoadCommand.ExecuteAsync(null);
        vm.HasModules.Should().BeTrue();
        vm.Tasks.Should().ContainSingle(t => t.Id == "t1");

        vm.DailyFocusInput = "Finish Phase 1";
        await vm.SaveDailyFocusCommand.ExecuteAsync(null);
        (await store.GetAsync(TestContext.Current.CancellationToken)).DailyFocus.Should().Be("Finish Phase 1");

        vm.SelectedIngestModuleId = "planner";
        vm.QuickCaptureText = "Buy coffee";
        await vm.SubmitQuickCaptureCommand.ExecuteAsync(null);
        ingested.Should().ContainSingle(i => i.RawText == "Buy coffee" && i.TargetModuleId == "planner");
        vm.QuickCaptureText.Should().BeEmpty();

        localization.SetCulture("es-ES");
        vm.AppTitle.Should().Be("Centro de Mando Citadel");
    }

    [AvaloniaFact]
    public void MainWindow_ShouldBindToCommandCenterViewModel_InHeadlessMode()
    {
        var store = new InMemoryNorthStarStore();
        var registry = new ModuleRegistry();
        var client = new StubClient();
        var vm = new CommandCenterViewModel(
            store,
            registry,
            new HubAggregator(registry, client),
            new IngestRouter(registry, client),
            new ThemeEngine(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))),
            new ResxLocalizationService());

        var window = new MainWindow { DataContext = vm };
        window.Show();

        window.Title.Should().Be("Citadel Command Center");
        window.DataContext.Should().BeSameAs(vm);
        window.Close();
    }

    [Fact]
    public async Task LoadCommand_ShouldPopulateSidebarModulesAndResolveSidebarUri()
    {
        var store = new InMemoryNorthStarStore();
        var registry = new ModuleRegistry();
        await registry.RegisterAsync(
            new Uri("http://localhost:55481"),
            new ModuleManifest(
                "planner",
                "Citadel Planner",
                "0.1.0",
                "Planner",
                "http://localhost:55481",
                [ModuleCapability.Tasks, ModuleCapability.Metrics],
                SidebarUrl: "/citadel/sidebar"),
            TestContext.Current.CancellationToken);

        var client = new StubClient
        {
            Tasks = [new CompiledTaskDto("p1", "planner", "Test Sidebar Task", false)],
            SidebarPanel = new SidebarPanelDto("planner", "Citadel Planner",
                [new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Project Focus")])
        };

        var vm = new CommandCenterViewModel(
            store,
            registry,
            new HubAggregator(registry, client),
            new IngestRouter(registry, client),
            new ThemeEngine(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))),
            new ResxLocalizationService(),
            moduleClient: client);

        await vm.LoadCommand.ExecuteAsync(null);
        await Task.Delay(50, TestContext.Current.CancellationToken);

        vm.SidebarModules.Should().ContainSingle(m => m.ModuleId == "planner");
        vm.SelectedSidebarModule.Should().NotBeNull();
        vm.SelectedSidebarModule!.ModuleId.Should().Be("planner");
        vm.SelectedSidebarUri.Should().Be("http://localhost:55481/citadel/sidebar");
        vm.SelectedSidebarTasks.Should().ContainSingle(t => t.Id == "p1");
        vm.SidebarWidgets.Should().ContainSingle(w => w.IsHeading && w.Label == "Project Focus");
    }

    private sealed class InMemoryNorthStarStore : INorthStarStore
    {
        private NorthStarProfile _profile = NorthStarProfile.CreateDefault("Heartfire");
        public Task<NorthStarProfile> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(_profile);
        public Task SaveAsync(NorthStarProfile profile, CancellationToken cancellationToken = default)
        {
            _profile = profile;
            return Task.CompletedTask;
        }
    }

    private sealed class StubClient : IModuleClient
    {
        public IReadOnlyList<CompiledTaskDto> Tasks { get; init; } = [];
        public Func<IngestItemDto, bool>? OnIngest { get; init; }

        public Task<ModuleHealthDto> GetHealthAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModuleHealthDto(module.ModuleId, "Healthy", DateTimeOffset.UtcNow));

        public Task<IReadOnlyList<CalendarEventDto>> GetCalendarEventsAsync(ModuleRegistration module, DateTimeOffset fromUtc, DateTimeOffset toUtc, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CalendarEventDto>>([]);

        public Task<IReadOnlyList<CompiledTaskDto>> GetTasksAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Tasks);

        public Task<CompiledTaskDto?> ToggleTaskAsync(ModuleRegistration module, string taskId, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CompiledTaskDto?>(new CompiledTaskDto(taskId, module.ModuleId, "Toggled", true));

        public Task<IReadOnlyList<MetricCardDto>> GetMetricsAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MetricCardDto>>([]);

        public Task<bool> SendIngestAsync(ModuleRegistration module, IngestItemDto item, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(OnIngest?.Invoke(item) ?? true);

        public Task<bool> PublishEventAsync(ModuleRegistration module, CitadelEventEnvelope envelope, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<SidebarPanelDto?> GetSidebarPanelAsync(ModuleRegistration module, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(SidebarPanel);

        public Task<bool> InvokeSidebarActionAsync(ModuleRegistration module, string method, string actionPath, string correlationId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public SidebarPanelDto? SidebarPanel { get; init; }
    }
}
