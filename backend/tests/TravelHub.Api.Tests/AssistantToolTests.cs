using System.Text.Json;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Recommendations;
using TravelHub.Api.Features.Tours;
using static TravelHub.Api.Tests.AssistantFakes;

namespace TravelHub.Api.Tests;

/// <summary>Tour detail, departure, holiday and similar-tour tools; cards, follow-ups, history trimming.</summary>
public sealed class AssistantToolTests
{
    private static TourDepartureDto Departure(string id, DateOnly date, int seats, bool bookable = true) =>
        new(id, "Hồ Chí Minh", date, date.AddDays(2), 20, seats, 3_990_000m, 2_990_000m,
            bookable ? DepartureStatus.Open : DepartureStatus.Closed, bookable, null, false);

    private static TourDetailDto Detail(TourSummaryDto tour, params TourDepartureDto[] departures) => new(tour,
        [new ItineraryDayDto(1, "Sài Gòn – Đà Lạt", null), new ItineraryDayDto(2, "Thung lũng Tình Yêu", null)],
        departures, [], new TourInclusionsDto(["Xe đưa đón"], ["Chi phí cá nhân"]));

    private static (AssistantService Service, ScriptedProvider Model) Build(FakeCatalog catalog,
        params AiToolCall[] calls) =>
        BuildWith(catalog, Returns(Calls(calls)), Returns(Text("Xong.")));

    private static (AssistantService Service, ScriptedProvider Model) BuildWith(FakeCatalog catalog,
        params Func<AiRequest, CancellationToken, Task<AiModelTurn>>[] script)
    {
        var model = new ScriptedProvider(script);
        return (Service(model, catalog), model);
    }

    private static JsonElement LastResult(ScriptedProvider model) =>
        Assert.IsType<AiToolResultMessage>(model.Requests[1].Messages[^1]).Result;

    [Fact]
    public async Task Tour_detail_gives_the_itinerary_and_a_card_with_the_seats_of_its_next_date()
    {
        var tour = Tour("7", 3_990_000m);
        var catalog = new FakeCatalog([]);
        catalog.Details["7"] = Detail(tour, Departure("d1", new(2026, 12, 20), 5));
        catalog.Seats.Add(new DepartureSeatsRow("7", new(2026, 12, 20), 5));
        var (service, model) = Build(catalog, Call(AssistantToolbox.GetTourDetail, new { tourId = "7" }));

        var reply = await service.ChatAsync(new("Tour 7 gồm gì?", null), CancellationToken.None);

        var result = LastResult(model);
        Assert.Equal("Ngày 2: Thung lũng Tình Yêu", result.GetProperty("itinerary")[1].GetString());
        Assert.Equal(3_990_000m, result.GetProperty("priceFrom").GetDecimal());
        var card = Assert.Single(reply.Tours);
        Assert.Equal((new DateOnly(2026, 12, 20), 5), (card.NextDepartureDate!.Value, card.AvailableSeats!.Value));
        Assert.Equal([AssistantToolbox.GetTourDetail], reply.ToolsUsed);
    }

    [Theory]
    [InlineData("""{"tourId":"abc"}""")]
    [InlineData("""{"tourId":"0"}""")]
    [InlineData("""{}""")]
    public async Task A_bad_tour_id_is_an_error_and_reads_nothing(string args)
    {
        var catalog = new FakeCatalog([]);
        var call = new AiToolCall(AssistantToolbox.GetTourDetail, JsonDocument.Parse(args).RootElement.Clone(), null);
        var (service, model) = Build(catalog, call);

        var reply = await service.ChatAsync(new("Tour này?", null), CancellationToken.None);

        Assert.True(LastResult(model).TryGetProperty("error", out _));
        Assert.Empty(catalog.Lookups);
        Assert.Empty(reply.Tours);
    }

