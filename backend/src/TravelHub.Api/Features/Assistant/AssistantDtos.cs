using System.Text.Json.Serialization;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>An earlier line of the conversation, kept by the browser (nothing is stored on the server).</summary>
public sealed record AssistantHistoryItem(string? Role, string? Text);

public sealed record AssistantChatRequest(string? Message, IReadOnlyList<AssistantHistoryItem>? History);

/// <summary>A site page the answer drew on (help, policy, travel guide anchor or the holiday page).</summary>
public sealed record AssistantSourceDto(string Title, string Url);

/// <summary>
/// One tour card. NextDepartureDate is the first bookable date shown (narrowed to the asked window when there was
/// one); AvailableSeats is the seats left on that date, read after the turn. Both null when nothing is on sale.
/// </summary>
public sealed record AssistantTourCardDto(TourSummaryDto Tour, DateOnly? NextDepartureDate, int? AvailableSeats);

/// <summary>
/// POST /api/assistant/chat. Reply is the model's plain text; Tours come straight from the catalogue tools the model
/// called, so every price, date and seat count on a card is system data, never model text. FollowUps are 2–3
/// questions built by rules from what the tools found.
/// </summary>
public sealed record AssistantReplyDto(string Reply, IReadOnlyList<AssistantTourCardDto> Tours,
    IReadOnlyList<AssistantSourceDto> Sources, IReadOnlyList<string> FollowUps)
{
    /// <summary>Tools called this turn; not part of the JSON, only sent as a header in Development for the eval.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> ToolsUsed { get; init; } = [];
}
