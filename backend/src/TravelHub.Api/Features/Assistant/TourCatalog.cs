using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Recommendations;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>Public tour reads the assistant may use; an interface so tool dispatch is tested without MySQL.</summary>
public interface ITourCatalog
{
    /// <exception cref="Common.Errors.ApiValidationException">The filters break the public search rules.</exception>
    Task<IReadOnlyList<TourSummaryDto>> SearchAsync(TourSearchQuery query, CancellationToken ct);

    /// <summary>Same as GET /api/tours/{id}; null when the tour does not exist or is not on sale.</summary>
    Task<TourDetailDto?> FindAsync(string tourId, CancellationToken ct);

    /// <summary>Same tours as GET /api/tours/{id}/suggestions (9.3); empty when the tour is not on sale.</summary>
    Task<IReadOnlyList<RecommendedTourDto>> SimilarAsync(string tourId, CancellationToken ct);

    /// <summary>Same as GET /api/tours/budget.</summary>
    /// <exception cref="Common.Errors.ApiValidationException">Budget, party, region or month is invalid.</exception>
    Task<TourBudgetDto> BudgetAsync(TourBudgetQuery query, CancellationToken ct);

    /// <summary>Seats left on the bookable departures of these tours, soonest first.</summary>
    Task<IReadOnlyList<DepartureSeatsRow>> SeatsAsync(IReadOnlyList<string> tourIds, CancellationToken ct);
}

/// <summary>The same services as the public tour pages, so the assistant sees exactly what the site shows.</summary>
public sealed class TourCatalog(TourService tours, TourRecommendationService recommendations,
    TourBudgetService budget, TourRepository repository, VietnamClock clock) : ITourCatalog
{
    public async Task<IReadOnlyList<TourSummaryDto>> SearchAsync(TourSearchQuery query, CancellationToken ct) =>
        (await tours.ListPagedAsync(query, 1, AssistantRules.ToursPerSearch, ct)).Rows;

    public async Task<TourDetailDto?> FindAsync(string tourId, CancellationToken ct)
    {
        try
        {
            return await tours.GetAsync(tourId, ct);
        }
        catch (ApiException exception) when (exception.StatusCode == StatusCodes.Status404NotFound)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<RecommendedTourDto>> SimilarAsync(string tourId, CancellationToken ct)
    {
        try
        {
            return await recommendations.SimilarAsync(tourId, ct);
        }
        catch (ApiException exception) when (exception.StatusCode == StatusCodes.Status404NotFound)
        {
            return [];
        }
    }

    public Task<TourBudgetDto> BudgetAsync(TourBudgetQuery query, CancellationToken ct) =>
        budget.SuggestAsync(query, ct);

    public Task<IReadOnlyList<DepartureSeatsRow>> SeatsAsync(IReadOnlyList<string> tourIds, CancellationToken ct) =>
        repository.ListBookableSeatsAsync(tourIds.Select(ulong.Parse).ToList(), clock.Today, ct);
}
