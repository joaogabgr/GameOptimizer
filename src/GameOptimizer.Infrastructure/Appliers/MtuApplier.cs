using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Descobre MTU ótima via <see cref="IMtuDiscovery"/> e aplica em cada interface
/// física ativa com <c>netsh interface ipv4 set subinterface</c>.
///
/// <para><b>Segurança:</b> antes de aplicar, testa conectividade (ping gateway
/// + 1.1.1.1). Após aplicar, repete. Se a conectividade que funcionava antes
/// do apply passa a falhar, <b>rollback automático</b> para os valores do
/// snapshot — falha a operação com erro claro, em vez de deixar o usuário
/// sem internet.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class MtuApplier : IRuleApplier
{
    public string RuleId => "mtu_optimization";

    private static readonly TimeSpan PingTimeout = TimeSpan.FromSeconds(2);
    private const string ExternalProbeHost = "1.1.1.1";

    private readonly IMtuDiscovery _discovery;
    private readonly IProcessRunner _runner;

    public MtuApplier(IMtuDiscovery discovery, IProcessRunner runner)
    {
        _discovery = discovery;
        _runner = runner;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snap = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ni in EnumeratePhysical())
        {
            var mtu = ni.GetIPProperties().GetIPv4Properties()?.Mtu ?? 1500;
            snap[ni.Name] = mtu;
        }
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        // Baseline de conectividade ANTES de mexer
        var preOk = await HasExternalConnectivityAsync(ct).ConfigureAwait(false);

        // Snapshot ad-hoc — usado pro rollback caso perca conexão
        var preSnapshot = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ni in EnumeratePhysical())
        {
            preSnapshot[ni.Name] = ni.GetIPProperties().GetIPv4Properties()?.Mtu ?? 1500;
        }

        var results = await _discovery.DiscoverAsync(ct).ConfigureAwait(false);
        var optimal = results.FirstOrDefault()?.OptimalMtu;
        if (optimal is null)
        {
            throw new InvalidOperationException(
                "Nenhuma MTU ótima descoberta (sem conectividade ICMP no momento).");
        }

        foreach (var info in results)
        {
            await SetMtuAsync(info.InterfaceName, optimal.Value, ct).ConfigureAwait(false);
        }

        // Valida que a conectividade sobreviveu à mudança
        if (preOk)
        {
            // Dá ~1s pro stack reconfigurar
            try { await Task.Delay(1000, ct).ConfigureAwait(false); }
            catch (TaskCanceledException) { throw; }

            var postOk = await HasExternalConnectivityAsync(ct).ConfigureAwait(false);
            if (!postOk)
            {
                // Rollback imediato
                foreach (var (name, mtu) in preSnapshot)
                {
                    await SetMtuAsync(name, mtu, ct).ConfigureAwait(false);
                }
                throw new InvalidOperationException(
                    $"MTU {optimal.Value} derrubou a conectividade externa — valores originais restaurados.");
            }
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<Dictionary<string, int>>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var (name, mtu) in snap)
        {
            await SetMtuAsync(name, mtu, ct).ConfigureAwait(false);
        }
    }

    private async Task SetMtuAsync(string interfaceName, int mtu, CancellationToken ct)
    {
        var args = new[]
        {
            "interface", "ipv4", "set", "subinterface",
            $"\"{interfaceName}\"", $"mtu={mtu}", "store=persistent",
        };
        await _runner.RunAsync("netsh", args, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Ping rápido (2s) pro 1.1.1.1. True se responder — é o sinal pra
    /// comparar antes/depois do apply.
    /// </summary>
    private static async Task<bool> HasExternalConnectivityAsync(CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(ExternalProbeHost, (int)PingTimeout.TotalMilliseconds)
                .ConfigureAwait(false);
            return reply.Status == IPStatus.Success;
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            return false;
        }
    }

    private static IEnumerable<NetworkInterface> EnumeratePhysical() =>
        NetworkInterface.GetAllNetworkInterfaces().Where(ni =>
            ni.OperationalStatus == OperationalStatus.Up &&
            (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
             ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
             ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet));
}
