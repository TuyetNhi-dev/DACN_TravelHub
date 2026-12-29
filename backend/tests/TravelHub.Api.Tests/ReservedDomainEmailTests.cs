using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Tests;

public sealed class ReservedDomainEmailTests
{
    // No SMTP settings: any real attempt returns false before touching the network.
    private static readonly SmtpEmailSender Sender = new(
        Options.Create(new EmailOptions { Username = "", Password = "" }), NullLogger<SmtpEmailSender>.Instance);

    private static EmailMessage To(string address) => new(address, "Khách", "Tiêu đề", "<p>x</p>", "x");

    [Theory]
    [InlineData("demo01@saihanh.example")]
    [InlineData("a@example")]
    [InlineData("nv@example.invalid")]
    [InlineData("x@shop.TEST")]
    [InlineData("x@localhost")]
    [InlineData("x@app.localhost.")]
    public async Task Reserved_domains_count_as_sent_without_smtp(string address)
    {
        Assert.True(SmtpEmailSender.IsReservedDomain(address));
        Assert.True(await Sender.SendAsync(To(address), CancellationToken.None));
    }

    [Theory]
    [InlineData("khach@gmail.com")]
    [InlineData("a@example.com")]
    [InlineData("a@mytest.vn")]
    [InlineData("a@notexample")]
    [InlineData("khong-co-a-cong")]
    public async Task Other_addresses_still_go_to_smtp(string address)
    {
        Assert.False(SmtpEmailSender.IsReservedDomain(address));
        Assert.False(await Sender.SendAsync(To(address), CancellationToken.None));
    }
}
