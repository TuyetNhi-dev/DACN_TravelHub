using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.Bookings;

public sealed record ValidPassenger(string FullName, string PassengerType, DateOnly? BirthDate, string? Note = null);

public sealed record ValidTourRequest(ulong DepartureId, int Adults, int Children, int Infants,
    IReadOnlyList<ValidPassenger> Passengers);

public sealed record ValidHotelRequest(ulong RoomTypeId, DateOnly CheckIn, DateOnly CheckOut, int Rooms, int Guests,
    string LeadGuestName);

public sealed record ValidFlightRequest(ulong OfferId, IReadOnlyList<ValidPassenger> Passengers);

/// <summary>Shape and range checks only; availability and prices are checked against the database.</summary>
public static class BookingRequestValidator
{
    public static ValidTourRequest Tour(CreateTourBookingRequest request)
    {
        var errors = new ValidationErrors();
        var total = request.AdultCount + request.ChildCount;
        var departureId = TourCounts(request.DepartureId, request.AdultCount, request.ChildCount,
            request.InfantCount, errors);
        var passengers = Passengers(request.Passengers, errors, allowInfants: true);
        errors.AddIf(passengers.Count != total + request.InfantCount
            || CountOf(passengers, PassengerType.Adult) != request.AdultCount
            || CountOf(passengers, PassengerType.Infant) != request.InfantCount, "passengers",
            "Danh sách khách phải khớp số người lớn, trẻ em và em bé.");
        errors.ThrowIfAny();
        return new ValidTourRequest(departureId, request.AdultCount, request.ChildCount, request.InfantCount,
            passengers);
    }

    /// <summary>The same departure and head-count checks as <see cref="Tour"/>, for a quote (no names yet).</summary>
    public static ValidTourRequest TourQuote(TourQuoteRequest request)
    {
        var errors = new ValidationErrors();
        var departureId = TourCounts(request.DepartureId, request.AdultCount, request.ChildCount,
            request.InfantCount, errors);
        errors.ThrowIfAny();
        return new ValidTourRequest(departureId, request.AdultCount, request.ChildCount, request.InfantCount, []);
    }

    private static ulong TourCounts(string? rawDepartureId, int adults, int children, int infants,
        ValidationErrors errors)
    {
        errors.AddIf(!ResourceId.TryParse(rawDepartureId, out var departureId), "departureId",
            "Vui lòng chọn lịch khởi hành.");
        errors.AddIf(adults < 1, "adultCount", "Cần ít nhất một người lớn.");
        errors.AddIf(children < 0, "childCount", "Số trẻ em không hợp lệ.");
        errors.AddIf(infants < 0 || infants > adults, "infantCount", "Mỗi người lớn đi kèm tối đa một em bé.");
        errors.AddIf(adults + children > BookingLimits.MaxTourTravelers, "adultCount",
            $"Mỗi đơn tối đa {BookingLimits.MaxTourTravelers} khách. Đoàn lớn hơn vui lòng liên hệ tổng đài.");
        return departureId;
    }

    /// <summary>
    /// Infant rules that need the departure: it must sell infants (an infant fare is set) and every infant must be
    /// under <see cref="BookingLimits.InfantMaxAgeYears"/> on the departure date, born no later than today.
    /// </summary>
    public static void TourInfants(ValidTourRequest tour, decimal? infantPrice, DateOnly departureDate,
        DateOnly today)
    {
        if (tour.Infants == 0) return;
        var errors = new ValidationErrors();
        errors.AddIf(infantPrice is null, "infantCount", "Lịch khởi hành này chưa nhận em bé.");
        var oldestAllowed = departureDate.AddYears(-BookingLimits.InfantMaxAgeYears);
        foreach (var (passenger, index) in tour.Passengers.Select((p, i) => (p, i)))
        {
            if (passenger.PassengerType != PassengerType.Infant) continue;
            errors.AddIf(passenger.BirthDate is not { } born || born <= oldestAllowed || born > today,
                $"passengers[{index}].birthDate",
                $"Em bé phải dưới {BookingLimits.InfantMaxAgeYears} tuổi vào ngày khởi hành.");
        }
        errors.ThrowIfAny();
    }

    private static int CountOf(IEnumerable<ValidPassenger> passengers, string type) =>
        passengers.Count(p => p.PassengerType == type);

