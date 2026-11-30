using System.Net;

namespace Yuzuy.Infrastructure.Checks;

/// <summary>Decides which resolved addresses a check may open a socket to.</summary>
public interface ICheckAddressPolicy
{
    bool IsAllowed(IPAddress address);
}

/// <summary>
/// SSRF guard (ADR 0004): only globally routable unicast addresses pass. Ranges come from the IANA
/// special-purpose registries, plus the Azure platform address 168.63.129.16, which is public on paper but is the
/// host's WireServer from inside Azure.
/// </summary>
public sealed class PublicAddressPolicy : ICheckAddressPolicy
{
    private static readonly IPNetwork[] BlockedIPv4 =
    [
        IPNetwork.Parse("0.0.0.0/8"),
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"),
        IPNetwork.Parse("127.0.0.0/8"),
        IPNetwork.Parse("168.63.129.16/32"),
        IPNetwork.Parse("169.254.0.0/16"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"),
        IPNetwork.Parse("192.0.2.0/24"),
        IPNetwork.Parse("192.88.99.0/24"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("198.51.100.0/24"),
        IPNetwork.Parse("203.0.113.0/24"),
        IPNetwork.Parse("224.0.0.0/4"),
        IPNetwork.Parse("240.0.0.0/4")
    ];

    // Loopback, ULA, link-local, site-local, multicast, NAT64, and unspecified all fall outside 2000::/3.
    private static readonly IPNetwork GlobalUnicastIPv6 = IPNetwork.Parse("2000::/3");

    private static readonly IPNetwork[] BlockedIPv6 =
    [
        IPNetwork.Parse("2001::/23"),
        IPNetwork.Parse("2001:db8::/32"),
        IPNetwork.Parse("2002::/16"),
        IPNetwork.Parse("3fff::/20")
    ];

    public bool IsAllowed(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            System.Net.Sockets.AddressFamily.InterNetwork => !BlockedIPv4.Any(n => n.Contains(address)),
            System.Net.Sockets.AddressFamily.InterNetworkV6 =>
                GlobalUnicastIPv6.Contains(address) && !BlockedIPv6.Any(n => n.Contains(address)),
            _ => false
        };
    }
}
