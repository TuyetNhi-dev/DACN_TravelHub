namespace TravelHub.Api.Configuration;

/// <summary>Configuration section "Booking". Defaults apply when the section is absent.</summary>
public sealed class BookingOptions
{
    public const string SectionName = "Booking";
    public const int DefaultTourHoldMinutes = 10;
    public const int DefaultDealHoldMinutes = 10;
    public const int DefaultHoldSweepSeconds = 30;
    public const int DefaultReminderDaysBefore = 2;
    public const int DefaultReminderSweepMinutes = 60;
    public const int DefaultPartnerPaymentHours = 24;

    /// <summary>How long tour seats stay held before an unpaid order is cancelled. Computed on the server.</summary>
    public int TourHoldMinutes { get; set; } = DefaultTourHoldMinutes;

    /// <summary>How long flight-deal allotment seats stay held before an unpaid order is cancelled.</summary>
    public int DealHoldMinutes { get; set; } = DefaultDealHoldMinutes;

    /// <summary>How often the background job looks for expired holds.</summary>
    public int HoldSweepSeconds { get; set; } = DefaultHoldSweepSeconds;

    public TimeSpan TourHold => TimeSpan.FromMinutes(TourHoldMinutes > 0 ? TourHoldMinutes : DefaultTourHoldMinutes);

    public TimeSpan DealHold =>
        TimeSpan.FromMinutes(DealHoldMinutes > 0 ? DealHoldMinutes : DefaultDealHoldMinutes);

    /// <summary>Hold length shown to the customer: tours use the tour hold, flight deals the deal hold.</summary>
    public int HoldMinutesFor(string serviceType) =>
        (int)(serviceType == Features.Bookings.ServiceType.Tour ? TourHold : DealHold).TotalMinutes;

    /// <summary>
    /// Hours a hotel or ordinary flight order may wait for payment once staff confirmed it with the partner; past
    /// that the hold-expiry job cancels it (bookings.payment_due_at, migration 027).
    /// </summary>
    public int PartnerPaymentHours { get; set; } = DefaultPartnerPaymentHours;
    public TimeSpan PartnerPaymentWindow =>
        TimeSpan.FromHours(PartnerPaymentHours > 0 ? PartnerPaymentHours : DefaultPartnerPaymentHours);
    public TimeSpan HoldSweep =>
        TimeSpan.FromSeconds(HoldSweepSeconds > 0 ? HoldSweepSeconds : DefaultHoldSweepSeconds);

    /// <summary>
    /// Off by default, so a deployed site cannot be "paid" for free; Development turns it on
    /// (appsettings.Development.json) for the offline demo, and user-secrets can override either way.
    /// </summary>
    public bool SimulatedPaymentEnabled { get; set; }

    /// <summary>
    /// Off by default: the local database may hold real people's accounts, so the reminder job neither looks for
    /// orders nor sends anything until the demo machine turns it on (user-secrets). The admin test send still works.
    /// </summary>
    public bool ReminderEnabled { get; set; }

    /// <summary>
    /// Confirmed tour orders leaving within this many days (from tomorrow, Vietnam time) get a reminder.
    /// </summary>
    public int ReminderDaysBefore { get; set; } = DefaultReminderDaysBefore;

    /// <summary>How often the reminder job looks for orders to remind.</summary>
    public int ReminderSweepMinutes { get; set; } = DefaultReminderSweepMinutes;

    public int ReminderDays => ReminderDaysBefore > 0 ? ReminderDaysBefore : DefaultReminderDaysBefore;

    public TimeSpan ReminderSweep =>
        TimeSpan.FromMinutes(ReminderSweepMinutes > 0 ? ReminderSweepMinutes : DefaultReminderSweepMinutes);

    /// <summary>
    /// Fee for cancelling a paid tour, by days left before departure. Empty by default on purpose: the
    /// configuration binder appends to a pre-filled list instead of replacing it, so defaults live in
    /// <see cref="DefaultCancellationTiers"/>.
    /// </summary>
    public List<CancellationTier> CancellationTiers { get; set; } = [];

    /// <summary>Agreed fee table (ROADMAP 7.2, "Mẫu A"); configuration may replace it as a whole.</summary>
    public static readonly IReadOnlyList<CancellationTier> DefaultCancellationTiers =
    [
        new() { MinDaysBefore = 15, FeePercent = 10 },
        new() { MinDaysBefore = 8, FeePercent = 30 },
        new() { MinDaysBefore = 4, FeePercent = 50 },
        new() { MinDaysBefore = 1, FeePercent = 75 },
        new() { MinDaysBefore = 0, FeePercent = 100 },
    ];

    /// <summary>
    /// Fee for moving a paid tour to another date (plan-biz-6, 6c), by days left before the current departure; under
    /// the lowest tier the date cannot change. Empty by default for the same binder reason as CancellationTiers.
    /// </summary>
    public List<CancellationTier> DateChangeTiers { get; set; } = [];
    public static readonly IReadOnlyList<CancellationTier> DefaultDateChangeTiers =
    [
        new() { MinDaysBefore = 15, FeePercent = 0 },
        new() { MinDaysBefore = 7, FeePercent = 10 },
    ];
    public IReadOnlyList<CancellationTier> EffectiveDateChangeTiers =>
        (DateChangeTiers.Count > 0 ? DateChangeTiers : DefaultDateChangeTiers)
            .OrderByDescending(tier => tier.MinDaysBefore).ToList();

    /// <summary>"Đặt cọc" for tour orders (Booking:Deposit).</summary>
    public DepositOptions Deposit { get; set; } = new();

    /// <summary>Configured tiers, or the defaults; always ordered from the furthest departure.</summary>
    public IReadOnlyList<CancellationTier> EffectiveCancellationTiers =>
        (CancellationTiers.Count > 0 ? CancellationTiers : DefaultCancellationTiers)
            .OrderByDescending(tier => tier.MinDaysBefore).ToList();
}

/// <summary>Booking:Deposit: a tour leaving far enough ahead may be confirmed with a deposit, the rest due later.
/// </summary>
public sealed class DepositOptions
{
    public bool Enabled { get; set; } = true;
    /// <summary>Days before departure needed, at booking, to offer the deposit.</summary>
    public int MinDaysBeforeDeparture { get; set; } = 15;
    public int Percent { get; set; } = 50;
    /// <summary>The balance is due by the end of the Vietnam day departure − this many days.</summary>
    public int BalanceDueDaysBefore { get; set; } = 7;
    /// <summary>The one reminder email goes this many days before the due day.</summary>
    public int ReminderDaysBefore { get; set; } = 2;
    /// <summary>Separate from Booking:ReminderEnabled (the departure reminder): it is part of the deposit itself.
    /// </summary>
    public bool ReminderEnabled { get; set; } = true;
}

/// <summary>
/// Cancelling at least <see cref="MinDaysBefore"/> days before departure costs <see cref="FeePercent"/>.
/// </summary>
public sealed class CancellationTier
{
    public int MinDaysBefore { get; set; }
    public int FeePercent { get; set; }
}
