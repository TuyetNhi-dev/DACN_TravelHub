using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>Body of the staff "Hủy đơn" and "Từ chối đơn" actions.</summary>
public sealed record StaffReasonRequest(string? Reason);

/// <summary>
/// Staff cancelling an unpaid order or rejecting one must say why: the reason goes into the audit log and the
/// customer's email, so it has to be a real sentence, not a click.
/// </summary>
public static class StaffReasonRules
{
    public const int MinLength = 5;
    public const int MaxLength = 500;

    public static string Valid(string? reason)
    {
        var text = reason?.Trim() ?? "";
        if (text.Length is < MinLength or > MaxLength)
            throw new ApiValidationException(new Dictionary<string, string[]>
            {
                ["reason"] = [$"Lý do cần từ {MinLength} đến {MaxLength} ký tự."],
            });
        return text;
    }
}
