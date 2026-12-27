using TravelHub.Api.Configuration;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Bookings;

/// <summary>Builds the customer-facing description frozen into each order.</summary>
public static class BookingSnapshots
{
    // Tours hold real seats and are confirmed by the payment itself; no staff call is involved (old orders keep the
    // text frozen in their snapshot).
    private static string TourTerms(TimeSpan hold, DepositOptions? deposit) =>
        $"Chỗ được giữ trong {(int)hold.TotalMinutes} phút. Đơn được xác nhận ngay khi thanh toán thành công."
        + (deposit is { Enabled: true }
            ? $" Đặt cọc {deposit.Percent}% (khi còn từ {deposit.MinDaysBeforeDeparture} ngày trở lên trước khởi hành, "
              + "trừ lịch giá ưu đãi): giữ chỗ chắc chắn; phần còn lại thanh toán đến hết ngày khởi hành − "
              + $"{deposit.BalanceDueDaysBefore} ngày, vé điện tử có sau khi thanh toán đủ. Quá hạn chưa thanh toán, đơn "
              + "tự hủy theo chính sách hủy."
            : "")
        + " Phí hủy tính trên giá trị tour, theo số ngày trước khởi hành.";
    private const string SupplierTerms =
        "Giá hợp đồng với đối tác. Đơn chưa được xác nhận: SàiHành sẽ báo lại khi đối tác xác nhận còn chỗ.";

    private const string NonRefundableTerms = "Giá ưu đãi: hủy đơn không được hoàn tiền.";

    private static readonly Dictionary<string, string> CabinLabels = new()
    {
        ["economy"] = "Phổ thông",
        ["premium_economy"] = "Phổ thông đặc biệt",
        ["business"] = "Thương gia",
        ["first"] = "Hạng nhất",
    };

    public static BookingSnapshot Tour(TourPricingRow tour, PriceQuote quote, TimeSpan hold, TourProgram? program,
        DepositOptions? deposit = null) => new(
        tour.TourTitle,
        $"{tour.TourCode} · Khởi hành từ {tour.DepartureFrom}",
        tour.DepartureDate,
        tour.ReturnDate,
        quote.Lines,
        tour.NonRefundable ? TourTerms(hold, null) + " " + NonRefundableTerms : TourTerms(hold, deposit),
        tour.NonRefundable,
        program);

    public static BookingSnapshot Hotel(HotelQuoteRow hotel, ValidHotelRequest request, PriceQuote quote) => new(
        hotel.HotelName,
        $"{hotel.RoomTypeName} · {hotel.City} · {request.Guests} khách",
        request.CheckIn,
        request.CheckOut,
        quote.Lines,
        hotel.NonRefundable ? JoinTerms(hotel.Terms) + " " + NonRefundableTerms : JoinTerms(hotel.Terms),
        hotel.NonRefundable);

    public static BookingSnapshot Flight(FlightQuoteRow flight, PriceQuote quote) => new(
        $"{flight.OriginCity} ({flight.OriginCode}) → {flight.DestinationCity} ({flight.DestinationCode})",
        $"{flight.Airline} {flight.FlightNumber} · {CabinLabels.GetValueOrDefault(flight.CabinClass, flight.CabinClass)}",
        VietnamClock.ToVietnamDate(flight.DepartAt),
        null,
        quote.Lines,
        JoinTerms(flight.Terms));

    private static string JoinTerms(string? partnerTerms) =>
        string.IsNullOrWhiteSpace(partnerTerms) ? SupplierTerms : SupplierTerms + " " + partnerTerms.Trim();
}
