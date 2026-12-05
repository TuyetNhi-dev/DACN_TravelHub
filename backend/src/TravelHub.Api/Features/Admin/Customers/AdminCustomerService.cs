using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Customers;

/// <summary>
/// Customer list and profile for every operator, limited to customers with an order in their scope (nationwide:
/// all customers). Locking an account is for admins only and always gives a reason. Checks: role (403), form
/// (400), then the customer (404) and its status (409).
/// </summary>
public sealed class AdminCustomerService(AdminAccessService accessService, AdminCustomerRepository repository,
    BookingRepository bookings)
{
    public const int DefaultPageSize = 20;
    private const string NotFound = "Không tìm thấy khách hàng.";

    public async Task<(IReadOnlyList<AdminCustomerSummaryDto> Rows, int Total)> ListAsync(Account account,
        AdminCustomerQuery query, CancellationToken ct)
    {
        var (_, scope) = await accessService.SelectAsync(account, query.Scope, ct);
        var errors = new ValidationErrors();
        errors.AddIf(query.Status is not null && !CustomerRules.Statuses.Contains(query.Status), "status",
            "Trạng thái lọc không hợp lệ.");
        errors.AddIf(query.Q?.Length > CustomerRules.MaxSearch, "q",
            $"Từ khóa tối đa {CustomerRules.MaxSearch} ký tự.");
        errors.ThrowIfAny();
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        return await repository.ListAsync(scope, text, query.Status, (Math.Max(1, query.Page ?? 1) - 1) * size, size,
            ct);
    }

    /// <summary>Only orders inside the operator's whole view scope are listed, whatever the top-bar choice.</summary>
    public async Task<AdminCustomerDetailDto> GetAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var customer = await repository.FindAsync(id, access.View, ct) ?? throw ApiException.NotFound(NotFound);
        var orders = await bookings.ListForStaffAsync(new StaffBookingFilter(null, null, access.View,
            CustomerId: id), ct);
        return new AdminCustomerDetailDto(customer.Id, customer.FullName, customer.Email, customer.Phone,
            customer.Status, customer.CreatedAt, customer.SignsInWithGoogle, orders, access.IsAdmin);
    }

    public Task<AdminCustomerDetailDto> LockAsync(Account account, string rawId, CustomerLockRequest request,
        CancellationToken ct) => SetLockedAsync(account, rawId, request, locking: true, ct);

    public Task<AdminCustomerDetailDto> UnlockAsync(Account account, string rawId, CustomerLockRequest request,
        CancellationToken ct) => SetLockedAsync(account, rawId, request, locking: false, ct);

    /// <summary>Open orders stay as they are; a locked customer just cannot sign in (SessionValidator).</summary>
    private async Task<AdminCustomerDetailDto> SetLockedAsync(Account account, string rawId,
        CustomerLockRequest request, bool locking, CancellationToken ct)
    {
        var access = await accessService.RequireAdminAsync(account, ct);
        var reason = CustomerRules.Reason(request, required: locking);
        var id = ResourceId.Parse(rawId, "id");
        var customer = await repository.FindAsync(id, access.View, ct) ?? throw ApiException.NotFound(NotFound);
        var (from, to) = locking
            ? (AccountStatus.Active, AccountStatus.Disabled)
            : (AccountStatus.Disabled, AccountStatus.Active);
        // Name and id, not the e-mail: the log is read by every nationwide manager.
        var summary = $"{(locking ? "Khóa" : "Mở khóa")} tài khoản khách {customer.FullName} (#{customer.Id})"
            + (reason is null ? "" : $". Lý do: {reason}");
        var audit = new AuditEntry(access.UserId, locking ? AuditActions.UserLock : AuditActions.UserUnlock,
            AuditEntities.User, customer.Id, null, null, summary, [new AuditChange("status", from, to)]);
        var result = await repository.SetStatusAsync(id, from, to, audit, ct);
        if (result == CustomerLockResult.NotCustomer) throw ApiException.NotFound(NotFound);
        if (result == CustomerLockResult.WrongStatus) throw ApiException.Conflict(CustomerRules.LockConflict(locking));
        return await GetAsync(account, rawId, ct);
    }
}
