using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Customers;

public sealed record AdminCustomerQuery(string? Scope, string? Q, string? Status, int? Page, int? PageSize);

/// <summary>Order count and last order date only count orders sold inside the chosen scope.</summary>
public sealed record AdminCustomerSummaryDto(string Id, string FullName, string Email, string? Phone, string Status,
    DateTime CreatedAt, int BookingCount, DateTime? LastBookingAt);

/// <summary>A customer profile with the orders the operator may see (newest first).</summary>
public sealed record AdminCustomerDetailDto(string Id, string FullName, string Email, string? Phone, string Status,
    DateTime CreatedAt, bool SignsInWithGoogle, IReadOnlyList<BookingSummaryDto> Bookings, bool CanLock);

public sealed record CustomerLockRequest(string? Reason);

public sealed record CustomerProfileRow(string Id, string FullName, string Email, string? Phone, string Status,
    DateTime CreatedAt, bool SignsInWithGoogle);

public enum CustomerLockResult { Changed, NotCustomer, WrongStatus }

/// <summary>Server rules of the customer screens. Pure, so they are unit-tested.</summary>
public static class CustomerRules
{
    public const int MinReason = 5;
    public const int MaxReason = 500;
    public const int MaxSearch = 100;

    /// <summary>Account statuses a customer list can filter on (users.status).</summary>
    public static readonly IReadOnlySet<string> Statuses =
        new HashSet<string> { AccountStatus.Active, AccountStatus.Pending, AccountStatus.Disabled };

    /// <summary>A lock always says why (it goes to the audit log); an unlock may.</summary>
    public static string? Reason(CustomerLockRequest request, bool required)
    {
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is null && !required) return null;
        if (reason is null || reason.Length is < MinReason or > MaxReason)
            throw new ApiValidationException(new Dictionary<string, string[]>
            {
                ["reason"] = [$"Lý do cần từ {MinReason} đến {MaxReason} ký tự."],
            });
        return reason;
    }

    public static string LockConflict(bool locking) =>
        locking ? "Chỉ khóa được tài khoản đang hoạt động." : "Tài khoản này không bị khóa.";
}
