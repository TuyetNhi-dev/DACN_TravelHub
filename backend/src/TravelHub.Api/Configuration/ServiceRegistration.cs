using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Auth.EmailVerification;
using TravelHub.Api.Features.Auth.Google;
using TravelHub.Api.Features.Auth.PasswordReset;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.CheckIn;
using TravelHub.Api.Features.Admin.Context;
using TravelHub.Api.Features.Admin.Customers;
using TravelHub.Api.Features.Admin.Dashboard;
using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Forecast;
using TravelHub.Api.Features.RevenueManagement;
using TravelHub.Api.Features.AdminStats;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Admin.FlightDeals;
using TravelHub.Api.Features.Admin.Hotels;
using TravelHub.Api.Features.Admin.Promotions;
using TravelHub.Api.Features.Admin.Staff;
using TravelHub.Api.Features.Admin.Tours;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Cart;
using TravelHub.Api.Features.Branches;
using TravelHub.Api.Features.Flights;
using TravelHub.Api.Features.Health;
using TravelHub.Api.Features.Hotels;
using TravelHub.Api.Features.Payments;
using TravelHub.Api.Features.Promotions;
using TravelHub.Api.Features.Recommendations;
using TravelHub.Api.Features.ServiceRequests;
using TravelHub.Api.Features.Tickets;
using TravelHub.Api.Features.Tours;
using TravelHub.Api.Features.Weather;

namespace TravelHub.Api.Configuration;

public static class ServiceRegistration
{
    public const string FrontendCorsPolicy = "Frontend";

