using System.Globalization;
using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>
/// Controls on refunds (migration 028). A refund above the fee table (policy_amount), or one whose amount a staff
/// member chose with no table at all, needs a second person to mark it refunded. The refunds of one payment never
/// add up to more than it collected. The SQL that changes a refund repeats both checks.
/// </summary>
public static class RefundApprovalRules
{
    public static bool NeedsSecondPerson(decimal amount, decimal? policyAmount, ulong? createdBy) =>
        createdBy is not null && (policyAmount is null || amount > policyAmount);

    public static void EnsureCanMarkRefunded(decimal amount, decimal? policyAmount, ulong? createdBy, ulong actor)
    {
        if (NeedsSecondPerson(amount, policyAmount, createdBy) && createdBy == actor)
            throw ApiException.Forbidden("Khoản hoàn có miễn/giảm phí so với bảng phí hủy: người xác nhận đã hoàn "
                + "phải khác người tạo khoản hoàn.");
    }

    /// <param name="alreadyOwed">Pending and succeeded refunds of the payment (failed ones returned nothing).</param>
    public static void EnsureWithinPayment(decimal paid, decimal alreadyOwed, decimal amount)
    {
        if (alreadyOwed + amount > paid)
            throw ApiException.Conflict($"Tổng tiền hoàn vượt số đã thu ({Money(paid)}).");
    }

    private static string Money(decimal amount) =>
        amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
}
