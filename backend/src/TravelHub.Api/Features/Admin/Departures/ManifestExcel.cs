using System.Globalization;
using ClosedXML.Excel;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>The group list as an .xlsx workbook (ClosedXML, MIT): one row per passenger, Vietnamese headings.</summary>
public static class ManifestExcel
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string SheetName = "Danh sách đoàn";
    public const int HeaderRow = 5;
    /// <summary>Widest a column may grow after AdjustToContents, so long emails do not make the sheet unreadable.</summary>
    public const double MaxColumnWidth = 40;

    public static readonly string[] Columns =
        ["STT", "Mã đơn", "Họ tên hành khách", "Loại khách", "Ngày sinh", "Ghi chú", "Người liên hệ", "Điện thoại",
            "Email", "Trạng thái thanh toán"];

    // A cell starting with one of these is read as a formula by Excel, LibreOffice or Google Sheets (CSV/formula
    // injection, OWASP); names, notes and emails are typed by customers.
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r', '\n'];

    private static readonly IReadOnlyDictionary<string, string> PassengerTypes = new Dictionary<string, string>
    {
        ["adult"] = "Người lớn", ["child"] = "Trẻ em", ["infant"] = "Em bé",
    };

    // Tour orders are paid when confirmed; pending means seats are held but not paid yet.
    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["pending"] = "Chưa thanh toán (đang giữ chỗ)", ["awaiting_supplier"] = "Chờ đối tác",
        ["awaiting_payment"] = "Chờ thanh toán", ["confirmed"] = "Đã thanh toán", ["completed"] = "Đã thanh toán",
    };

    public static byte[] Build(ManifestDto manifest)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName);
        var d = manifest.Departure;
        sheet.Cell(1, 1).Value = $"{d.TourCode} – {d.TourTitle}";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(2, 1).Value = $"Khởi hành {Day(d.DepartureDate)} từ {d.DepartureFrom}, về {Day(d.ReturnDate)}";
        sheet.Cell(3, 1).Value = $"Chi nhánh điều hành: {d.BranchName}. Tổng số khách: {manifest.TotalGuests}. "
            + $"Trạng thái lịch: {DepartureRules.Label(d.Status)}";
        for (var c = 0; c < Columns.Length; c++) sheet.Cell(HeaderRow, c + 1).Value = Columns[c];
        sheet.Row(HeaderRow).Style.Font.Bold = true;
        var row = HeaderRow;
        foreach (var line in Lines(manifest)) WriteRow(sheet, ++row, row - HeaderRow, line);
        sheet.SheetView.FreezeRows(HeaderRow);
        sheet.Columns().AdjustToContents();
        foreach (var column in sheet.ColumnsUsed().Where(c => c.Width > MaxColumnWidth)) column.Width = MaxColumnWidth;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public static string FileName(AdminDepartureDto departure) =>
        $"SH-{departure.TourCode}-{departure.DepartureDate:yyyy-MM-dd}.xlsx";

    /// <summary>One line per named passenger; an order without names still gets a line with its head count.</summary>
    private static IEnumerable<ManifestLine> Lines(ManifestDto manifest) =>
        manifest.Bookings.SelectMany(b => b.Passengers.Count > 0
            ? b.Passengers.Select(p =>
                new ManifestLine(b, p.FullName, PassengerTypes.GetValueOrDefault(p.Type, p.Type), p.BirthDate, p.Note))
            : [new ManifestLine(b, $"(chưa có tên – {b.Adults} người lớn, {b.Children} trẻ em, {b.Infants} em bé)",
                "", null, null)]);

    private static void WriteRow(IXLWorksheet sheet, int row, int number, ManifestLine line)
    {
        var b = line.Booking;
        string[] values = [number.ToString(CultureInfo.InvariantCulture), b.Code, line.Name, line.Type,
            line.Birth is { } birth ? Day(birth) : "", line.Note ?? "", b.ContactName, b.ContactPhone ?? "",
            b.ContactEmail, Statuses.GetValueOrDefault(b.Status, b.Status)];
        for (var c = 0; c < values.Length; c++) sheet.Cell(row, c + 1).Value = SafeText(values[c]);
    }

    /// <summary>Text that no spreadsheet will run: a leading formula character gets an apostrophe in front (ClosedXML
    /// stores it as Excel's quote prefix, so the cell is text).</summary>
    public static string SafeText(string value) =>
        value.Length > 0 && FormulaStarts.Contains(value[0]) ? "'" + value : value;

    private sealed record ManifestLine(ManifestBookingDto Booking, string Name, string Type, DateOnly? Birth,
        string? Note);

    private static string Day(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
