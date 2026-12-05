using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Hotels;

/// <summary>
/// WHERE and ORDER BY of the public hotel search over HotelRepository's summary (alias "hits"). Only fixed SQL text
/// is appended; every value goes in as a parameter.
/// </summary>
public static class HotelSearchSql
{
    // Same accent-free match as TourSearchSql.TextMatch: the collation ignores accents except "đ".
    private const string TextMatch = """
        REPLACE(LOWER(CONCAT_WS(' ', hits.name, hits.city, hits.address)), 'đ', 'd') COLLATE utf8mb4_0900_ai_ci
        LIKE @text
        """;

    /// <summary>The summary rows of the search, filtered; the caller appends ORDER BY and paging.</summary>
    public static string Filtered(MySqlCommand command, HotelSearch search)
    {
        var sql = new StringBuilder("SELECT * FROM (")
            .Append(HotelRepository.Summary(command, search.Window)).Append(") hits WHERE 1 = 1");
        SqlFilter.AddIfPresent(sql, command, TextMatch, "@text",
            search.Text is null ? null : SqlText.Contains(search.Text));
        // A chosen stay hides hotels with no contract price for it: there is nothing to book.
        if (search.HasStay) sql.Append(" AND hits.reference_price IS NOT NULL");
        SqlFilter.AddIfPresent(sql, command, "hits.reference_price <= @maxPrice", "@maxPrice", search.MaxPrice);
        SqlFilter.AddIfPresent(sql, command, "hits.star_rating = @stars", "@stars", search.Stars);
        return sql.ToString();
    }

    /// <summary>Hotels without a price sort last on price: there is nothing to compare.</summary>
    public static string OrderBy(HotelSort sort) => sort switch
    {
        HotelSort.PriceAscending => " ORDER BY hits.reference_price IS NULL, hits.reference_price, hits.id",
        HotelSort.PriceDescending => " ORDER BY hits.reference_price IS NULL, hits.reference_price DESC, hits.id",
        HotelSort.Stars => " ORDER BY hits.star_rating IS NULL, hits.star_rating DESC, hits.id",
        _ => " ORDER BY hits.id",
    };
}
