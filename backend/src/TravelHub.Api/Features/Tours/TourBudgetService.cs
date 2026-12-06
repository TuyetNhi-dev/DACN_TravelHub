using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Tours;

/// <summary>One suggested tour: the departure chosen for it and what the party would pay (no promotion applied).
/// Difference is budget − total, negative when over budget.</summary>
public sealed record BudgetTourDto(TourSummaryDto Tour, string DepartureId, DateOnly DepartureDate, decimal Total,
    decimal Difference, string Reason);

/// <summary>GET /api/tours/budget: "Vừa ngân sách" (Fits) and "Thêm chút nữa" (Stretch, at most 10% over).</summary>
public sealed record TourBudgetDto(decimal Budget, string Party, IReadOnlyList<BudgetTourDto> Fits,
    IReadOnlyList<BudgetTourDto> Stretch);

/// <summary>Loads bookable departures, ranks them with TourBudgetRules and attaches the tour cards.</summary>
public sealed class TourBudgetService(TourRepository repository, VietnamClock clock)
{
    public async Task<TourBudgetDto> SuggestAsync(TourBudgetQuery query, CancellationToken ct)
    {
        var today = clock.Today;
        var search = TourBudgetRules.Validate(query, today);
        var rows = await repository.ListBudgetDeparturesAsync(today, search.Seats, search.Text, ct);
        var ranking = TourBudgetRules.Rank(rows, search, today);
        var ids = ranking.Fits.Concat(ranking.Stretch).Select(pick => pick.Departure.TourId).ToList();
        var tours = (await repository.ListPublishedByIdsAsync(ids, today, ct)).ToDictionary(tour => tour.Id);
        return new TourBudgetDto(search.Budget, TourBudgetRules.PartyLabel(search), Cards(ranking.Fits, tours),
            Cards(ranking.Stretch, tours));
    }

    /// <summary>The card shows the chosen departure as its date, so it matches the total next to it.</summary>
    private static IReadOnlyList<BudgetTourDto> Cards(IReadOnlyList<BudgetPick> picks,
        IReadOnlyDictionary<string, TourSummaryDto> tours) =>
        picks.Where(pick => tours.ContainsKey(ResourceId.Format(pick.Departure.TourId)))
            .Select(pick => new BudgetTourDto(
                tours[ResourceId.Format(pick.Departure.TourId)] with
                {
                    UpcomingDepartureDates = [pick.Departure.DepartureDate],
                },
                pick.Departure.DepartureId, pick.Departure.DepartureDate, pick.Total, pick.Difference, pick.Reason))
            .ToList();
}
