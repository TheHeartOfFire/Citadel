using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using FluentAssertions;

namespace Citadel.Contracts.Tests;

public class ContractSerializationTests
{
    [Fact]
    public void ModuleManifest_ShouldRoundTrip_WithCamelCaseAndStringEnums()
    {
        var manifest = new ModuleManifest(
            Id: "personal-budget",
            Name: "Personal Budget",
            Version: "1.0.0",
            Description: "Personal finance and budgeting module.",
            LaunchUrl: "http://localhost:5101",
            Capabilities: [ModuleCapability.Metrics, ModuleCapability.Calendar],
            DefaultAiTrustTier: AiTrustTier.LocalOnly,
            SupportedLocales: ["en-US", "es-ES"],
            SidebarUrl: "http://localhost:5101/citadel/sidebar");

        var json = JsonSerializer.Serialize(manifest, CitadelJsonOptions.Default);

        json.Should().Contain("\"id\":\"personal-budget\"");
        json.Should().Contain("\"capabilities\":[\"Metrics\",\"Calendar\"]");
        json.Should().Contain("\"defaultAiTrustTier\":\"LocalOnly\"");
        json.Should().Contain("\"sidebarUrl\":\"http://localhost:5101/citadel/sidebar\"");

        var deserialized = JsonSerializer.Deserialize<ModuleManifest>(json, CitadelJsonOptions.Default);
        deserialized.Should().BeEquivalentTo(manifest);
    }

    [Fact]
    public void CalendarEventDto_ShouldRoundTrip_PreservingUtcDates()
    {
        var start = new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
        var end = start.AddHours(1);
        var dto = new CalendarEventDto(
            Id: "evt-1",
            ModuleId: "planner",
            Title: "Deep Work Block",
            StartUtc: start,
            EndUtc: end,
            Category: "Focus",
            ColorToken: "AccentPrimary",
            DeepLinkUrl: "http://localhost:5102/day/2026-12-01");

        var json = JsonSerializer.Serialize(dto, CitadelJsonOptions.Default);
        var deserialized = JsonSerializer.Deserialize<CalendarEventDto>(json, CitadelJsonOptions.Default);

        deserialized.Should().BeEquivalentTo(dto);
    }

    [Fact]
    public void CompiledTaskDto_ShouldRoundTrip_WithPriorityAndIntentionScope()
    {
        var task = new CompiledTaskDto(
            Id: "tsk-42",
            ModuleId: "project-mgmt",
            Title: "Ship Citadel.Contracts",
            IsCompleted: false,
            Priority: TaskPriority.High,
            IntentionScope: IntentionScope.Daily,
            DueUtc: new DateTimeOffset(2026, 12, 1, 23, 59, 0, TimeSpan.Zero),
            Tags: ["citadel", "portfolio"]);

        var json = JsonSerializer.Serialize(task, CitadelJsonOptions.Default);
        var deserialized = JsonSerializer.Deserialize<CompiledTaskDto>(json, CitadelJsonOptions.Default);

        deserialized.Should().BeEquivalentTo(task);
    }

    [Fact]
    public void MetricCardDto_ShouldRoundTrip_WithCategoryAndTrend()
    {
        var metric = new MetricCardDto(
            Id: "met-hrv",
            ModuleId: "biometrics",
            Label: "HRV",
            Value: "68",
            Unit: "ms",
            Delta: "+5%",
            Category: MetricCategory.Biometrics,
            IsPositiveTrend: true);

        var json = JsonSerializer.Serialize(metric, CitadelJsonOptions.Default);
        var deserialized = JsonSerializer.Deserialize<MetricCardDto>(json, CitadelJsonOptions.Default);

        deserialized.Should().BeEquivalentTo(metric);
    }

    [Fact]
    public void IngestItemDto_And_CitadelEventEnvelope_ShouldRoundTrip()
    {
        var ingest = new IngestItemDto(
            RawText: "Review quarterly budget !urgent #finance",
            TargetModuleId: "personal-budget",
            Priority: TaskPriority.High,
            Tags: ["finance"]);

        var envelope = new CitadelEventEnvelope(
            EventId: Guid.NewGuid(),
            EventType: "TaskCompleted",
            SourceModuleId: "planner",
            TimestampUtc: DateTimeOffset.UtcNow,
            CorrelationId: "corr-123",
            PayloadJson: JsonSerializer.Serialize(ingest, CitadelJsonOptions.Default));

        var json = JsonSerializer.Serialize(envelope, CitadelJsonOptions.Default);
        var deserialized = JsonSerializer.Deserialize<CitadelEventEnvelope>(json, CitadelJsonOptions.Default);

        deserialized.Should().BeEquivalentTo(envelope);
    }

    [Fact]
    public void CitadelHeaders_ShouldExposeStandardHeaderNames()
    {
        CitadelHeaders.CorrelationId.Should().Be("X-Citadel-Correlation-Id");
        CitadelHeaders.ThemeId.Should().Be("X-Citadel-Theme");
        CitadelHeaders.AcceptLanguage.Should().Be("Accept-Language");
    }

    [Fact]
    public void CitadelJsonOptions_ApplyTo_ShouldConfigureTargetOptionsWithoutDuplicatingConverters()
    {
        var target = new JsonSerializerOptions();
        CitadelJsonOptions.ApplyTo(target);
        CitadelJsonOptions.ApplyTo(target);

        var task = new CompiledTaskDto(
            Id: "tsk-1",
            ModuleId: "sample-module",
            Title: "Test ApplyTo",
            IsCompleted: false,
            Priority: TaskPriority.High);

        var actualJson = JsonSerializer.Serialize(task, target);
        var expectedJson = JsonSerializer.Serialize(task, CitadelJsonOptions.Default);

        actualJson.Should().Be(expectedJson);
        target.Converters.Should().ContainSingle();
    }

    [Fact]
    public void CitadelJsonOptions_ApplyTo_ShouldThrowWhenTargetIsNull()
    {
        var act = () => CitadelJsonOptions.ApplyTo(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void SidebarPanelDto_ShouldRoundTrip_WithWidgetKinds()
    {
        var panel = new SidebarPanelDto(
            ModuleId: "planner",
            Title: "Citadel Planner",
            Widgets:
            [
                new SidebarWidgetDto("h1", SidebarWidgetKind.Heading, "Project Focus"),
                new SidebarWidgetDto("m1", SidebarWidgetKind.Metric, "Tasks Done Today", "3"),
                new SidebarWidgetDto("b1", SidebarWidgetKind.ActionButton, "Rotate Focus", ActionMethod: "POST", ActionPath: "/citadel/projects/p1/focus"),
                new SidebarWidgetDto("t1", SidebarWidgetKind.ToggleItem, "Pay Electric Bill", ActionMethod: "POST", ActionPath: "/citadel/tasks/t1/toggle", IsChecked: false)
            ]);

        var json = JsonSerializer.Serialize(panel, CitadelJsonOptions.Default);
        json.Should().Contain("\"kind\":\"ActionButton\"");

        var deserialized = JsonSerializer.Deserialize<SidebarPanelDto>(json, CitadelJsonOptions.Default);
        deserialized.Should().BeEquivalentTo(panel);
    }
}
