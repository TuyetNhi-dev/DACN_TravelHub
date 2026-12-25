namespace TravelHub.Api.Features.Tours;

/// <summary>
/// When a departure takes customers: its status is sellable (open or guaranteed) and its sales have not closed,
/// i.e. departure_date − today (Vietnam date) &gt; sales_close_days (migration 026). The SQL form below is the only
/// copy of the condition in queries, so catalogue, cart, assistant and the seat-reserving UPDATE cannot drift apart.
/// </summary>
public static class DepartureSales
{
    public const int DefaultCloseDays = 2;
    public const int MinCloseDays = 0;
    public const int MaxCloseDays = 30;

    /// <summary>Condition on a <c>tour_departures d</c> row; needs the parameter <c>@today</c> (Vietnam date).</summary>
    public const string OnSaleSql =
        "d.status IN ('open', 'guaranteed') AND DATEDIFF(d.departure_date, @today) > d.sales_close_days";

    public static bool IsOnSale(string status, DateOnly departure, int closeDays, DateOnly today) =>
        DepartureStatus.IsSellable(status) && departure.DayNumber - today.DayNumber > closeDays;

    /// <summary>"Nhận khách đến hết ngày …": the last day on which <see cref="IsOnSale"/> still holds.</summary>
    public static DateOnly LastBookingDate(DateOnly departure, int closeDays) => departure.AddDays(-(closeDays + 1));
}
