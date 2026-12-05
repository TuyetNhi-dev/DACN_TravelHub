using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Flights;

public sealed partial class DuffelSandboxService(
    HttpClient http,
    IOptions<DuffelSandboxOptions> options,
    ILogger<DuffelSandboxService> logger)
{
    private const int MaxPassengers = 9;
    private const int SupplierTimeoutMilliseconds = 7_000;
    private const string TestNotice = "Dữ liệu sandbox để thử nghiệm; lịch bay và giá không phải dữ liệu bán thực tế.";

    public async Task<DuffelSandboxSearchResponse> SearchAsync(DuffelSandboxSearchQuery query,
        DateOnly today, CancellationToken ct)
    {
        var normalized = Validate(query, today);
        var settings = options.Value;
        if (!settings.IsConfigured)
            throw new ApiException(StatusCodes.Status503ServiceUnavailable,
                "Chưa cấu hình Duffel test token. Xem docs/setup/flight-search-sandbox.md.");

        using var request = BuildRequest(normalized, settings.TestAccessToken!);
        using var response = await SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Duffel sandbox returned HTTP {StatusCode}", (int)response.StatusCode);
            throw ProviderError(response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        try
        {
            var data = document.RootElement.GetProperty("data");
            if (data.TryGetProperty("live_mode", out var liveMode) && liveMode.GetBoolean())
                throw new ApiException(StatusCodes.Status502BadGateway, "Nhà cung cấp trả về dữ liệu ngoài chế độ test.");

            var offers = data.GetProperty("offers").EnumerateArray().Select(ParseOffer).ToArray();
            return new DuffelSandboxSearchResponse(true, TestNotice, offers);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException or IndexOutOfRangeException)
        {
            logger.LogWarning("Duffel sandbox returned an unsupported response. Cause={Cause}",
                exception.GetType().Name);
            throw new ApiException(StatusCodes.Status502BadGateway,
                "Dịch vụ thử nghiệm trả về dữ liệu không đúng định dạng.");
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("Duffel sandbox request failed. Cause={Cause}", exception.GetType().Name);
            throw new ApiException(StatusCodes.Status502BadGateway,
                "Không thể kết nối dịch vụ tìm chuyến bay thử nghiệm.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ApiException(StatusCodes.Status504GatewayTimeout,
                "Dịch vụ tìm chuyến bay thử nghiệm phản hồi quá lâu.");
        }
    }

    private static HttpRequestMessage BuildRequest(ValidatedSearch search, string token)
    {
        var slices = new List<object> { new { origin = search.From, destination = search.To, departure_date = search.Date } };
        if (search.ReturnDate is { } returnDate)
            slices.Add(new { origin = search.To, destination = search.From, departure_date = returnDate });

        var body = new
        {
            data = new
            {
                slices,
                passengers = Enumerable.Range(0, search.Passengers).Select(_ => new { type = "adult" }),
                cabin_class = search.Cabin,
            },
        };
        var request = new HttpRequestMessage(HttpMethod.Post,
            $"air/offer_requests?return_offers=true&supplier_timeout={SupplierTimeoutMilliseconds}")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Duffel-Version", "v2");
        return request;
    }

    private static DuffelSandboxOfferDto ParseOffer(JsonElement offer)
    {
        var slices = offer.GetProperty("slices").EnumerateArray().Select(ParseSlice).ToArray();
        return new DuffelSandboxOfferDto(
            ReadString(offer, "id"),
            ReadString(offer.GetProperty("owner"), "name", "Hãng bay"),
            decimal.Parse(ReadString(offer, "total_amount"), CultureInfo.InvariantCulture),
            ReadString(offer, "total_currency"),
            slices);
    }

    private static DuffelSandboxSliceDto ParseSlice(JsonElement slice)
    {
        var segments = slice.GetProperty("segments").EnumerateArray().Select(ParseSegment).ToArray();
        var first = segments[0];
        var last = segments[^1];
        return new DuffelSandboxSliceDto(first.OriginCode, first.OriginName, last.DestinationCode,
            last.DestinationName, segments);
    }

    private static DuffelSandboxSegmentDto ParseSegment(JsonElement segment)
    {
        var origin = segment.GetProperty("origin");
        var destination = segment.GetProperty("destination");
        var carrier = segment.GetProperty("operating_carrier");
        return new DuffelSandboxSegmentDto(
            ReadString(carrier, "name", "Hãng bay"),
            ReadString(segment, "operating_carrier_flight_number"),
            ReadString(origin, "iata_code"),
            ReadString(origin, "name"),
            ReadString(destination, "iata_code"),
            ReadString(destination, "name"),
            ReadString(segment, "departing_at"),
            ReadString(segment, "arriving_at"));
    }

    private static ValidatedSearch Validate(DuffelSandboxSearchQuery query, DateOnly today)
    {
        var from = query.From?.Trim().ToUpperInvariant() ?? "";
        var to = query.To?.Trim().ToUpperInvariant() ?? "";
        var cabin = string.IsNullOrWhiteSpace(query.Cabin) ? CabinClass.Economy : query.Cabin.Trim().ToLowerInvariant();
        var errors = new ValidationErrors();
        errors.AddIf(!AirportCode().IsMatch(from), "from", "Mã sân bay đi phải gồm 3 chữ cái.");
        errors.AddIf(!AirportCode().IsMatch(to), "to", "Mã sân bay đến phải gồm 3 chữ cái.");
        errors.AddIf(from.Length == 3 && from == to, "to", "Điểm đi và điểm đến phải khác nhau.");
        errors.AddIf(query.Date is null || query.Date < today, "date", "Ngày bay phải từ hôm nay trở đi.");
        errors.AddIf(query.ReturnDate is not null && query.Date is not null && query.ReturnDate < query.Date,
            "returnDate", "Ngày về không được trước ngày đi.");
        errors.AddIf(!CabinClass.All.Contains(cabin), "cabin", "Hạng vé không hợp lệ.");
        errors.AddIf(query.Passengers is < 1 or > MaxPassengers, "passengers", "Chọn từ 1 đến 9 hành khách.");
        errors.ThrowIfAny();
        return new ValidatedSearch(from, to, query.Date!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            query.ReturnDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), cabin, query.Passengers);
    }

    private static ApiException ProviderError(System.Net.HttpStatusCode status)
    {
        var code = (int)status;
        return code switch
        {
            StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden =>
                new ApiException(StatusCodes.Status503ServiceUnavailable, "Duffel test token không hợp lệ."),
            StatusCodes.Status429TooManyRequests =>
                new ApiException(StatusCodes.Status503ServiceUnavailable, "Duffel đang giới hạn yêu cầu. Thử lại sau."),
            _ => new ApiException(StatusCodes.Status502BadGateway,
                "Dịch vụ thử nghiệm không trả được kết quả chuyến bay."),
        };
    }

    private static string ReadString(JsonElement element, string property, string fallback = "") =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex AirportCode();

    private sealed record ValidatedSearch(string From, string To, string Date, string? ReturnDate, string Cabin,
        int Passengers);
}
