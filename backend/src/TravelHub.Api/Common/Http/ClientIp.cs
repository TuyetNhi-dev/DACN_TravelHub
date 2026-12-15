namespace TravelHub.Api.Common.Http;

/// <summary>
/// The caller's address (forwarded headers are trusted from loopback only, see SecurityRegistration). Kestrel reports
/// IPv4 clients as IPv6-mapped; they are turned back into dotted IPv4, which VNPAY's vnp_IpAddr expects and which
/// keeps one client in one rate-limit bucket.
/// </summary>
public static class ClientIp
{
    public static string Of(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is null) return "127.0.0.1";
        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }
}
