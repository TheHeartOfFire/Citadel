using System.Net;
using System.Text;
using System.Text.Json;
using Citadel.Contracts.Conventions;
using Citadel.Contracts.Enums;
using Citadel.Contracts.Models;
using Citadel.Hub.Core.Models;
using Citadel.Hub.Infrastructure.Http;
using FluentAssertions;

namespace Citadel.Hub.Infrastructure.Tests;

public class HttpModuleClientTests
{
    private static ModuleRegistration CreateModule(string? themeOverride = null) =>
        new(
            ModuleId: "planner",
            BaseAddress: new Uri("http://localhost:5102"),
            Manifest: new ModuleManifest("planner", "Planner", "0.1.0", "Planner", "http://localhost:5102",
                [ModuleCapability.Calendar, ModuleCapability.Tasks, ModuleCapability.Metrics, ModuleCapability.Ingest, ModuleCapability.Events]),
            AiTrustTier: AiTrustTier.Off,
            ThemeOverrideId: themeOverride,
            IsEnabled: true,
            RegisteredUtc: DateTimeOffset.UtcNow);

    [Fact]
    public async Task GetTasksAsync_ShouldAttachCitadelHeadersAndDeserializeStringEnums()
    {
        HttpRequestMessage? captured = null;
        var payload = JsonSerializer.Serialize(
            new[] { new CompiledTaskDto("t1", "planner", "Write tests", false, TaskPriority.High, IntentionScope.Daily) },
            CitadelJsonOptions.Default);

        var handler = new StubHttpMessageHandler(req =>
        {
            captured = req;
            return JsonResponse(HttpStatusCode.OK, payload);
        });

        var client = new HttpModuleClient(new HttpClient(handler), () => "en-US", () => "HeartfireDark");
        var tasks = await client.GetTasksAsync(CreateModule("HighContrastDark"), "corr-123");

        captured.Should().NotBeNull();
        captured!.Method.Should().Be(HttpMethod.Get);
        captured.RequestUri!.ToString().Should().Be("http://localhost:5102/citadel/tasks");
        captured.Headers.GetValues(CitadelHeaders.CorrelationId).Should().ContainSingle("corr-123");
        captured.Headers.GetValues(CitadelHeaders.AcceptLanguage).Should().ContainSingle("en-US");
        captured.Headers.GetValues(CitadelHeaders.ThemeId).Should().ContainSingle("HighContrastDark");

        tasks.Should().ContainSingle(t => t.Id == "t1" && t.Priority == TaskPriority.High && t.IntentionScope == IntentionScope.Daily);
    }

    [Fact]
    public async Task GetCalendarEventsAsync_ShouldIncludeEscapedFromAndToQueryParams()
    {
        Uri? capturedUri = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedUri = req.RequestUri;
            return JsonResponse(HttpStatusCode.OK, "[]");
        });

        var client = new HttpModuleClient(new HttpClient(handler));
        var from = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddDays(1);

        await client.GetCalendarEventsAsync(CreateModule(), from, to, "corr-cal");

        capturedUri.Should().NotBeNull();
        capturedUri!.AbsolutePath.Should().Be("/citadel/calendar");
        capturedUri.Query.Should().Contain("from=").And.Contain("to=");
    }

    [Fact]
    public async Task ToggleTaskAsync_WhenNotFound_ShouldReturnNull()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var client = new HttpModuleClient(new HttpClient(handler));

        var result = await client.ToggleTaskAsync(CreateModule(), "missing-id", "corr-404");

        result.Should().BeNull();
    }

    [Fact]
    public async Task SendIngestAsync_ShouldPostJsonAndReturnTrueOnCreated()
    {
        string? body = null;
        HttpMethod? method = null;
        var handler = new StubHttpMessageHandler(async req =>
        {
            method = req.Method;
            body = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.Created);
        });

        var client = new HttpModuleClient(new HttpClient(handler));
        var ok = await client.SendIngestAsync(CreateModule(), new IngestItemDto("Capture note", "planner", TaskPriority.High), "corr-ing");

        ok.Should().BeTrue();
        method.Should().Be(HttpMethod.Post);
        body.Should().Contain("\"rawText\":\"Capture note\"").And.Contain("\"priority\":\"High\"");
    }

    [Fact]
    public async Task PublishEventAsync_ShouldPostEnvelopeWithEnvelopeCorrelationId()
    {
        HttpRequestMessage? captured = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            captured = req;
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        });

        var client = new HttpModuleClient(new HttpClient(handler));
        var envelope = new CitadelEventEnvelope(Guid.NewGuid(), "TaskCompleted", "planner", DateTimeOffset.UtcNow, "corr-evt-9");

        var ok = await client.PublishEventAsync(CreateModule(), envelope);

        ok.Should().BeTrue();
        captured!.RequestUri!.AbsolutePath.Should().Be("/citadel/events");
        captured.Headers.GetValues(CitadelHeaders.CorrelationId).Should().ContainSingle("corr-evt-9");
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) =>
            _handler = req => Task.FromResult(handler(req));

        public StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) =>
            _handler = handler;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _handler(request);
    }
}
