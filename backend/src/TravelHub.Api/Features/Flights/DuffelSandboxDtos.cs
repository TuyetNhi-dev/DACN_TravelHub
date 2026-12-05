namespace TravelHub.Api.Features.Flights;

public sealed record DuffelSandboxSearchQuery(
    string? From,
    string? To,
    DateOnly? Date,
    DateOnly? ReturnDate,
    string? Cabin,
    int Passengers);

public sealed record DuffelSandboxSearchResponse(
    bool IsTestMode,
    string Notice,
    IReadOnlyList<DuffelSandboxOfferDto> Offers);

public sealed record DuffelSandboxOfferDto(
    string OfferId,
    string Airline,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<DuffelSandboxSliceDto> Slices);

public sealed record DuffelSandboxSliceDto(
    string OriginCode,
    string OriginName,
    string DestinationCode,
    string DestinationName,
    IReadOnlyList<DuffelSandboxSegmentDto> Segments);

public sealed record DuffelSandboxSegmentDto(
    string Airline,
    string FlightNumber,
    string OriginCode,
    string OriginName,
    string DestinationCode,
    string DestinationName,
    string DepartingAt,
    string ArrivingAt);