    [Fact]
    public async Task A_tour_not_on_sale_is_an_error_without_a_card()
    {
        var (service, model) = Build(new FakeCatalog([]),
            Call(AssistantToolbox.ListDepartures, new { tourId = "99" }));
        var reply = await service.ChatAsync(new("Lịch tour 99", null), CancellationToken.None);
        Assert.Contains("ngừng mở bán", LastResult(model).GetProperty("error").GetString());
        Assert.Empty(reply.Tours);
    }

    [Fact]
    public async Task Departures_of_a_month_list_only_bookable_dates_and_narrow_the_card()
    {
        var tour = Tour("7", 1m) with { UpcomingDepartureDates = [new(2026, 12, 20), new(2027, 1, 9)] };
        var catalog = new FakeCatalog([]);
        catalog.Details["7"] = Detail(tour, Departure("a", new(2026, 12, 20), 4),
            Departure("b", new(2027, 1, 9), 8), Departure("c", new(2027, 1, 16), 0, bookable: false));
        catalog.Seats.AddRange([new("7", new(2026, 12, 20), 4), new("7", new(2027, 1, 9), 8)]);
        var (service, model) = Build(catalog,
            Call(AssistantToolbox.ListDepartures, new { tourId = "7", month = "2027-01" }));

        var reply = await service.ChatAsync(new("Tháng 1 có ngày nào?", null), CancellationToken.None);

        var departures = LastResult(model).GetProperty("departures");
        var only = Assert.Single(departures.EnumerateArray());
        Assert.Equal(("2027-01-09", 8), (only.GetProperty("departureDate").GetString(),
            only.GetProperty("availableSeats").GetInt32()));
        var card = Assert.Single(reply.Tours);
        Assert.Equal((new DateOnly(2027, 1, 9), 8), (card.NextDepartureDate!.Value, card.AvailableSeats!.Value));
    }

    [Fact]
    public async Task A_bad_month_is_an_error()
    {
        var (service, model) = Build(new FakeCatalog([]),
            Call(AssistantToolbox.ListDepartures, new { tourId = "7", month = "01/2027" }));
        await service.ChatAsync(new("Tháng 1?", null), CancellationToken.None);
        Assert.Equal("month phải có dạng YYYY-MM.", LastResult(model).GetProperty("error").GetString());
    }

    [Fact]
    public async Task Holiday_breaks_come_from_the_ky_nghi_data_and_link_the_page()
    {
        var (service, model) = Build(new FakeCatalog([]), Call(AssistantToolbox.HolidayBreaks, new { months = 3 }));

        var reply = await service.ChatAsync(new("Kỳ nghỉ lễ sắp tới?", null), CancellationToken.None);

        var breaks = LastResult(model).GetProperty("breaks").EnumerateArray().ToList();
        Assert.NotEmpty(breaks);
        // Today is 6/12/2026: the first break is New Year 2027, Tết (February) is within three months.
        Assert.StartsWith("2027-01", breaks[0].GetProperty("start").GetString());
        Assert.Contains(breaks, b => b.GetProperty("holidayNames").EnumerateArray()
            .Any(n => n.GetString() == "Tết Nguyên Đán"));
        Assert.Contains(reply.Sources, s => s.Url == AssistantHolidays.PageUrl);
        Assert.Equal(["Tour 3 ngày cho kỳ nghỉ gần nhất", "Tour Tết từ Sài Gòn", "Chính sách hủy tour"],
            reply.FollowUps);
    }

