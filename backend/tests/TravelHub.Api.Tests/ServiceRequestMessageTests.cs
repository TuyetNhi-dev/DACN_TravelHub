using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.ServiceRequests;

namespace TravelHub.Api.Tests;

public sealed class ServiceRequestMessageTests
{
    private static readonly ReplyRecipient Member = new("YC261229ABCDEF", "Lan <b>", "lan@example.invalid", true);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Empty_message_is_refused(string? raw) =>
        Assert.Equal(400, Assert.Throws<ApiValidationException>(() => ServiceRequestValidator.Message(raw)).StatusCode);

    [Fact]
    public void Message_longer_than_2000_characters_is_refused()
    {
        Assert.Equal(new string('a', 2000), ServiceRequestValidator.Message(" " + new string('a', 2000) + " "));
        Assert.Throws<ApiValidationException>(() => ServiceRequestValidator.Message(new string('a', 2001)));
    }

    [Fact]
    public void Email_carries_the_request_code_and_shows_markup_as_text()
    {
        var mail = ServiceRequestReplyEmail.Build(Member, "42", "<script>alert(1)</script>\nDòng hai",
            "https://saihanh.example/");

        Assert.Contains("[YC261229ABCDEF]", mail.Subject);
        Assert.DoesNotContain("<script>", mail.HtmlBody);
        Assert.Contains("&lt;script&gt;", mail.HtmlBody);
        Assert.Contains("&lt;b&gt;", mail.HtmlBody);
        Assert.Contains("<br>", mail.HtmlBody);
        Assert.Contains("https://saihanh.example/yeu-cau-cua-toi/42", mail.TextBody);
    }

    [Fact]
    public void Guest_email_points_to_the_hotline_instead_of_a_page()
    {
        var mail = ServiceRequestReplyEmail.Build(Member with { HasAccount = false }, "42", "Chào bạn",
            "https://saihanh.example");

        Assert.DoesNotContain("yeu-cau-cua-toi", mail.HtmlBody + mail.TextBody);
        Assert.Contains("hotline", mail.TextBody);
    }
}
