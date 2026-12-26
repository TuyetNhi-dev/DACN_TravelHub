using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.Customers;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/bookings").WithTags("Admin")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();

        group.MapGet("/", async ([AsParameters] AdminBookingQuery query, HttpContext http,
            AdminBookingService service, CancellationToken ct) =>
            Results.Ok(ListResponse<BookingSummaryDto>.From(
                await service.ListAsync(http.GetRequiredAccount(), query, ct))));
        group.MapGet("/{id}", async (string id, HttpContext http, AdminBookingService service,
            CancellationToken ct) => Item(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        group.MapPost("/{id}/confirm", async (string id, ConfirmBookingRequest request, HttpContext http,
            AdminBookingService service, CancellationToken ct) =>
            Item(await service.ConfirmAsync(http.GetRequiredAccount(), id, request, ct)));
        group.MapPost("/{id}/reject", async (string id, StaffReasonRequest request, HttpContext http,
            AdminBookingService service, CancellationToken ct) =>
            Item(await service.RejectAsync(http.GetRequiredAccount(), id, request, ct)));
        group.MapPost("/{id}/complete", async (string id, HttpContext http, AdminBookingService service,
            CancellationToken ct) => Item(await service.CompleteAsync(http.GetRequiredAccount(), id, ct)));
        group.MapPost("/{id}/cancel", async (string id, StaffReasonRequest request, HttpContext http,
            AdminBookingService service, CancellationToken ct) =>
            Item(await service.CancelAsync(http.GetRequiredAccount(), id, request, ct)));
        group.MapGet("/{id}/activity", async (string id, HttpContext http, BookingActivityService service,
            CancellationToken ct) => Results.Ok(new ItemResponse<BookingActivityDto>(
                await service.GetAsync(http.GetRequiredAccount(), id, ct))));
        group.MapPost("/{id}/refunds/{refundId}/resolve", async (string id, string refundId,
            ResolveRefundRequest request, HttpContext http, BookingActivityService service, CancellationToken ct) =>
            Results.Ok(new ItemResponse<BookingActivityDto>(
                await service.ResolveRefundAsync(http.GetRequiredAccount(), id, refundId, request, ct))));
        group.MapGet("/{id}/partial-cancel/quote", async (string id, string? passengerIds, HttpContext http,
            PartialCancellationService service, CancellationToken ct) => Results.Ok(
                new ItemResponse<PartialCancelQuoteDto>(
                    await service.QuoteAsync(http.GetRequiredAccount(), id, passengerIds, ct))));
        group.MapPost("/{id}/partial-cancel", async (string id, PartialCancelRequest request, HttpContext http,
            PartialCancellationService service, CancellationToken ct) =>
            Item(await service.CancelAsync(http.GetRequiredAccount(), id, request, ct)));
        group.MapGet("/{id}/date-change/options", async (string id, HttpContext http, DateChangeService service,
            CancellationToken ct) => Results.Ok(ListResponse<DateChangeOptionDto>.From(
                await service.OptionsAsync(http.GetRequiredAccount(), id, ct))));
        group.MapPost("/{id}/date-change", async (string id, DateChangeRequest request, HttpContext http,
            DateChangeService service, CancellationToken ct) =>
            Item(await service.ChangeAsync(http.GetRequiredAccount(), id, request, ct)));
        group.MapPost("/{id}/refunds/{refundId}/retry", async (string id, string refundId, HttpContext http,
            BookingActivityService service, CancellationToken ct) => Results.Ok(new ItemResponse<BookingActivityDto>(
                await service.RetryRefundAsync(http.GetRequiredAccount(), id, refundId, ct))));
        group.MapPost("/{id}/notes", async (string id, BookingNoteRequest request, HttpContext http,
            BookingActivityService service, CancellationToken ct) => Results.Ok(new ItemResponse<BookingActivityDto>(
                await service.AddNoteAsync(http.GetRequiredAccount(), id, request, ct))));
        MapCustomers(app);
        MapRefunds(app);
    }

    /// <summary>Cancelling paid orders (managers, admins) and the refund queue every operator reads.</summary>
    private static void MapRefunds(IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").WithTags("Admin")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
        admin.MapPost("/bookings/{id}/invoice", async (string id, IssueInvoiceRequest request, HttpContext http,
            InvoiceService service, CancellationToken ct) =>
            Item(await service.MarkIssuedAsync(http.GetRequiredAccount(), id, request, ct)));
        admin.MapPost("/bookings/{id}/reminder-preview", async (string id, HttpContext http,
            ReminderPreviewService service, CancellationToken ct) =>
            Results.Ok(new ItemResponse<ReminderPreviewResultDto>(await service.SendAsync(http.GetRequiredAccount(), id,
                ct))));
        admin.MapPost("/bookings/{id}/cancel-paid", async (string id, PaidCancelRequest request, HttpContext http,
            PaidCancellationService service, CancellationToken ct) =>
            Item(await service.CancelAsync(http.GetRequiredAccount(), id, request, ct)));
        admin.MapGet("/refunds", async ([AsParameters] RefundQueueQuery query, HttpContext http,
            RefundQueueService service, CancellationToken ct) =>
        {
            var (rows, total) = await service.ListAsync(http.GetRequiredAccount(), query, ct);
            return Results.Ok(ListResponse<RefundQueueItemDto>.Paged(rows, total));
        });
    }

    /// <summary>Customer list and profile (every operator, inside their scope); lock and unlock (admins).</summary>
    private static void MapCustomers(IEndpointRouteBuilder app)
    {
        var customers = app.MapGroup("/api/admin/customers").WithTags("Admin")
            .RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
        customers.MapGet("/", async ([AsParameters] AdminCustomerQuery query, HttpContext http,
            AdminCustomerService service, CancellationToken ct) =>
        {
            var (rows, total) = await service.ListAsync(http.GetRequiredAccount(), query, ct);
            return Results.Ok(ListResponse<AdminCustomerSummaryDto>.Paged(rows, total));
        });
        customers.MapGet("/{id}", async (string id, HttpContext http, AdminCustomerService service,
            CancellationToken ct) => Customer(await service.GetAsync(http.GetRequiredAccount(), id, ct)));
        customers.MapPost("/{id}/lock", async (string id, CustomerLockRequest request, HttpContext http,
            AdminCustomerService service, CancellationToken ct) =>
            Customer(await service.LockAsync(http.GetRequiredAccount(), id, request, ct)));
        customers.MapPost("/{id}/unlock", async (string id, CustomerLockRequest request, HttpContext http,
            AdminCustomerService service, CancellationToken ct) =>
            Customer(await service.UnlockAsync(http.GetRequiredAccount(), id, request, ct)));
    }

    private static IResult Customer(AdminCustomerDetailDto customer) =>
        Results.Ok(new ItemResponse<AdminCustomerDetailDto>(customer));

    private static IResult Item(BookingDetailDto booking) => Results.Ok(new ItemResponse<BookingDetailDto>(booking));
}
