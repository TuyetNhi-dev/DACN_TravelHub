using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>A traveller still on the order (not cancelled before) and whether they already checked in.</summary>
public sealed record PartialCancelPassenger(ulong Id, string Type, bool CheckedIn);

/// <param name="Seats">Adults and children: infants travel on a lap and hold no seat.</param>
/// <param name="CancelledAmount">What the cancelled travellers paid: their fares less their share of the
/// discount. The fee table applies to this amount.</param>
public sealed record PartialCancelPlan(int Adults, int Children, int Infants, int Seats, decimal CancelledAmount,
    IReadOnlyList<PriceLineDto> RemainingLines);

/// <summary>
/// Pure rules of "Hủy bớt khách" (plan-biz-6, 6b): which travellers may go, what their part of the order cost, and
/// what the order looks like after. The service re-checks the counts in SQL (compare-and-set).
/// </summary>
public static class PartialCancelRules
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        [PassengerType.Adult] = BookingPricing.AdultLabel,
        [PassengerType.Child] = BookingPricing.ChildLabel,
        [PassengerType.Infant] = BookingPricing.InfantLabel,
    };

    public static PartialCancelPlan Plan(IReadOnlyList<PartialCancelPassenger> party, IReadOnlyCollection<ulong> ids,
        IReadOnlyList<PriceLineDto> lines, decimal subtotal, decimal discount)
    {
        var chosen = Chosen(party, ids);
        CheckWhoStays(party, chosen);
        int Count(string type) => chosen.Count(p => p.Type == type);
        var (adults, children, infants) = (Count(PassengerType.Adult), Count(PassengerType.Child),
            Count(PassengerType.Infant));
        var gross = chosen.Sum(p => Fare(lines, p.Type));
        var share = subtotal > 0 ? Math.Round(gross * discount / subtotal, 0, MidpointRounding.AwayFromZero) : 0;
        return new PartialCancelPlan(adults, children, infants, adults + children, gross - share,
            Remaining(lines, chosen));
    }

    private static List<PartialCancelPassenger> Chosen(IReadOnlyList<PartialCancelPassenger> party,
        IReadOnlyCollection<ulong> ids)
    {
        var wanted = ids.Distinct().ToList();
        var chosen = party.Where(p => wanted.Contains(p.Id)).ToList();
        if (wanted.Count == 0 || chosen.Count != wanted.Count)
            throw Invalid("Chọn khách cần hủy trong danh sách khách còn trong đơn.");
        if (chosen.Any(p => p.CheckedIn))
            throw ApiException.Conflict("Khách đã check-in không hủy được.");
        return chosen;
    }

    private static void CheckWhoStays(IReadOnlyList<PartialCancelPassenger> party, List<PartialCancelPassenger> chosen)
    {
        var staying = party.Except(chosen).ToList();
        if (staying.Count == 0)
            throw ApiException.Conflict("Không hủy hết khách ở đây: dùng \"Hủy đơn đã thanh toán\".");
        var adults = staying.Count(p => p.Type == PassengerType.Adult);
        if (adults == 0) throw ApiException.Conflict("Đơn phải còn ít nhất 1 người lớn.");
        if (staying.Count(p => p.Type == PassengerType.Infant) > adults)
            throw Invalid("Mỗi người lớn đi kèm tối đa 1 em bé: hủy thêm em bé hoặc giữ lại người lớn.");
    }

    private static decimal Fare(IReadOnlyList<PriceLineDto> lines, string type) =>
        lines.FirstOrDefault(line => line.Label == Labels[type])?.UnitPrice
        ?? throw new InvalidOperationException($"Order has no price line for {type}.");

    private static IReadOnlyList<PriceLineDto> Remaining(IReadOnlyList<PriceLineDto> lines,
        List<PartialCancelPassenger> chosen) =>
        lines.Select(line =>
        {
            var gone = chosen.Count(p => Labels[p.Type] == line.Label);
            var left = line.Quantity - gone;
            return line with { Quantity = left, Amount = line.UnitPrice * left };
        }).Where(line => line.Quantity > 0).ToList();

    private static ApiValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["passengerIds"] = [message] });
}
