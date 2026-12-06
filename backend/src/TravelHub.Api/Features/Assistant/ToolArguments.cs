using System.Globalization;
using System.Text.Json;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>A bad argument from the model; it goes back to the model as an error, never a 500.</summary>
public sealed class ToolArgumentException(string message) : Exception(message);

/// <summary>Reads and checks tool arguments: the model is untrusted input, so every value is validated here.</summary>
public static class ToolArguments
{
    public const int MaxText = 100;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string? Text(JsonElement args, string name)
    {
        if (!TryGet(args, name, out var value)) return null;
        if (value.ValueKind != JsonValueKind.String) throw new ToolArgumentException($"{name} phải là chuỗi.");
        var text = value.GetString()!.Trim();
        if (text.Length > MaxText) throw new ToolArgumentException($"{name} tối đa {MaxText} ký tự.");
        return text.Length == 0 ? null : text;
    }

    /// <summary>A whole number in [min, max]. Models sometimes send 3 as 3.0; anything fractional is a mistake.
    /// </summary>
    public static int? Int(JsonElement args, string name, int min, int max)
    {
        if (!TryGet(args, name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && number % 1 == 0
            && number >= min && number <= max)
            return (int)number;
        throw new ToolArgumentException($"{name} phải là số nguyên từ {min} đến {max}.");
    }

    public static int? Days(JsonElement args, string name)
    {
        try
        {
            return Int(args, name, 1, TourSearchRules.MaxDays);
        }
        catch (ToolArgumentException)
        {
            throw new ToolArgumentException($"{name} phải là số ngày từ 1 đến {TourSearchRules.MaxDays}.");
        }
    }

    public static decimal? Price(JsonElement args, string name)
    {
        if (!TryGet(args, name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var price) && price > 0) return price;
        throw new ToolArgumentException($"{name} phải là số tiền VND lớn hơn 0.");
    }

    public static DateOnly? Date(JsonElement args, string name)
    {
        if (Text(args, name) is not { } raw) return null;
        return DateOnly.TryParseExact(raw, "yyyy-MM-dd", Invariant, DateTimeStyles.None, out var date)
            ? date
            : throw new ToolArgumentException($"{name} phải có dạng YYYY-MM-DD.");
    }

    /// <summary>"YYYY-MM" as the first day of that month.</summary>
    public static DateOnly? Month(JsonElement args, string name)
    {
        if (Text(args, name) is not { } raw) return null;
        return DateOnly.TryParseExact(raw + "-01", "yyyy-MM-dd", Invariant, DateTimeStyles.None, out var month)
            ? month
            : throw new ToolArgumentException($"{name} phải có dạng YYYY-MM.");
    }

    /// <summary>The numeric tour id shown in search results (as a string, like the public API).</summary>
    public static string TourId(JsonElement args)
    {
        var raw = Text(args, "tourId") ?? throw new ToolArgumentException("Thiếu tourId.");
        return ResourceId.TryParse(raw, out _)
            ? raw
            : throw new ToolArgumentException("tourId phải là mã số tour lấy từ kết quả search_tours.");
    }

    private static bool TryGet(JsonElement args, string name, out JsonElement value)
    {
        value = default;
        return args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out value)
            && value.ValueKind != JsonValueKind.Null;
    }
}
