using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.ServiceRequests;

/// <summary>"Yêu cầu của tôi": requests sent while signed in. Someone else's request is a 404, like a missing one.
/// </summary>
public sealed class MyServiceRequestService(MyServiceRequestRepository repository,
    ServiceRequestMessageRepository messages, VietnamClock clock)
{
    private const string NotFoundMessage = "Không tìm thấy yêu cầu tư vấn.";

    public Task<IReadOnlyList<MyServiceRequestSummaryDto>> ListAsync(ulong userId, CancellationToken ct) =>
        repository.ListAsync(userId, ct);

    public async Task<ServiceRequestCountDto> CountUnreadAsync(ulong userId, CancellationToken ct) =>
        new(await repository.CountUnreadAsync(userId, ct));

    /// <summary>Opening the request reads every staff reply in it (clears the red dot).</summary>
    public async Task<MyServiceRequestDetailDto> OpenAsync(ulong userId, string rawId, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var detail = await LoadAsync(id, userId, ct);
        if (detail.Summary.UnreadMessages == 0) return detail;
        await messages.MarkReadAsync(id, MessageSender.Staff, clock.UtcNow, ct);
        return detail with { Summary = detail.Summary with { UnreadMessages = 0 } };
    }

    public async Task<MyServiceRequestDetailDto> ReplyAsync(ulong userId, string rawId,
        SendServiceRequestMessageRequest request, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var body = ServiceRequestValidator.Message(request.Message);
        if (!await messages.AddCustomerMessageAsync(id, userId, body, clock.UtcNow, ct))
            throw ApiException.NotFound(NotFoundMessage);
        return await LoadAsync(id, userId, ct);
    }

    private async Task<MyServiceRequestDetailDto> LoadAsync(ulong id, ulong userId, CancellationToken ct) =>
        await repository.FindAsync(id, userId, ct) ?? throw ApiException.NotFound(NotFoundMessage);
}
