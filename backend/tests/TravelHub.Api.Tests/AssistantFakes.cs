using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Recommendations;
using TravelHub.Api.Features.Tours;
using TravelHub.Api.Features.Weather;

namespace TravelHub.Api.Tests;

/// <summary>Shared test doubles of the assistant: a scripted model and an in-memory catalogue (no Gemini, no MySQL).
/// </summary>
internal static class AssistantFakes
{
    public static readonly AssistantKnowledge Knowledge = AssistantKnowledge.LoadEmbedded();
    public static readonly AssistantHolidays Holidays = AssistantHolidays.LoadEmbedded();
    /// <summary>Vietnam noon of this date; every test sees the same "today".</summary>
    public static readonly DateOnly Today = new(2026, 12, 6);

    public static TourSummaryDto Tour(string id, decimal price) => new(id, "T" + id, "Tour Đà Lạt " + id, "Đà Lạt",
        "Hồ Chí Minh", 3, 2, "Xe", price, null, [new DateOnly(2026, 12, 20)], ["SOUTH"]);

    public static AiToolCall Call(string name, object args, string? id = null) =>
        new(name, JsonSerializer.SerializeToElement(args), id);

    public static AiModelTurn Calls(params AiToolCall[] calls) => new("", calls, null);

    public static AiModelTurn Text(string text) => new(text, [], null);

    public static Func<AiRequest, CancellationToken, Task<AiModelTurn>> Returns(AiModelTurn turn) =>
        (_, _) => Task.FromResult(turn);

    public static VietnamClock Clock() =>
        new(new FixedTime(new DateTimeOffset(Today.ToDateTime(new TimeOnly(5, 0)), TimeSpan.Zero)));

    public static AssistantService Service(IAiProvider model, ITourCatalog catalog, TimeSpan? timeout = null,
        IPlaceWeather? weather = null)
    {
        var clock = Clock();
        var toolbox = new AssistantToolbox(catalog, Knowledge, Holidays, weather ?? new FakeWeather(), clock,
            NullLogger<AssistantToolbox>.Instance);
        return new AssistantService(model, toolbox, clock, NullLogger<AssistantService>.Instance, timeout);
    }
}

/// <summary>Answers <see cref="Report"/> for every place and records the lookups.</summary>
internal sealed class FakeWeather : IPlaceWeather
{
    public WeatherReportDto? Report { get; set; }
    public List<(string Place, DateOnly Date)> Lookups { get; } = [];

    public Task<WeatherReportDto?> ForPlaceAsync(string place, DateOnly date, CancellationToken ct)
    {
        Lookups.Add((place, date));
        return Task.FromResult(Report);
    }
}

internal sealed class FixedTime(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class ScriptedProvider(IEnumerable<Func<AiRequest, CancellationToken, Task<AiModelTurn>>> script,
    bool configured = true) : IAiProvider
{
    private readonly Queue<Func<AiRequest, CancellationToken, Task<AiModelTurn>>> steps = new(script);
    public List<AiRequest> Requests { get; } = [];
    public bool IsConfigured => configured;

    public Task<AiModelTurn> CompleteAsync(AiRequest request, CancellationToken ct)
    {
        // Snapshot: the service keeps appending to the same list after this call.
        Requests.Add(request with { Messages = request.Messages.ToList() });
        return steps.Count > 0 ? steps.Dequeue()(request, ct) : Task.FromResult(AssistantFakes.Text("Hết kịch bản."));
    }
}

/// <summary>Validates searches like TourService (same rules, 400 on a bad filter) and records every query.</summary>
internal sealed class FakeCatalog(IReadOnlyList<TourSummaryDto> tours) : ITourCatalog
{
    public List<TourSearchQuery> Queries { get; } = [];
    public Dictionary<string, TourDetailDto> Details { get; } = [];
    public Dictionary<string, IReadOnlyList<RecommendedTourDto>> Similar { get; } = [];
    public List<DepartureSeatsRow> Seats { get; } = [];
    public List<string> Lookups { get; } = [];

    public Task<IReadOnlyList<TourSummaryDto>> SearchAsync(TourSearchQuery query, CancellationToken ct)
    {
        Queries.Add(query);
        TourSearchRules.Parse(query);
        return Task.FromResult(tours);
    }

    public Task<TourDetailDto?> FindAsync(string tourId, CancellationToken ct)
    {
        Lookups.Add(tourId);
        return Task.FromResult(Details.GetValueOrDefault(tourId));
    }

    public Task<IReadOnlyList<RecommendedTourDto>> SimilarAsync(string tourId, CancellationToken ct)
    {
        Lookups.Add(tourId);
        return Task.FromResult(Similar.GetValueOrDefault(tourId) ?? []);
    }

    public List<TourBudgetQuery> BudgetQueries { get; } = [];
    public TourBudgetDto Budget { get; set; } = new(0, "", [], []);

    public Task<TourBudgetDto> BudgetAsync(TourBudgetQuery query, CancellationToken ct)
    {
        BudgetQueries.Add(query);
        // Same validation as the real service, so bad arguments become a tool error.
        TourBudgetRules.Validate(query, AssistantFakes.Today);
        return Task.FromResult(Budget);
    }

    public Task<IReadOnlyList<DepartureSeatsRow>> SeatsAsync(IReadOnlyList<string> tourIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DepartureSeatsRow>>(Seats.Where(s => tourIds.Contains(s.TourId)).ToList());
}
