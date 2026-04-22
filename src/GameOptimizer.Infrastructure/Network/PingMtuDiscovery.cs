using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Infrastructure.Network;

/// <summary>
/// Descobre MTU via classe <see cref="Ping"/> com <see cref="PingOptions.DontFragment"/>.
/// Usa busca binária em [1280, 1472] para minimizar pings (log₂ = 7 tentativas máx).
///
/// <para>Fórmula: MTU = payload + 28 bytes (20 IP + 8 ICMP).</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PingMtuDiscovery : IMtuDiscovery
{
    private const string TargetHost = "8.8.8.8";
    private const int MinPayload = 1280 - 28; // 1252
    private const int MaxPayload = 1472;       // 1500 MTU - 28 bytes
    private const int PingTimeoutMs = 800;

    private readonly ILogger<PingMtuDiscovery> _logger;

    public PingMtuDiscovery(ILogger<PingMtuDiscovery> logger) => _logger = logger;

    public async Task<IReadOnlyList<MtuInfo>> DiscoverAsync(CancellationToken ct = default)
    {
        var results = new List<MtuInfo>();
        var interfaces = NetworkInterface
            .GetAllNetworkInterfaces()
            .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                         (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                          ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                          ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet))
            .ToList();

        if (interfaces.Count == 0)
        {
            return results;
        }

        // Descoberta global — a MTU é ditada pelo ISP, não pela interface local.
        // Fazemos 1 descoberta e aplicamos a todas as interfaces ativas.
        var optimalPayload = await BinarySearchPayloadAsync(ct).ConfigureAwait(false);
        var optimalMtu = optimalPayload.HasValue ? (int?)(optimalPayload.Value + 28) : null;

        foreach (var ni in interfaces)
        {
            var currentMtu = ni.GetIPProperties().GetIPv4Properties()?.Mtu ?? 0;
            results.Add(new MtuInfo(
                InterfaceName: ni.Name,
                CurrentMtu: currentMtu,
                OptimalMtu: optimalMtu,
                HasInternet: optimalMtu.HasValue));
        }
        return results;
    }

    /// <summary>
    /// Busca binária: retorna o maior payload ICMP que passa com DF=1.
    /// </summary>
    internal async Task<int?> BinarySearchPayloadAsync(CancellationToken ct)
    {
        using var ping = new Ping();
        var options = new PingOptions(64, dontFragment: true);

        // Sonda inicial: MaxPayload passa? Se sim, MTU do link é 1500.
        if (await TryPingAsync(ping, MaxPayload, options, ct).ConfigureAwait(false))
        {
            return MaxPayload;
        }

        // Checa se há conectividade básica antes de iterar.
        if (!await TryPingAsync(ping, MinPayload, options, ct).ConfigureAwait(false))
        {
            _logger.LogInformation("Nenhuma resposta ICMP — conectividade indisponível ou ICMP bloqueado");
            return null;
        }

        var lo = MinPayload;
        var hi = MaxPayload;
        var best = MinPayload;
        while (lo <= hi)
        {
            ct.ThrowIfCancellationRequested();
            var mid = (lo + hi) / 2;
            if (await TryPingAsync(ping, mid, options, ct).ConfigureAwait(false))
            {
                best = mid;
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
        return best;
    }

    private static async Task<bool> TryPingAsync(Ping ping, int payloadSize, PingOptions options, CancellationToken ct)
    {
        try
        {
            var buffer = new byte[payloadSize];
            var reply = await ping.SendPingAsync(TargetHost, PingTimeoutMs, buffer, options)
                .WaitAsync(ct).ConfigureAwait(false);
            return reply.Status == IPStatus.Success;
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            return false;
        }
    }
}
