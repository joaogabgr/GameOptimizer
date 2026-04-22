using System.Diagnostics.Eventing.Reader;
using System.Runtime.Versioning;
using System.Xml;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Infrastructure.Telemetry;

/// <summary>
/// Lê o log ETW <c>Microsoft-Windows-Diagnostics-Performance/Operational</c>
/// via <see cref="EventLogReader"/> filtrando por Event ID 100. Extrai os
/// campos <c>BootTime</c>, <c>MainPathBootTime</c> e <c>BootPostBootTime</c>
/// do <c>EventData</c> XML.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class EtwBootMetricsReader : IBootMetricsReader
{
    private const string LogName = "Microsoft-Windows-Diagnostics-Performance/Operational";

    private readonly ILogger<EtwBootMetricsReader> _logger;

    public EtwBootMetricsReader(ILogger<EtwBootMetricsReader> logger) => _logger = logger;

    public Task<IReadOnlyList<BootMetrics>> GetLastBootsAsync(int limit = 10, CancellationToken ct = default)
    {
        var query = new EventLogQuery(LogName, PathType.LogName, "*[System/EventID=100]")
        {
            ReverseDirection = true,
        };

        var list = new List<BootMetrics>(limit);
        try
        {
            using var reader = new EventLogReader(query);
            EventRecord? record;
            while (list.Count < limit && (record = reader.ReadEvent()) is not null)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var parsed = Parse(record);
                    if (parsed is not null)
                    {
                        list.Add(parsed);
                    }
                }
                finally
                {
                    record.Dispose();
                }
            }
        }
        catch (EventLogNotFoundException)
        {
            _logger.LogWarning("Log ETW {LogName} não existe neste SO", LogName);
        }
        catch (UnauthorizedAccessException)
        {
            _logger.LogWarning("Permissões insuficientes para ler {LogName} — precisa de BUILTIN\\Event Log Readers", LogName);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogWarning(ex, "Falha ao ler boot metrics");
        }
        return Task.FromResult<IReadOnlyList<BootMetrics>>(list);
    }

    /// <summary>
    /// Extrai os campos numéricos nomeados do XML de <see cref="EventRecord"/>.
    /// Retorna null se campos obrigatórios estão ausentes.
    /// </summary>
    internal static BootMetrics? Parse(EventRecord record)
    {
        var xml = new XmlDocument();
        xml.LoadXml(record.ToXml());

        long? boot = null, main = null, post = null;
        var dataNodes = xml.GetElementsByTagName("Data");
        foreach (XmlNode node in dataNodes)
        {
            var name = node.Attributes?["Name"]?.Value;
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }
            if (!long.TryParse(node.InnerText, out var value))
            {
                continue;
            }
            switch (name)
            {
                case "BootTime": boot = value; break;
                case "MainPathBootTime": main = value; break;
                case "BootPostBootTime": post = value; break;
            }
        }

        if (boot is null || main is null || post is null)
        {
            return null;
        }

        return new BootMetrics(
            record.TimeCreated ?? DateTimeOffset.UtcNow.DateTime,
            TotalBoot: TimeSpan.FromMilliseconds(boot.Value),
            MainPath: TimeSpan.FromMilliseconds(main.Value),
            PostBootIdle: TimeSpan.FromMilliseconds(post.Value));
    }
}