    public static IServiceCollection AddTravelHubServices(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<DatabaseOptions>(config.GetSection("Database"));
        services.AddSingleton<MySqlConnectionFactory>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<VietnamClock>();
        services.AddScoped<AntiforgeryFilter>();

        services.AddScoped<TourRepository>().AddScoped<TourService>().AddScoped<TourBudgetService>();
        services.AddScoped<TourCollectionRepository>().AddScoped<TourCollectionService>();
        services.AddScoped<HotelRepository>().AddScoped<HotelService>();
        services.AddScoped<FlightRepository>().AddScoped<FlightService>();
        services.Configure<DuffelSandboxOptions>(config.GetSection(DuffelSandboxOptions.SectionName));
        services.AddHttpClient<DuffelSandboxService>(client =>
        {
            client.BaseAddress = new Uri("https://api.duffel.com/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddScoped<TourRecommendationRepository>().AddScoped<TourRecommendationService>();
        services.AddScoped<BranchRepository>().AddScoped<BranchService>();
        services.AddHttpClient<OpenMeteoClient>(client => client.Timeout = OpenMeteoClient.Timeout);
        services.AddScoped<WeatherRepository>().AddScoped<WeatherService>()
            .AddScoped<IPlaceWeather>(provider => provider.GetRequiredService<WeatherService>());
        services.Configure<EmailOptions>(config.GetSection("Email"));
        services.Configure<BookingOptions>(config.GetSection(BookingOptions.SectionName));
        // A missing Ticket:SigningKey is allowed at startup; ticket and scan endpoints then answer 503.
        services.Configure<TicketOptions>(config.GetSection(TicketOptions.SectionName));
        services.Configure<ForecastOptions>(config.GetSection(ForecastOptions.Section));
        services.Configure<RevenueManagementOptions>(config.GetSection(RevenueManagementOptions.Section));
        services.AddScoped<FareClassRepository>().AddScoped<FarePlanService>().AddScoped<FareAllocationService>();
        services.AddScoped<TicketRepository>().AddScoped<TicketService>();
        AddAssistant(services, config);
        // Demand forecast (docs/forecast-theory.md): SSA via ML.NET where MKL loads, managed SSA otherwise.
        services.AddScoped<ForecastRepository>().AddSingleton<ISeasonalForecaster, SsaSeasonalForecaster>()
            .AddTransient<DemandForecaster>().AddScoped<ForecastService>();
        services.AddHostedService<ForecastJob>();
        services.AddScoped<AdminToolRegistry>().AddScoped<AdminModelRunner>().AddScoped<AdminAssistantService>()
            .AddScoped<AdminBriefingService>().AddScoped<AdminDraftService>().AddScoped<AdminAssistantGateway>()
            .AddScoped<AdminAssistantRepository>().AddScoped<BookingLookupTool>().AddScoped<TourOptionsTool>()
            .AddScoped<AuditReviewRepository>().AddScoped<AuditReviewFinder>().AddScoped<AuditReviewSummariser>().AddScoped<AuditReviewService>();
        // Each tool is read-only and declares its minimum role; the registry filters them per request.
        services.AddScoped<IAdminTool>(sp => sp.GetRequiredService<BookingLookupTool>())
            .AddScoped<IAdminTool>(sp => sp.GetRequiredService<TourOptionsTool>())
            .AddScoped<IAdminTool, PartnerOrdersOverdueTool>()
            .AddScoped<IAdminTool, DeparturesNeedingAttentionTool>().AddScoped<IAdminTool, DepartureFarePlanTool>().AddScoped<IAdminTool, PendingRefundsTool>()
            .AddScoped<IAdminTool, SalesSummaryTool>().AddScoped<IAdminTool, AuditAnomaliesTool>()
            .AddScoped<IAdminTool, DepartureForecastsTool>();
        // Payment gateways are stateless. Missing provider credentials are allowed at startup; simulated payment
        // (when Booking:SimulatedPaymentEnabled) keeps working and each real gateway reports its own configuration error when called.
        services.Configure<VnPayOptions>(config.GetSection(VnPayOptions.SectionName));
        services.Configure<SePayOptions>(config.GetSection(SePayOptions.SectionName));
        services.AddSingleton<VnPayPaymentGateway>();
        services.AddSingleton<SePayPaymentGateway>();
        services.AddHttpClient<SePayOrderClient>(client => client.Timeout = SePayOrderClient.Timeout);
        services.AddScoped<BookingPaymentService>();
        services.AddScoped<PromotionService>();
        services.AddScoped<BookingEmailNotifier>();
        services.AddHostedService<TourHoldExpiryJob>();
        services.AddScoped<DepartureReminderRepository>().AddScoped<DepartureReminderService>();
        services.AddHostedService<DepartureReminderJob>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddScoped<AuthRepository>().AddScoped<AuthService>();
        services.AddScoped<EmailVerificationRepository>().AddScoped<EmailVerificationService>();
        services.AddScoped<PasswordResetService>();
        services.Configure<GoogleOptions>(config.GetSection("Google"));
        services.AddScoped<GoogleSignInService>();
        services.AddScoped<BookingRepository>().AddScoped<BookingService>().AddScoped<AdminBookingService>();
        services.AddScoped<CartRepository>().AddScoped<CartService>();
        services.AddScoped<ServiceRequestRepository>().AddScoped<ServiceRequestService>()
            .AddScoped<AdminServiceRequestService>().AddScoped<ServiceRequestMessageRepository>()
            .AddScoped<ServiceRequestReplyService>().AddScoped<MyServiceRequestRepository>()
            .AddScoped<MyServiceRequestService>();
        AddAdmin(services);

        // Browsers reach authenticated APIs through the Next.js same-origin proxy; direct CORS stays read-only.
        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"];
        services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy =>
            policy.WithOrigins(origins).WithMethods("GET").AllowAnyHeader()));
        return services;
    }

    /// <summary>Multi-branch back office (docs/architecture/admin-spec.md).</summary>
    private static void AddAdmin(IServiceCollection services)
    {
        services.AddScoped<OrganizationRepository>()
            .AddScoped<IBranchDirectory>(provider => provider.GetRequiredService<OrganizationRepository>())
            .AddScoped<AdminAccessService>();
        services.AddScoped<AuditLogRepository>().AddScoped<AuditLogService>();
        services.AddScoped<AdminContextService>().AddScoped<DashboardRepository>().AddScoped<DashboardService>();
        services.AddScoped<AdminStatsRepository>().AddScoped<AdminStatsService>();
        services.AddScoped<UnderMinimumRepository>();
        services.AddScoped<AdminTourRepository>().AddScoped<AdminTourWriter>().AddScoped<AdminTourService>();
        services.AddScoped<AdminDepartureRepository>().AddScoped<DepartureCancellation>().AddScoped<DepartureCompletion>()
            .AddScoped<AdminDepartureService>();
        services.AddScoped<AdminHotelRepository>().AddScoped<AdminHotelWriter>().AddScoped<AdminHotelService>();
        services.AddScoped<AdminCustomerRepository>().AddScoped<AdminCustomerService>();
        services.AddScoped<InvoiceService>().AddScoped<ReminderPreviewService>();
        services.AddScoped<PartialCancellationService>().AddScoped<DateChangeService>();
        services.AddScoped<PaidCancellationService>().AddScoped<RefundQueueRepository>()
            .AddScoped<RefundQueueService>();
        services.AddScoped<AdminPromotionRepository>().AddScoped<AdminPromotionService>();
        services.AddScoped<AdminFlightDealRepository>().AddScoped<AdminFlightDealWriter>()
            .AddScoped<AdminFlightDealService>();
        services.AddScoped<ManifestRepository>().AddScoped<ManifestService>();
        services.AddScoped<CheckInRepository>().AddScoped<CheckInService>();
        services.AddScoped<StaffRepository>().AddScoped<StaffService>();
        services.AddScoped<BookingActivityRepository>().AddScoped<BookingActivityService>();
    }

    /// <summary>
    /// Assistant: a missing Ai:GeminiApiKey is allowed at startup; the chat endpoint then answers 503. The HTTP timeout
    /// is a backstop only: AssistantService gives the whole turn (all model calls) AssistantRules.Timeout.
    /// </summary>
    private static void AddAssistant(IServiceCollection services, IConfiguration config)
    {
        services.Configure<AiOptions>(config.GetSection(AiOptions.SectionName));
        services.AddHttpClient<IAiProvider, GeminiProvider>(client =>
        {
            client.BaseAddress = GeminiProvider.BaseAddress;
            client.Timeout = AssistantRules.Timeout + TimeSpan.FromSeconds(5);
        });
        services.AddSingleton(_ => AssistantKnowledge.LoadEmbedded());
        services.AddSingleton(_ => AssistantHolidays.LoadEmbedded());
        services.AddScoped<ITourCatalog, TourCatalog>().AddScoped<AssistantToolbox>().AddScoped<AssistantService>();
    }

    public static void MapTravelHubEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthEndpoints();
        app.MapTourEndpoints();
        app.MapWeatherEndpoints();
        app.MapHotelEndpoints();
        app.MapFlightEndpoints();
        app.MapTourRecommendationEndpoints();
        app.MapBranchEndpoints();
        app.MapAuthEndpoints();
        app.MapBookingEndpoints();
        app.MapPromotionEndpoints();
        app.MapVnPayEndpoints();
        app.MapSePayEndpoints();
        app.MapAdminEndpoints();
        app.MapAdminCatalogEndpoints();
        app.MapAdminSystemEndpoints();
        app.MapAdminStatsEndpoints();
        app.MapServiceRequestEndpoints();
        app.MapCartEndpoints();
        app.MapAssistantEndpoints();
        app.MapAdminAssistantEndpoints();
        app.MapForecastEndpoints();
    }
}
