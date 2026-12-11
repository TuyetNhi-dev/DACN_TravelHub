using System.Text.Json;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>JSON schemas of the allowed tools, as the model sees them (OpenAPI-style lower-case types).</summary>
public static class AssistantToolSchemas
{
    /// <summary>Same codes as the departure picker of the site (DepartureRegions).</summary>
    public static readonly string[] RegionCodes = ["hcm", "north", "central", "highlands", "southeast", "southwest"];

    public static readonly IReadOnlyList<AiToolDefinition> All =
    [
        new(AssistantToolbox.SearchTours,
            "Tìm tour đang mở bán của SàiHành. Trả về danh sách tour (mã, tên, điểm đến, thời lượng) để hiển thị "
            + "cho khách dưới dạng thẻ có giá và lịch khởi hành thật.",
            Schema(new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["query"] = Text(
                        "Điểm đến hoặc tên tour, ví dụ \"Đà Lạt\", \"Phú Quốc\". Bỏ trống nếu khách không nói."),
                    ["departureRegion"] = new
                    {
                        type = "string", @enum = RegionCodes,
                        description = "Nơi khởi hành: hcm = TP.HCM/Sài Gòn, north = miền Bắc, central = miền Trung, "
                            + "highlands = Tây Nguyên, southeast = Đông Nam Bộ, southwest = miền Tây Nam Bộ.",
                    },
                    ["minDays"] = Days("Số ngày tối thiểu của tour."),
                    ["maxDays"] = Days("Số ngày tối đa của tour."),
                    ["maxPrice"] = new
                    {
                        type = "number", description = "Giá tối đa mỗi khách, đơn vị VND (5 triệu = 5000000).",
                    },
                    ["dateFrom"] = Text("Khởi hành từ ngày, dạng YYYY-MM-DD. Khách nêu tháng thì là ngày đầu tháng."),
                    ["dateTo"] = Text("Khởi hành đến ngày, dạng YYYY-MM-DD. Khách nêu tháng thì là ngày cuối tháng."),
                },
            })),
        new(AssistantToolbox.GetPolicy,
            "Tra cứu nội dung đã duyệt trên website SàiHành: câu hỏi thường gặp, chính sách (hủy, hoàn tiền, "
            + "thanh toán, dữ liệu cá nhân, điều khoản) và cẩm nang du lịch.",
            Schema(new
            {
                type = "object",
                properties = new Dictionary<string, object> { ["topic"] = Text("Chủ đề cần tra, ví dụ \"hủy tour\".") },
                required = new[] { "topic" },
            })),
        new(AssistantToolbox.GetTourDetail,
            "Chi tiết một tour SàiHành: lịch trình, giá từ, dịch vụ bao gồm và không bao gồm. Dùng khi khách hỏi về "
            + "một tour cụ thể đã có trong kết quả trước.",
            TourIdSchema()),
        new(AssistantToolbox.ListDepartures,
            "Các ngày khởi hành còn chỗ của một tour: ngày đi, ngày về, nơi khởi hành, số chỗ còn, giá người lớn và "
            + "trẻ em.",
            TourIdSchema(new Dictionary<string, object>
            {
                ["month"] = Text("Chỉ lấy lịch trong tháng này, dạng YYYY-MM. Bỏ trống để lấy các ngày gần nhất."),
            })),
        new(AssistantToolbox.HolidayBreaks,
            "Các kỳ nghỉ lễ sắp tới ở Việt Nam (ngày nghỉ theo luật cộng cuối tuần) và ngày nên xin nghỉ thêm để "
            + "nối dài kỳ nghỉ.",
            Schema(new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["months"] = new
                    {
                        type = "integer", minimum = 1, maximum = AssistantHolidays.MaxMonths,
                        description = "Số tháng tới cần xem, mặc định 12. Phải đủ để tới tháng khách hỏi.",
                    },
                },
            })),
        new(AssistantToolbox.BudgetTours,
            "Gợi ý tour theo TỔNG ngân sách của cả nhóm: tính tổng tiền đúng như khi đặt (người lớn, trẻ em, em bé), "
            + "trả về tour vừa ngân sách và tour vượt tối đa 10%, kèm tổng dự kiến và tiền dư.",
            Schema(new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["budget"] = new
                    {
                        type = "number", description = "Tổng ngân sách cả nhóm, VND (10 triệu = 10000000).",
                    },
                    ["adults"] = Count("Số người lớn, mặc định 1. Khách chỉ nói \"N người\" thì adults = N."),
                    ["children"] = Count("Số trẻ em, chỉ khi khách nói rõ có trẻ em hoặc bé; không tự đoán."),
                    ["infants"] = Count("Số em bé dưới 2 tuổi (tối đa bằng số người lớn)."),
                    ["departureRegion"] = new
                    {
                        type = "string", @enum = RegionCodes,
                        description = "Nơi khởi hành, cùng mã như search_tours. Bỏ trống nếu khách không nói.",
                    },
                    ["month"] = Text("Tháng khởi hành, dạng YYYY-MM. Bỏ trống nếu khách không nói."),
                    ["destination"] = Text(
                        "Điểm đến hoặc tên tour, ví dụ \"Đà Lạt\". Bỏ trống nếu khách không nói."),
                },
                required = new[] { "budget" },
            })),
        new(AssistantToolbox.WeatherForecast,
            "Thời tiết tại một điểm đến trong nước vào một ngày: dự báo theo ngày nếu trong 16 ngày tới, xa hơn thì "
            + "trung bình tháng của các năm trước (chỉ để tham khảo).",
            Schema(new
            {
                type = "object",
                properties = new Dictionary<string, object>
                {
                    ["location"] = Text("Tên điểm đến, ví dụ \"Đà Lạt\", \"Sa Pa\"."),
                    ["date"] = Text("Ngày cần xem, dạng YYYY-MM-DD, từ hôm nay trở đi."),
                },
                required = new[] { "location", "date" },
            })),
        new(AssistantToolbox.SimilarTours,
            "Gợi ý tour tương tự một tour (cùng điểm đến, bộ sưu tập, tháng khởi hành, thời lượng).",
            TourIdSchema()),
    ];

    private static JsonElement TourIdSchema(Dictionary<string, object>? extra = null)
    {
        var properties = new Dictionary<string, object>
        {
            ["tourId"] = Text("Mã số tour (trường id) lấy từ kết quả search_tours hoặc từ thẻ tour đã hiển thị."),
        };
        foreach (var (name, schema) in extra ?? []) properties[name] = schema;
        return Schema(new { type = "object", properties, required = new[] { "tourId" } });
    }

    private static object Count(string description) =>
        new { type = "integer", minimum = 0, maximum = BookingLimits.MaxTourTravelers, description };

    private static object Text(string description) => new { type = "string", description };

    private static object Days(string description) =>
        new { type = "integer", minimum = 1, maximum = TourSearchRules.MaxDays, description };

    private static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);
}