    public static ValidHotelRequest Hotel(CreateHotelBookingRequest request, DateOnly today)
    {
        var errors = new ValidationErrors();
        errors.AddIf(!ResourceId.TryParse(request.RoomTypeId, out var roomTypeId), "roomTypeId",
            "Vui lòng chọn loại phòng.");
        errors.AddIf(request.CheckIn is null || request.CheckIn < today, "checkIn",
            "Ngày nhận phòng phải từ hôm nay trở đi.");
        var nights = request is { CheckIn: { } start, CheckOut: { } end } ? BookingPricing.Nights(start, end) : 0;
        errors.AddIf(nights is < 1 or > BookingLimits.MaxNights, "checkOut",
            $"Ngày trả phòng phải sau ngày nhận phòng, tối đa {BookingLimits.MaxNights} đêm.");
        errors.AddIf(request.RoomCount is < 1 or > BookingLimits.MaxRooms, "roomCount",
            $"Số phòng từ 1 đến {BookingLimits.MaxRooms}.");
        errors.AddIf(request.GuestCount < request.RoomCount || request.GuestCount < 1, "guestCount",
            "Mỗi phòng cần ít nhất một khách.");
        var name = ValidName(request.LeadGuestName, "leadGuestName", errors);
        errors.ThrowIfAny();
        return new ValidHotelRequest(roomTypeId, request.CheckIn!.Value, request.CheckOut!.Value,
            request.RoomCount, request.GuestCount, name!);
    }

    public static ValidFlightRequest Flight(CreateFlightBookingRequest request)
    {
        var errors = new ValidationErrors();
        errors.AddIf(!ResourceId.TryParse(request.OfferId, out var offerId), "offerId", "Vui lòng chọn chuyến bay.");
        var passengers = Passengers(request.Passengers, errors, allowInfants: false);
        errors.AddIf(passengers.Count is < 1 or > BookingLimits.MaxFlightPassengers, "passengers",
            $"Mỗi đơn từ 1 đến {BookingLimits.MaxFlightPassengers} hành khách.");
        errors.AddIf(passengers.Count > 0 && passengers.All(p => p.PassengerType != PassengerType.Adult),
            "passengers", "Cần ít nhất một hành khách người lớn.");
        errors.ThrowIfAny();
        return new ValidFlightRequest(offerId, passengers);
    }

    private static List<ValidPassenger> Passengers(IReadOnlyList<PassengerInput>? input, ValidationErrors errors,
        bool allowInfants)
    {
        var result = new List<ValidPassenger>();
        foreach (var (passenger, index) in (input ?? []).Select((p, i) => (p, i)))
        {
            var field = $"passengers[{index}]";
            var name = ValidName(passenger.FullName, field + ".fullName", errors);
            var type = passenger.PassengerType?.Trim().ToLowerInvariant();
            var knownType = type is PassengerType.Adult or PassengerType.Child
                || (allowInfants && type == PassengerType.Infant);
            errors.AddIf(!knownType, field + ".passengerType", allowInfants
                ? "Loại khách chỉ gồm người lớn, trẻ em hoặc em bé."
                : "Loại khách chỉ gồm người lớn hoặc trẻ em.");
            // Required here so the age check after loading the departure always has a date to compare.
            errors.AddIf(type == PassengerType.Infant && passenger.BirthDate is null, field + ".birthDate",
                "Vui lòng nhập ngày sinh của em bé.");
            var note = PassengerNote(passenger.Note);
            errors.AddIf(note is { Length: > BookingLimits.MaxPassengerNoteLength }, field + ".note",
                $"Ghi chú tối đa {BookingLimits.MaxPassengerNoteLength} ký tự.");
            if (name is not null && knownType) result.Add(new ValidPassenger(name, type!, passenger.BirthDate, note));
        }
        return result;
    }

    /// <summary>
    /// Đặt hộ: name and Vietnamese phone are required, email is optional. Null input means "contact the account".
    /// The phone is stored normalised ("0…" digits) and the email lower-cased, as on accounts.
    /// </summary>
    public static BookingContactDto? Contact(BookingContactInput? input)
    {
        if (input is null) return null;
        var errors = new ValidationErrors();
        var name = ValidName(input.FullName, "contact.fullName", errors);
        var phone = PhoneNumber.NormalizeVietnamese(input.Phone);
        errors.AddIf(phone is null, "contact.phone", PhoneNumber.InvalidMessage);
        var hasEmail = !string.IsNullOrWhiteSpace(input.Email);
        errors.AddIf(hasEmail && !AuthService.IsValidEmail(input.Email), "contact.email", "Email không hợp lệ.");
        errors.ThrowIfAny();
        return new BookingContactDto(name!, phone!, hasEmail ? AuthService.NormalizeEmail(input.Email!) : null);
    }

    /// <summary>
    /// One line of plain text: line breaks and other control characters become spaces, runs of spaces collapse, and
    /// an empty note is stored as NULL.
    /// </summary>
    public static string? PassengerNote(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var text = string.Join(' ', new string(raw.Select(c => char.IsControl(c) ? ' ' : c).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length == 0 ? null : text;
    }

    private static string? ValidName(string? raw, string field, ValidationErrors errors)
    {
        var name = raw?.Trim();
        var valid = name is { Length: >= BookingLimits.MinNameLength and <= BookingLimits.MaxNameLength };
        errors.AddIf(!valid, field, "Họ tên cần từ 2 đến 160 ký tự.");
        return valid ? name : null;
    }
}
