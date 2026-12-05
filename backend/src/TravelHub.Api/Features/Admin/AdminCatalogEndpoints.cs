using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.CheckIn;
using TravelHub.Api.Features.Admin.Context;
using TravelHub.Api.Features.Admin.Dashboard;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Admin.FlightDeals;
using TravelHub.Api.Features.Admin.Hotels;
using TravelHub.Api.Features.Admin.Promotions;
using TravelHub.Api.Features.Admin.Tours;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.Admin;

/// <summary>
/// Context, dashboard, tours, departures, group lists, hotels and flight deals. Thin: services check access.
/// </summary>
public static class AdminCatalogEndpoints
{
    public static void MapAdminCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("Admin")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();

        admin.MapGet("/context", async (HttpContext http, AdminContextService service, CancellationToken ct) =>
            Item(await service.GetAsync(http.GetRequiredAccount(), ct)));
        admin.MapGet("/lookups", async (HttpContext http, AdminContextService service, CancellationToken ct) =>
            Item(await service.LookupsAsync(http.GetRequiredAccount(), ct)));
        admin.MapGet("/dashboard", async (string? scope, HttpContext http, DashboardService service,
            CancellationToken ct) => Item(await service.GetAsync(http.GetRequiredAccount(), scope, ct)));

        MapTours(admin.MapGroup("/tours"));
        MapDepartures(admin.MapGroup("/departures"));
        MapHotels(admin.MapGroup("/hotels"));
        MapFlightOffers(admin.MapGroup("/flight-offers"));
        MapPromotions(admin.MapGroup("/promotions"));
    }

    private static void MapTours(RouteGroupBuilder tours)
    {
        tours.MapGet("/", async ([AsParameters] AdminTourQuery query, HttpContext http, AdminTourService service,
            CancellationToken ct) => Paged(await service.ListAsync(http.GetRequiredAccount(), query, ct)));
        tours.MapGet("/{id}", async (string id, HttpContext http, AdminTourService service, CancellationToken ct) =>
            Item(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        tours.MapPost("/", async (SaveTourRequest request, HttpContext http, AdminTourService service,
            CancellationToken ct) => Item(await service.CreateAsync(http.GetRequiredAccount(), request, ct)));
        tours.MapPut("/{id}", async (string id, SaveTourRequest request, HttpContext http, AdminTourService service,
            CancellationToken ct) => Item(await service.UpdateAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPost("/{id}/status", async (string id, TourStatusRequest request, HttpContext http,
            AdminTourService service, CancellationToken ct) =>
            Item(await service.SetStatusAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPost("/{id}/clone", async (string id, HttpContext http, AdminTourService service,
            CancellationToken ct) => Item(await service.CloneAsync(http.GetRequiredAccount(), id, ct)));
        tours.MapPut("/{id}/images", async (string id, SaveTourImagesRequest request, HttpContext http,
            AdminTourService service, CancellationToken ct) =>
            Item(await service.SaveImagesAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPut("/{id}/itinerary", async (string id, SaveItineraryRequest request, HttpContext http,
            AdminTourService service, CancellationToken ct) =>
            Item(await service.SaveItineraryAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPut("/{id}/inclusions", async (string id, SaveInclusionsRequest request, HttpContext http,
            AdminTourService service, CancellationToken ct) =>
            Item(await service.SaveInclusionsAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPost("/{id}/departures", async (string id, CreateDepartureRequest request, HttpContext http,
            AdminDepartureService service, CancellationToken ct) =>
            Item(await service.CreateAsync(http.GetRequiredAccount(), id, request, ct)));
        tours.MapPost("/{id}/departures/bulk", async (string id, BulkDeparturesRequest request, HttpContext http,
            AdminDepartureService service, CancellationToken ct) =>
            Item(await service.CreateWeeklyAsync(http.GetRequiredAccount(), id, request, ct)));
    }

    private static void MapDepartures(RouteGroupBuilder departures)
    {
        departures.MapGet("/", async ([AsParameters] AdminDepartureQuery query, HttpContext http,
            AdminDepartureService service, CancellationToken ct) =>
            Paged(await service.ListAsync(http.GetRequiredAccount(), query, ct)));
        departures.MapPut("/{id}", async (string id, UpdateDepartureRequest request, HttpContext http,
            AdminDepartureService service, CancellationToken ct) =>
            Item(await service.UpdateAsync(http.GetRequiredAccount(), id, request, ct)));
        departures.MapPost("/{id}/status", async (string id, DepartureStatusRequest request, HttpContext http,
            AdminDepartureService service, CancellationToken ct) =>
            Item(await service.SetStatusAsync(http.GetRequiredAccount(), id, request, ct)));
        departures.MapGet("/{id}/manifest", async (string id, HttpContext http, ManifestService service,
            CancellationToken ct) => Item(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        departures.MapGet("/{id}/manifest.xlsx", async (string id, HttpContext http, ManifestService service,
            CancellationToken ct) =>
        {
            var (content, fileName) = await service.ExportAsync(http.GetRequiredAccount(), id, ct);
            return Results.File(content, ManifestExcel.ContentType, fileName);
        });
        MapCheckIn(departures);
    }

    private static void MapHotels(RouteGroupBuilder hotels)
    {
        hotels.MapGet("/", async ([AsParameters] AdminHotelQuery query, HttpContext http, AdminHotelService service,
            CancellationToken ct) => Paged(await service.ListAsync(http.GetRequiredAccount(), query, ct)));
        hotels.MapGet("/{id}", async (string id, HttpContext http, AdminHotelService service, CancellationToken ct) =>
            Item(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        hotels.MapPost("/", async (SaveHotelRequest request, HttpContext http, AdminHotelService service,
            CancellationToken ct) => Item(await service.CreateAsync(http.GetRequiredAccount(), request, ct)));
        hotels.MapPut("/{id}", async (string id, SaveHotelRequest request, HttpContext http,
            AdminHotelService service, CancellationToken ct) =>
            Item(await service.UpdateAsync(http.GetRequiredAccount(), id, request, ct)));
        hotels.MapPost("/{id}/room-types", async (string id, SaveRoomTypeRequest request, HttpContext http,
            AdminHotelService service, CancellationToken ct) =>
            Item(await service.CreateRoomTypeAsync(http.GetRequiredAccount(), id, request, ct)));
        hotels.MapPut("/{id}/room-types/{roomTypeId}", async (string id, string roomTypeId,
            SaveRoomTypeRequest request, HttpContext http, AdminHotelService service, CancellationToken ct) =>
            Item(await service.UpdateRoomTypeAsync(http.GetRequiredAccount(), id, roomTypeId, request, ct)));
        hotels.MapPost("/{id}/room-types/{roomTypeId}/offers", async (string id, string roomTypeId,
            SaveHotelOfferRequest request, HttpContext http, AdminHotelService service, CancellationToken ct) =>
            Item(await service.CreateOfferAsync(http.GetRequiredAccount(), id, roomTypeId, request, ct)));
        hotels.MapPut("/{id}/room-types/{roomTypeId}/offers/{offerId}", async (string id, string roomTypeId,
            string offerId, SaveHotelOfferRequest request, HttpContext http, AdminHotelService service,
            CancellationToken ct) => Item(await service.UpdateOfferAsync(http.GetRequiredAccount(), id, roomTypeId,
            offerId, request, ct)));
    }

    private static void MapFlightOffers(RouteGroupBuilder offers)
    {
        offers.MapGet("/", async ([AsParameters] AdminFlightOfferQuery query, HttpContext http,
            AdminFlightDealService service, CancellationToken ct) =>
            Paged(await service.ListAsync(http.GetRequiredAccount(), query, ct)));
        offers.MapPut("/{id}/allotment", async (string id, FlightAllotmentRequest request, HttpContext http,
            AdminFlightDealService service, CancellationToken ct) =>
            Item(await service.SetAllotmentAsync(http.GetRequiredAccount(), id, request, ct)));
        offers.MapPost("/{id}/featured", async (string id, FlightFeaturedRequest request, HttpContext http,
            AdminFlightDealService service, CancellationToken ct) =>
            Item(await service.SetFeaturedAsync(http.GetRequiredAccount(), id, request, ct)));
        offers.MapPost("/{id}/status", async (string id, FlightOfferStatusRequest request, HttpContext http,
            AdminFlightDealService service, CancellationToken ct) =>
            Item(await service.SetStatusAsync(http.GetRequiredAccount(), id, request, ct)));
    }

    private static void MapPromotions(RouteGroupBuilder promotions)
    {
        promotions.MapGet("/", async ([AsParameters] AdminPromotionQuery query, HttpContext http,
            AdminPromotionService service, CancellationToken ct) =>
            Paged(await service.ListAsync(http.GetRequiredAccount(), query, ct)));
        promotions.MapGet("/{id}", async (string id, HttpContext http, AdminPromotionService service,
            CancellationToken ct) => Item(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        promotions.MapPost("/", async (SavePromotionRequest request, HttpContext http, AdminPromotionService service,
            CancellationToken ct) => Item(await service.CreateAsync(http.GetRequiredAccount(), request, ct)));
        promotions.MapPut("/{id}", async (string id, SavePromotionRequest request, HttpContext http,
            AdminPromotionService service, CancellationToken ct) =>
            Item(await service.UpdateAsync(http.GetRequiredAccount(), id, request, ct)));
    }

    private static void MapCheckIn(RouteGroupBuilder departures)
    {
        departures.MapGet("/{id}/check-in", async (string id, HttpContext http, CheckInService service,
            CancellationToken ct) => Item(await service.GetBoardAsync(http.GetRequiredAccount(), id, ct)));
        departures.MapPost("/{id}/check-in/scan", async (string id, ScanTicketRequest request, HttpContext http,
            CheckInService service, CancellationToken ct) =>
            Item(await service.ScanAsync(http.GetRequiredAccount(), id, request, ct)));
        departures.MapPost("/{id}/check-ins", async (string id, CheckInRequest request, HttpContext http,
            CheckInService service, CancellationToken ct) =>
            Item(await service.CheckInAsync(http.GetRequiredAccount(), id, request, ct)));
        departures.MapDelete("/{id}/check-ins/{passengerId}", async (string id, string passengerId,
            HttpContext http, CheckInService service, CancellationToken ct) =>
            Item(await service.UndoAsync(http.GetRequiredAccount(), id, passengerId, ct)));
    }

    private static IResult Item<T>(T data) => Results.Ok(new ItemResponse<T>(data));

    private static IResult Paged<T>((IReadOnlyList<T> Rows, int Total) page) =>
        Results.Ok(ListResponse<T>.Paged(page.Rows, page.Total));
}