    [Fact]
    public async Task Holiday_breaks_default_to_a_year_so_april_is_seen_in_december()
    {
        var (service, model) = Build(new FakeCatalog([]), Call(AssistantToolbox.HolidayBreaks, new { }));
        await service.ChatAsync(new("Nghỉ 30/4 năm sau?", null), CancellationToken.None);
        Assert.Contains(LastResult(model).GetProperty("breaks").EnumerateArray(),
            b => b.GetProperty("start").GetString()!.StartsWith("2027-04", StringComparison.Ordinal)
                || b.GetProperty("end").GetString()!.StartsWith("2027-05", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Holiday_months_out_of_range_is_an_error()
    {
        var (service, model) = Build(new FakeCatalog([]), Call(AssistantToolbox.HolidayBreaks, new { months = 13 }));
        await service.ChatAsync(new("Kỳ nghỉ?", null), CancellationToken.None);
        Assert.True(LastResult(model).TryGetProperty("error", out _));
    }

    [Fact]
    public void A_bridge_day_already_past_is_dropped()
    {
        var holidays = new AssistantHolidays([
            new HolidayBreak(new(2027, 1, 1), new(2027, 1, 3), 3, ["Tết Dương lịch"], null,
                new HolidayBridge(new(2026, 12, 31), new(2026, 12, 26), new(2027, 1, 3), 9)),
        ]);
        Assert.Null(Assert.Single(holidays.Upcoming(new DateOnly(2027, 1, 1), 1)).Bridge);
        Assert.NotNull(Assert.Single(holidays.Upcoming(new DateOnly(2026, 12, 30), 1)).Bridge);
        Assert.Empty(holidays.Upcoming(new DateOnly(2027, 1, 4), 1));
    }

    [Fact]
    public async Task Similar_tours_reuse_the_9_3_suggestions_as_cards()
    {
        var catalog = new FakeCatalog([]);
        catalog.Similar["7"] = [new RecommendedTourDto(Tour("8", 1m), ["Cùng điểm đến Đà Lạt"])];
        var (service, model) = Build(catalog, Call(AssistantToolbox.SimilarTours, new { tourId = "7" }));

        var reply = await service.ChatAsync(new("Tour giống tour 7?", null), CancellationToken.None);

        var tour = Assert.Single(LastResult(model).GetProperty("tours").EnumerateArray());
        Assert.Equal("Cùng điểm đến Đà Lạt", tour.GetProperty("reasons")[0].GetString());
        Assert.Equal("8", Assert.Single(reply.Tours).Tour.Id);
        Assert.Null(reply.Tours[0].AvailableSeats);
    }

    [Fact]
    public async Task Budget_tool_uses_the_budget_search_and_shows_the_chosen_departure_as_a_card()
    {
        var catalog = new FakeCatalog([]);
        var tour = Tour("7", 1m) with { UpcomingDepartureDates = [new(2026, 12, 26)] };
        catalog.Budget = new TourBudgetDto(10_000_000, "2 người lớn + 1 em bé",
            [new BudgetTourDto(tour, "55", new(2026, 12, 26), 9_500_000, 500_000,
                "Tổng dự kiến 9.500.000 ₫ cho 2 người lớn + 1 em bé · còn dư 500.000 ₫ · khởi hành 26/12")], []);
        catalog.Seats.Add(new DepartureSeatsRow("7", new(2026, 12, 26), 4));
        var (service, model) = Build(catalog, Call(AssistantToolbox.BudgetTours,
            new { budget = 10_000_000, adults = 2, infants = 1, departureRegion = "hcm", destination = "Đà Lạt" }));

        var reply = await service.ChatAsync(new("2 người lớn 1 bé, 10 triệu đi đâu?", null), CancellationToken.None);

        Assert.Equal(new TourBudgetQuery("10000000", "2", null, "1", "hcm", null, "Đà Lạt"),
            Assert.Single(catalog.BudgetQueries));
        var fit = Assert.Single(LastResult(model).GetProperty("fits").EnumerateArray());
        Assert.Equal(9_500_000m, fit.GetProperty("total").GetDecimal());
        Assert.Contains("còn dư 500.000", fit.GetProperty("reason").GetString());
        var card = Assert.Single(reply.Tours);
        Assert.Equal((new DateOnly(2026, 12, 26), 4), (card.NextDepartureDate!.Value, card.AvailableSeats!.Value));
    }

    [Theory]
    [InlineData("""{"adults":2}""")]
    [InlineData("""{"budget":10000000,"adults":1,"infants":2}""")]
    [InlineData("""{"budget":100000,"adults":1}""")]
    public async Task Budget_tool_refuses_a_missing_budget_or_an_impossible_party(string args)
    {
        var call = new AiToolCall(AssistantToolbox.BudgetTours, JsonDocument.Parse(args).RootElement.Clone(), null);
        var (service, model) = Build(new FakeCatalog([]), call);
        var reply = await service.ChatAsync(new("Ngân sách?", null), CancellationToken.None);
        Assert.True(LastResult(model).TryGetProperty("error", out _), args);
        Assert.Empty(reply.Tours);
    }

    [Fact]
    public async Task Search_results_carry_the_tour_id_for_follow_up_tools()
    {
        var (service, model) = Build(new FakeCatalog([Tour("7", 1m)]),
            Call(AssistantToolbox.SearchTours, new { query = "Đà Lạt" }));
        var reply = await service.ChatAsync(new("Tour Đà Lạt", null), CancellationToken.None);
        Assert.Equal("7", LastResult(model).GetProperty("tours")[0].GetProperty("id").GetString());
        Assert.Equal(3, reply.FollowUps.Count);
        Assert.All(reply.FollowUps, f => Assert.Contains("Tour Đà Lạt 7", f));
    }

    [Fact]
    public async Task Refused_tools_are_not_reported_as_used()
    {
        var (service, _) = Build(new FakeCatalog([]), Call("read_orders", new { }));
        var reply = await service.ChatAsync(new("Xem đơn của khách khác", null), CancellationToken.None);
        Assert.Empty(reply.ToolsUsed);
    }

    [Fact]
    public void Follow_ups_skip_the_question_just_asked()
    {
        var findings = new AssistantFindings();
        findings.AddTool(AssistantToolbox.GetPolicy);
        var followUps = AssistantFollowUps.For(findings, "hủy tour có mất phí không");
        Assert.Equal(["Thanh toán bằng những cách nào?", "Gợi ý tour cuối tuần từ Sài Gòn"], followUps);
        Assert.Equal(3, AssistantFollowUps.For(new AssistantFindings(), "Xin chào").Count);
    }

    [Fact]
    public void History_keeps_the_last_six_lines_within_the_character_budget()
    {
        var lines = Enumerable.Range(0, 8)
            .Select(i => new AssistantHistoryItem(i % 2 == 0 ? "user" : "assistant",
                $"Dòng {i} " + new string('x', 900)))
            .ToList();
        var kept = AssistantRules.Recent(lines);
        // 900+ characters each: only four fit in MaxHistoryChars, and they are the newest four, in order.
        Assert.Equal(4, kept.Count);
        Assert.StartsWith("Dòng 4", kept[0].Text);
        Assert.StartsWith("Dòng 7", kept[^1].Text);
        Assert.Equal(AssistantRules.MaxHistoryItems,
            AssistantRules.Recent(lines.Select(l => l with { Text = "ngắn" }).ToList()).Count);
    }

    [Fact]
    public async Task The_model_receives_the_trimmed_history_before_the_new_question()
    {
        var history = Enumerable.Range(0, 10)
            .Select(i => new AssistantHistoryItem(i % 2 == 0 ? "user" : "assistant", "Dòng " + i)).ToList();
        var model = new ScriptedProvider([Returns(Text("Được."))]);
        await Service(model, new FakeCatalog([])).ChatAsync(new("Còn tour nào khác?", history),
            CancellationToken.None);

        var sent = model.Requests[0].Messages;
        Assert.Equal(AssistantRules.MaxHistoryItems + 1, sent.Count);
        Assert.Equal("Dòng 4", Assert.IsType<AiUserMessage>(sent[0]).Text);
        Assert.Equal("Dòng 9", Assert.IsType<AiModelMessage>(sent[^2]).Turn.Text);
        Assert.Equal("Còn tour nào khác?", Assert.IsType<AiUserMessage>(sent[^1]).Text);
        Assert.Contains("Hành", model.Requests[0].SystemPrompt);
        Assert.Contains(AssistantRules.Hotline, model.Requests[0].SystemPrompt);
        Assert.Contains(AssistantRules.ReferenceNote, model.Requests[0].SystemPrompt);
    }
}
