using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.ServiceRequests;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Trả lời khách" end to end on the real database (needs migration 035 and the demo seed): staff reply, email
/// failure and resend, read/unread on both sides, owner-only access, and no internal note in the customer API.
/// Deletes its request, messages, notes and audit rows. Opt-in (see <see cref="LocalTestDatabase"/>).
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class ServiceRequestMessageDatabaseTests
{
    private sealed class SwitchableSender : IEmailSender
    {
        public bool Works { get; set; } = true;
        public List<EmailMessage> Sent { get; } = [];

        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct)
        {
            if (Works) Sent.Add(message);
            return Task.FromResult(Works);
        }
    }

    private static readonly CancellationToken Ct = CancellationToken.None;

    [DatabaseFact]
    public async Task Staff_reply_is_saved_emailed_logged_and_read_by_the_owner_only()
    {
        var c = Connections();
        var (customer, other, adminId) = (await UserAsync(c, DemoCustomerEmail),
            await UserAsync(c, "demo02@saihanh.example"), await UserAsync(c, "quantri@saihanh.example"));
        var (sender, replies, admin, mine) = Services(c);
        var before = await CountsAsync(c);
        var id = await CreateRequestAsync(c, customer);
        try
        {
            var detail = await replies.ReplyAsync(Admin(adminId), id, new("Chào chị, <b>giá</b> vé như sau"), Ct);

            var message = Assert.Single(detail.Messages!);
            Assert.Equal((MessageSender.Staff, MessageEmailStatus.Sent), (message.Sender, message.EmailStatus));
            Assert.Equal(ServiceRequestStatus.Contacted, detail.Summary.Status);
            Assert.True(detail.Summary.HasAccount);
            Assert.Contains("[YC", Assert.Single(sender.Sent).Subject);
            Assert.Equal(1L, await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs WHERE entity_type = "
                + $"'service_request' AND entity_id = '{id}' AND action = 'service_request.reply'"));

            Assert.Equal(1, (await mine.CountUnreadAsync(customer, Ct)).Count);
            await Assert.ThrowsAsync<ApiException>(() => mine.OpenAsync(other, id, Ct));
            await Assert.ThrowsAsync<ApiException>(() => mine.ReplyAsync(other, id, new("Xin chào"), Ct));
            var opened = await mine.OpenAsync(customer, id, Ct);
            Assert.Equal("Chào chị, <b>giá</b> vé như sau", Assert.Single(opened.Messages).Body);
            Assert.Equal(0, (await mine.CountUnreadAsync(customer, Ct)).Count);

            await mine.ReplyAsync(customer, id, new("Cảm ơn, cho em hỏi thêm"), Ct);
            Assert.Equal(1, (await admin.GetAsync(Admin(adminId), id, Ct)).Summary.UnreadCustomerMessages);
            Assert.Equal(0, (await replies.OpenAsync(Admin(adminId), id, Ct)).Summary.UnreadCustomerMessages);
        }
        finally
        {
            await DeleteRequestAsync(c, id);
        }
        Assert.Equal(before, await CountsAsync(c));
    }

    [DatabaseFact]
    public async Task Failed_email_keeps_the_message_and_can_be_sent_again_once()
    {
        var c = Connections();
        var (customer, adminId) = (await UserAsync(c, DemoCustomerEmail),
            await UserAsync(c, "quantri@saihanh.example"));
        var (sender, replies, _, mine) = Services(c);
        var before = await CountsAsync(c);
        var id = await CreateRequestAsync(c, customer);
        try
        {
            sender.Works = false;
            var failed = Assert.Single((await replies.ReplyAsync(Admin(adminId), id, new("Báo giá"), Ct)).Messages!);
            Assert.Equal(MessageEmailStatus.Failed, failed.EmailStatus);

            sender.Works = true;
            var resent = await replies.ResendAsync(Admin(adminId), id, failed.Id, Ct);
            Assert.Equal(MessageEmailStatus.Sent, Assert.Single(resent.Messages!).EmailStatus);
            Assert.Single(sender.Sent);
            Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(
                () => replies.ResendAsync(Admin(adminId), id, failed.Id, Ct))).StatusCode);

            // An internal note never reaches the customer API.
            await AdminService(c).AddNoteAsync(Admin(adminId), id, new("GHI-CHU-NOI-BO khách khó tính"), Ct);
            var json = JsonSerializer.Serialize(await mine.OpenAsync(customer, id, Ct));
            Assert.DoesNotContain("GHI-CHU-NOI-BO", json);
        }
        finally
        {
            await DeleteRequestAsync(c, id);
        }
        Assert.Equal(before, await CountsAsync(c));
    }

    private static AdminServiceRequestService AdminService(MySqlConnectionFactory c) => new(
        new ServiceRequestRepository(c), new AdminAccessService(new OrganizationRepository(c)), Clock);

    private static (SwitchableSender, ServiceRequestReplyService, AdminServiceRequestService, MyServiceRequestService)
        Services(MySqlConnectionFactory c)
    {
        var sender = new SwitchableSender();
        var messages = new ServiceRequestMessageRepository(c);
        var requests = AdminService(c);
        var replies = new ServiceRequestReplyService(requests, new AdminAccessService(new OrganizationRepository(c)),
            messages, sender, Options.Create(new EmailOptions()), Clock,
            NullLogger<ServiceRequestReplyService>.Instance);
        return (sender, replies, requests, new MyServiceRequestService(new MyServiceRequestRepository(c), messages,
            Clock));
    }

    private static async Task<string> CreateRequestAsync(MySqlConnectionFactory c, ulong customer)
    {
        var service = new ServiceRequestService(new ServiceRequestRepository(c), Clock,
            NullLogger<ServiceRequestService>.Instance);
        var created = await service.CreateAsync(new CreateServiceRequestRequest(ServiceRequestType.Visa,
            "Khách Thử Trả Lời", "0903123456", null, null, true, null, JsonSerializer.SerializeToElement(new
            {
                country = "Nhật Bản", visaType = "tourist",
                travelDate = Clock.Today.AddDays(60).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                applicants = 1,
            })), customer, Ct);
        return (await ScalarAsync(c, $"SELECT id FROM service_requests WHERE request_code = '{created.Code}'"))
            .ToString(CultureInfo.InvariantCulture);
    }

    private static Account Admin(ulong id) => new(new AuthUserDto(id.ToString(CultureInfo.InvariantCulture),
        "Quản trị", "quantri@saihanh.example", null,
        [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null, AccountStatus.Active);

    private static async Task<ulong> UserAsync(MySqlConnectionFactory c, string email) =>
        (ulong)await ScalarAsync(c, $"SELECT id FROM users WHERE email = '{email}'");

    private static async Task<string> CountsAsync(MySqlConnectionFactory c) => string.Join(",",
        await ScalarAsync(c, "SELECT COUNT(*) FROM service_requests"),
        await ScalarAsync(c, "SELECT COUNT(*) FROM service_request_messages"),
        await ScalarAsync(c, "SELECT COUNT(*) FROM service_request_notes"),
        await ScalarAsync(c, "SELECT COUNT(*) FROM audit_logs"));

    private static async Task DeleteRequestAsync(MySqlConnectionFactory c, string id) =>
        await c.InTransactionAsync(async tx =>
        {
            foreach (var sql in new[]
            {
                "DELETE FROM service_request_messages WHERE service_request_id = @id",
                "DELETE FROM service_request_notes WHERE service_request_id = @id",
                "DELETE FROM audit_logs WHERE entity_type = 'service_request' AND entity_id = @id",
                "DELETE FROM service_requests WHERE id = @id",
            }) await tx.ExecuteAsync(sql, Ct, ("@id", id));
            return true;
        }, Ct);

    private static async Task<long> ScalarAsync(MySqlConnectionFactory c, string sql)
    {
        await using var connection = await c.OpenAsync(Ct);
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct));
    }
}
