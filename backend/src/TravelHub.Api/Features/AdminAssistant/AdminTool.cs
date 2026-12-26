using System.Text.Json;
using TravelHub.Api.Features.Admin.Access;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Lowest role a tool needs; a higher role sees every tool of the roles below it.</summary>
public enum AdminRoleLevel
{
    Staff = 1,
    Manager = 2,
    Admin = 3,
}

public static class AdminRoleLevels
{
    /// <summary>Read from the session (AdminAccess), never from anything the model sends.</summary>
    public static AdminRoleLevel Of(AdminAccess access) =>
        access.IsAdmin ? AdminRoleLevel.Admin : access.Manage.IsEmpty ? AdminRoleLevel.Staff : AdminRoleLevel.Manager;
}

/// <summary>A link the answer offers to a back-office page (order, departure, refund, service request).</summary>
public sealed record AdminCardDto(string Kind, string Title, string Url);

/// <summary>Card kinds the admin panel knows how to label (frontend/src/lib/admin/assistant.ts).</summary>
public static class AdminCardKinds
{
    public const string Booking = "booking";
    public const string Departure = "departure";
    public const string Refund = "refund";
    public const string ServiceRequest = "service-request";
    public const string Audit = "audit";
}

/// <param name="Data">What the model reads (already scoped, redacted, customer text wrapped as untrusted).</param>
/// <param name="Summary">One plain Vietnamese line for the rule-based fallback when no model is available.</param>
public sealed record AdminToolResult(JsonElement Data, IReadOnlyList<AdminCardDto> Cards, string Summary);

/// <summary>
/// A read-only tool of the back-office assistant. It never writes, changes a status, refunds or sends anything; it
/// filters by the <see cref="AdminAccess"/> it is given (taken from the session), in SQL. Parameters is the JSON
/// schema the model sees: there is no scope, branch or region parameter on purpose.
/// </summary>
public interface IAdminTool
{
    string Name { get; }
    string Description { get; }
    JsonElement Parameters { get; }
    AdminRoleLevel MinimumRole { get; }

    /// <summary>Run with no arguments for the rule-based answer when the model is unavailable.</summary>
    bool InBriefing { get; }

    Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct);
}
