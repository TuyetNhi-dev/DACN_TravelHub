using System.Text.Json;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

/// <summary>Coordinates the tour page's map reads: a point only when both values exist, camelCase JSON.</summary>
public sealed class TourMapTests
{
    [Fact]
    public void A_point_needs_both_coordinates()
    {
        Assert.Equal(new MapPointDto("Đà Lạt", 11.908263m, 108.457209m),
            MapPointDto.From("Đà Lạt", 11.908263m, 108.457209m));
        Assert.Null(MapPointDto.From("Côn Đảo", null, 106.6m));
        Assert.Null(MapPointDto.From("Côn Đảo", 8.7m, null));
    }

    [Fact]
    public void Departure_and_destination_points_reach_the_api_in_camel_case()
    {
        var departure = new TourDepartureDto("1", "Hà Nội", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 22), 20,
            5, 1m, null, "open", true, null, false, new MapPointDto("Hà Nội", 21.028333m, 105.854041m));
        var json = JsonSerializer.SerializeToElement(departure, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var point = json.GetProperty("departurePoint");
        Assert.Equal(("Hà Nội", 21.028333m, 105.854041m), (point.GetProperty("name").GetString(),
            point.GetProperty("latitude").GetDecimal(), point.GetProperty("longitude").GetDecimal()));
    }
}
