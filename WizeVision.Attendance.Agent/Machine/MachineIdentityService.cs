using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace WizeVision.Attendance.Agent.Machine;

/// <summary>
/// Provides stable machine identity for backend attendance tracking.
/// Priority:
/// 1. Best active physical MAC address
/// 2. Windows machine name fallback
/// 
/// We hash the raw value so we do not send raw MAC address directly.
/// </summary>
public sealed class MachineIdentityService : IMachineIdentityService
{
    private readonly ILogger<MachineIdentityService> _logger;
    private readonly Lazy<string> _machineIdentifier;

    public MachineIdentityService(
        ILogger<MachineIdentityService> logger)
    {
        _logger = logger;
        _machineIdentifier = new Lazy<string>(BuildMachineIdentifier);
    }

    public string MachineIdentifier => _machineIdentifier.Value;

    public string MachineName => Environment.MachineName;

    public string AppVersion =>
        Assembly.GetExecutingAssembly()
            .GetName()
            .Version?
            .ToString() ?? "1.0.0";

    private string BuildMachineIdentifier()
    {
        var rawIdentity = TryGetBestMacAddress();

        if (string.IsNullOrWhiteSpace(rawIdentity))
        {
            rawIdentity = Environment.MachineName;
            _logger.LogWarning(
                "No active MAC address found. Falling back to machine name for machine identity.");
        }

        var normalized = rawIdentity
            .Trim()
            .ToUpperInvariant();

        var hash = Sha256(normalized);

        var machineId = $"WV-{hash[..16]}";

        _logger.LogInformation(
            "Machine identity generated. MachineName={MachineName}, MachineIdentifier={MachineIdentifier}",
            MachineName,
            machineId);

        return machineId;
    }

    private static string? TryGetBestMacAddress()
    {
        try
        {
            var candidates = NetworkInterface
                .GetAllNetworkInterfaces()
                .Where(nic =>
                    nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(nic => new
                {
                    Nic = nic,
                    Mac = nic.GetPhysicalAddress()?.ToString()
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Mac))
                .OrderByDescending(x => x.Nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(x => x.Nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .ThenBy(x => x.Nic.Name)
                .FirstOrDefault();

            return candidates?.Mac;
        }
        catch
        {
            return null;
        }
    }

    private static string Sha256(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var hashBytes = SHA256.HashData(bytes);

        return Convert.ToHexString(hashBytes);
    }
}