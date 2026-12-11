using System.Net;

namespace HamyarGhasst.Infrastructure.Security;

public static class IpAllowlistEvaluator
{
    public static bool IsAllowed(string? allowedIpCidrs, IPAddress? remoteIp)
    {
        if (string.IsNullOrWhiteSpace(allowedIpCidrs))
            return true;

        if (remoteIp is null)
            return false;

        var normalizedRemote = remoteIp.IsIPv4MappedToIPv6 ? remoteIp.MapToIPv4() : remoteIp;
        var entries = allowedIpCidrs.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (entries.Length == 0)
            return true;

        foreach (var entry in entries)
        {
            if (entry.Contains('/', StringComparison.Ordinal))
            {
                if (IPNetwork.TryParse(entry, out var network) && network.Contains(normalizedRemote))
                    return true;
            }
            else if (IPAddress.TryParse(entry, out var singleIp))
            {
                var normalizedEntry = singleIp.IsIPv4MappedToIPv6 ? singleIp.MapToIPv4() : singleIp;
                if (normalizedEntry.Equals(normalizedRemote))
                    return true;
            }
        }

        return false;
    }
}
