using System.Runtime.Versioning;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.AntiCheat;
using GameOptimizer.Application.Bloatware;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Application.Games;
using GameOptimizer.Application.History;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Application.Telemetry;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Infrastructure.DependencyInjection;
using GameOptimizer.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Spectre.Console;

namespace GameOptimizer.Presentation.Console;

[SupportedOSPlatform("windows")]
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameOptimizer", "logs");
        Directory.CreateDirectory(logDir);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithEnvironmentUserName()
            .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Information)
            .WriteTo.File(
                new CompactJsonFormatter(),
                Path.Combine(logDir, "go-.json"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();

        try
        {
            using var host = Host.CreateDefaultBuilder(args)
                .UseSerilog()
                .ConfigureServices(services => services.AddGameOptimizer())
                .Build();

            await host.Services.GetRequiredService<DatabaseInitializer>()
                .EnsureReadyAsync().ConfigureAwait(false);

            return await DispatchAsync(host.Services, args).ConfigureAwait(false);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.Fatal(ex, "Falha fatal");
            AnsiConsole.WriteException(ex);
            return 2;
        }
        finally
        {
            await Log.CloseAndFlushAsync().ConfigureAwait(false);
        }
    }

    private static async Task<int> DispatchAsync(IServiceProvider sp, string[] args)
    {
        var diagJsonIdx = Array.IndexOf(args, "--diagnose-json");
        if (diagJsonIdx >= 0 && diagJsonIdx + 1 < args.Length)
        {
            return await ExportDiagnoseJsonAsync(sp, args[diagJsonIdx + 1]).ConfigureAwait(false);
        }
        if (args.Length == 0 || args.Contains("--diagnose"))
        {
            return await RunDiagnoseAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--history"))
        {
            return await ShowHistoryAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--rollback-session"))
        {
            return await RollbackSessionAsync(sp, null).ConfigureAwait(false);
        }
        var rsIdx = Array.IndexOf(args, "--rollback-session-id");
        if (rsIdx >= 0 && rsIdx + 1 < args.Length)
        {
            return Guid.TryParse(args[rsIdx + 1], out var g)
                ? await RollbackSessionAsync(sp, g).ConfigureAwait(false)
                : Fail($"SessionId inválido: {args[rsIdx + 1]}");
        }
        if (args.Contains("--list"))
        {
            return await ListRulesAsync(sp).ConfigureAwait(false);
        }
        var applyIdx = Array.IndexOf(args, "--apply");
        if (applyIdx >= 0 && applyIdx + 1 < args.Length)
        {
            return await ApplyAsync(sp, args[applyIdx + 1]).ConfigureAwait(false);
        }
        if (args.Contains("--revert-last"))
        {
            return await RevertAsync(sp, null).ConfigureAwait(false);
        }
        var revertIdx = Array.IndexOf(args, "--revert");
        if (revertIdx >= 0 && revertIdx + 1 < args.Length)
        {
            return await RevertAsync(sp, args[revertIdx + 1]).ConfigureAwait(false);
        }
        if (args.Contains("--anticheat-status"))
        {
            return await AntiCheatStatusAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--list-games"))
        {
            return await ListGamesAsync(sp).ConfigureAwait(false);
        }
        var tweaksIdx = Array.IndexOf(args, "--game-tweaks");
        if (tweaksIdx >= 0 && tweaksIdx + 1 < args.Length)
        {
            return await ShowGameTweaksAsync(sp, args[tweaksIdx + 1]).ConfigureAwait(false);
        }
        var applyGameIdx = Array.IndexOf(args, "--apply-game");
        if (applyGameIdx >= 0 && applyGameIdx + 1 < args.Length)
        {
            return await ApplyGameAsync(sp, args[applyGameIdx + 1]).ConfigureAwait(false);
        }
        var revertGameIdx = Array.IndexOf(args, "--revert-game");
        if (revertGameIdx >= 0 && revertGameIdx + 1 < args.Length)
        {
            return await RevertGameAsync(sp, args[revertGameIdx + 1]).ConfigureAwait(false);
        }
        if (args.Contains("--boot-metrics"))
        {
            return await ShowBootMetricsAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--perf-snapshot"))
        {
            return await ShowPerfSnapshotAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--mtu-scan"))
        {
            return await ShowMtuScanAsync(sp).ConfigureAwait(false);
        }
        if (args.Contains("--list-bloatware"))
        {
            return await ListBloatwareAsync(sp).ConfigureAwait(false);
        }
        var removeBwIdx = Array.IndexOf(args, "--remove-bloatware");
        if (removeBwIdx >= 0 && removeBwIdx + 1 < args.Length)
        {
            return await RemoveBloatwareAsync(sp, args[removeBwIdx + 1]).ConfigureAwait(false);
        }
        PrintUsage();
        return 1;
    }

    // === Sprint 8 — Telemetria & Bloatware ===

    private static async Task<int> ShowBootMetricsAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<GetBootMetricsQuery, IReadOnlyList<BootMetrics>>>();
        var list = await handler.HandleAsync(new GetBootMetricsQuery(10)).ConfigureAwait(false);
        if (list.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Nenhuma métrica de boot disponível.[/]");
            return 0;
        }
        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Quando").AddColumn("Total").AddColumn("MainPath").AddColumn("PostBoot").AddColumn("Análise");
        foreach (var b in list)
        {
            var analise = b.StartupProgramsDominate
                ? "[red]startup pesada[/]"
                : b.IsSlowBoot ? "[yellow]boot lento[/]" : "[green]OK[/]";
            table.AddRow(
                b.BootAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm"),
                $"{b.TotalBoot.TotalSeconds:F1}s",
                $"{b.MainPath.TotalSeconds:F1}s",
                $"{b.PostBootIdle.TotalSeconds:F1}s",
                analise);
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> ShowPerfSnapshotAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<TakePerformanceSnapshotQuery, PerformanceSnapshot>>();
        AnsiConsole.MarkupLine("[grey]Amostrando contadores (~500ms)...[/]");
        var s = await handler.HandleAsync(new TakePerformanceSnapshotQuery()).ConfigureAwait(false);

        var panel = new Panel(
            $"CPU: {BarMarkup(s.CpuPercent, 100, s.CpuBottleneck)} {s.CpuPercent:F1}%\n" +
            $"RAM disponível: {s.AvailableMemoryMB} MB de {s.TotalMemoryMB} MB {(s.MemoryBottleneck ? "[red](crítico)[/]" : "")}\n" +
            $"Disco idle: {s.DiskIdlePercent:F0}% {(s.DiskBottleneck ? "[red](saturado)[/]" : "")}\n" +
            $"Fila do scheduler: {s.ProcessorQueueLength} (max ideal: {s.LogicalThreads * 2}) {(s.SchedulerBottleneck ? "[red](sub)[/]" : "")}")
        {
            Header = new PanelHeader("Performance Snapshot"),
            Border = BoxBorder.Rounded,
        };
        AnsiConsole.Write(panel);

        if (!s.HasAnyBottleneck)
        {
            AnsiConsole.MarkupLine("[green]Sem gargalos detectados no momento.[/]");
        }
        return 0;
    }

    private static string BarMarkup(double value, double max, bool red)
    {
        var pct = Math.Clamp(value / max, 0, 1);
        var filled = (int)(pct * 20);
        var color = red ? "red" : value > 60 ? "yellow" : "green";
        return $"[{color}]{new string('█', filled)}{new string('·', 20 - filled)}[/]";
    }

    private static async Task<int> ShowMtuScanAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<DiscoverMtuQuery, IReadOnlyList<MtuInfo>>>();
        AnsiConsole.MarkupLine("[grey]Descobrindo MTU (pode levar até ~10s)...[/]");
        var list = await handler.HandleAsync(new DiscoverMtuQuery()).ConfigureAwait(false);
        if (list.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Nenhuma interface física ativa.[/]");
            return 0;
        }
        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Interface").AddColumn("MTU atual").AddColumn("MTU ótima").AddColumn("Diagnóstico");
        foreach (var i in list)
        {
            var diag = !i.HasInternet ? "[grey]sem ICMP[/]"
                : i.IsSuboptimal ? "[yellow]subótimo[/]"
                : "[green]OK[/]";
            table.AddRow(i.InterfaceName, i.CurrentMtu.ToString(),
                i.OptimalMtu?.ToString() ?? "-", diag);
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> ListBloatwareAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<ListBloatwareQuery, IReadOnlyList<BloatwarePackage>>>();
        var list = await handler.HandleAsync(new ListBloatwareQuery()).ConfigureAwait(false);
        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Id").AddColumn("Nome").AddColumn("Categoria")
            .AddColumn("Instalado").AddColumn("Provisionado");
        foreach (var p in list)
        {
            table.AddRow(p.Id, p.DisplayName, p.Category,
                p.IsInstalled ? "[yellow]sim[/]" : "não",
                p.IsProvisioned ? "[yellow]sim[/]" : "não");
        }
        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("[grey]Dica: [/][bold]--remove-bloatware <id>[/][grey] para remover.[/]");
        return 0;
    }

    private static async Task<int> RemoveBloatwareAsync(IServiceProvider sp, string id)
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            AnsiConsole.MarkupLine("[red]Requer Administrador.[/]");
            return 3;
        }
        var handler = sp.GetRequiredService<ICommandHandler<RemoveBloatwareCommand, RemoveBloatwareResult>>();
        var result = await handler.HandleAsync(new RemoveBloatwareCommand(id)).ConfigureAwait(false);
        AnsiConsole.MarkupLine(result.Success
            ? $"[green]OK[/] — {id} removido."
            : $"[red]FALHA:[/] {result.ErrorMessage}");
        return result.Success ? 0 : 4;
    }

    private static async Task<int> ListGamesAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<DetectGamesQuery, IReadOnlyList<DetectedGameEntry>>>();
        var games = await handler.HandleAsync(new DetectGamesQuery()).ConfigureAwait(false);

        if (games.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Nenhum jogo suportado detectado.[/]");
            return 0;
        }

        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Id").AddColumn("Jogo").AddColumn("Loja").AddColumn("Install").AddColumn("Editável");

        foreach (var g in games)
        {
            table.AddRow(
                g.ProfileId,
                g.Game.DisplayName,
                g.Game.Vendor.ToString(),
                g.Game.InstallPath ?? "-",
                g.IsReadOnly ? "[red]read-only[/]" : "[green]sim[/]");
        }
        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine("\n[grey]Dica: [/][bold]--game-tweaks <id>[/][grey] para ver recomendações.[/]");
        return 0;
    }

    private static async Task<int> ShowGameTweaksAsync(IServiceProvider sp, string profileId)
    {
        var handler = sp.GetRequiredService<IQueryHandler<GetGameTweaksQuery, GameTweaksResult>>();
        var result = await handler.HandleAsync(new GetGameTweaksQuery(profileId)).ConfigureAwait(false);

        if (!result.Found)
        {
            AnsiConsole.MarkupLine($"[red]FALHA:[/] {result.Error}");
            return 4;
        }

        AnsiConsole.MarkupLine($"[bold]{result.Game!.DisplayName}[/] — {result.Game.Vendor}");
        if (result.Game.InstallPath is not null)
        {
            AnsiConsole.MarkupLine($"[grey]{result.Game.InstallPath}[/]");
        }
        if (result.IsReadOnly)
        {
            AnsiConsole.MarkupLine("[yellow]Read-only: aplicação automática bloqueada por anticheat. Ajustar manualmente.[/]");
        }

        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Setting").AddColumn("Atual").AddColumn("Recomendado").AddColumn("Motivo");
        foreach (var t in result.Tweaks)
        {
            var atualMarkup = t.IsAlreadyOptimal ? $"[green]{t.CurrentValue}[/]" : (t.CurrentValue ?? "[grey]ausente[/]");
            table.AddRow(t.Key, atualMarkup, t.RecommendedValue, t.Rationale);
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> ApplyGameAsync(IServiceProvider sp, string profileId)
    {
        var handler = sp.GetRequiredService<ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult>>();
        var result = await handler.HandleAsync(new ApplyGameTweaksCommand(profileId)).ConfigureAwait(false);
        if (result.Success)
        {
            AnsiConsole.MarkupLine($"[green]OK[/] — tweaks aplicados em [bold]{result.ProfileId}[/].");
            return 0;
        }
        AnsiConsole.MarkupLine($"[red]FALHA:[/] {result.ErrorMessage}");
        return 4;
    }

    private static async Task<int> RevertGameAsync(IServiceProvider sp, string profileId)
    {
        var handler = sp.GetRequiredService<ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult>>();
        var result = await handler.HandleAsync(new RevertGameTweaksCommand(profileId)).ConfigureAwait(false);
        if (result.Success)
        {
            AnsiConsole.MarkupLine($"[green]OK[/] — [bold]{result.ProfileId}[/] revertido.");
            return 0;
        }
        AnsiConsole.MarkupLine($"[red]FALHA:[/] {result.ErrorMessage}");
        return 5;
    }

    private static void PrintUsage()
    {
        AnsiConsole.MarkupLine("[bold]GameOptimizer[/] — uso:");
        AnsiConsole.MarkupLine("  [yellow]--diagnose[/]              Diagnostica o sistema (read-only, sem admin)");
        AnsiConsole.MarkupLine("  [yellow]--list[/]                  Lista regras disponíveis");
        AnsiConsole.MarkupLine("  [yellow]--apply <ruleId>[/]        Aplica a regra (requer admin)");
        AnsiConsole.MarkupLine("  [yellow]--revert <ruleId>[/]       Reverte a última aplicação daquela regra");
        AnsiConsole.MarkupLine("  [yellow]--revert-last[/]           Reverte a última aplicação (qualquer regra)");
        AnsiConsole.MarkupLine("  [yellow]--list-games[/]            Lista jogos suportados detectados");
        AnsiConsole.MarkupLine("  [yellow]--game-tweaks <id>[/]      Mostra tweaks recomendados do jogo");
        AnsiConsole.MarkupLine("  [yellow]--apply-game <id>[/]       Aplica tweaks no jogo (escreve config files)");
        AnsiConsole.MarkupLine("  [yellow]--revert-game <id>[/]      Reverte última aplicação no jogo");
        AnsiConsole.MarkupLine("  [yellow]--anticheat-status[/]      Lista anticheats ativos com evidências");
        AnsiConsole.MarkupLine("  [yellow]--history[/]               Últimas execuções registradas");
        AnsiConsole.MarkupLine("  [yellow]--rollback-session[/]      Reverte TODAS as regras da última sessão");
        AnsiConsole.MarkupLine("  [yellow]--rollback-session-id <g>[/] Reverte sessão específica (GUID)");
        AnsiConsole.MarkupLine("  [yellow]--diagnose-json <path>[/]  Exporta diagnóstico para JSON");
        AnsiConsole.MarkupLine("  [yellow]--boot-metrics[/]          Últimas 10 inicializações (ETW)");
        AnsiConsole.MarkupLine("  [yellow]--perf-snapshot[/]         CPU/RAM/Disk/Queue em tempo real");
        AnsiConsole.MarkupLine("  [yellow]--mtu-scan[/]              Descobre MTU ótima por interface");
        AnsiConsole.MarkupLine("  [yellow]--list-bloatware[/]        Lista pacotes UWP candidatos");
        AnsiConsole.MarkupLine("  [yellow]--remove-bloatware <id>[/] Remove pacote UWP (requer admin)");
    }

    private static int Fail(string msg)
    {
        AnsiConsole.MarkupLine($"[red]{msg}[/]");
        return 1;
    }

    private static async Task<int> ShowHistoryAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<ListHistoryQuery, IReadOnlyList<RuleExecution>>>();
        var list = await handler.HandleAsync(new ListHistoryQuery(50)).ConfigureAwait(false);

        if (list.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]Histórico vazio.[/]");
            return 0;
        }

        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Quando").AddColumn("Regra").AddColumn("Status").AddColumn("Revert?");
        foreach (var e in list)
        {
            var statusMarkup = e.Success ? "[green]OK[/]" : "[red]FALHA[/]";
            table.AddRow(
                e.ExecutedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss"),
                e.RuleId,
                statusMarkup,
                e.WasRevert ? "sim" : "não");
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> RollbackSessionAsync(IServiceProvider sp, Guid? sessionId)
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            AnsiConsole.MarkupLine("[red]Requer Administrador.[/]");
            return 3;
        }
        var handler = sp.GetRequiredService<ICommandHandler<RollbackSessionCommand, RollbackSessionResult>>();
        var result = await handler.HandleAsync(new RollbackSessionCommand(sessionId)).ConfigureAwait(false);

        if (result.Success)
        {
            AnsiConsole.MarkupLine($"[green]OK[/] — {result.RevertedCount} regra(s) revertidas da sessão [bold]{result.SessionId}[/].");
            return 0;
        }
        AnsiConsole.MarkupLine($"[red]FALHA parcial/total:[/] {result.ErrorMessage}");
        AnsiConsole.MarkupLine($"[grey]Revertidas com sucesso: {result.RevertedCount}[/]");
        foreach (var f in result.Failures)
        {
            AnsiConsole.MarkupLine($"  [red]·[/] {f}");
        }
        return 5;
    }

    private static async Task<int> ExportDiagnoseJsonAsync(IServiceProvider sp, string path)
    {
        var handler = sp.GetRequiredService<IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport>>();
        var report = await handler.HandleAsync(new RunFullDiagnosticQuery()).ConfigureAwait(false);
        await DiagnosticJsonExporter.WriteAsync(report, path).ConfigureAwait(false);
        AnsiConsole.MarkupLine($"[green]OK[/] — diagnóstico exportado para [bold]{path}[/]");
        return 0;
    }

    private static async Task<int> AntiCheatStatusAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<CheckAntiCheatStatusQuery, IReadOnlyList<AntiCheatDetection>>>();
        var detections = await handler.HandleAsync(new CheckAntiCheatStatusQuery()).ConfigureAwait(false);

        if (detections.Count == 0)
        {
            AnsiConsole.MarkupLine("[green]Nenhum anticheat ativo detectado.[/] Todas as regras elegíveis podem ser aplicadas.");
            return 0;
        }

        AnsiConsole.MarkupLine($"[yellow]{detections.Count} anticheat(s) ativo(s).[/] Regras incompatíveis serão bloqueadas.");
        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Anticheat").AddColumn("Kernel?").AddColumn("Processos").AddColumn("Drivers").AddColumn("Observações");
        foreach (var d in detections)
        {
            table.AddRow(
                d.DisplayName,
                d.KernelLevel ? "[red]sim[/]" : "não",
                d.MatchedProcesses.Count == 0 ? "-" : string.Join(", ", d.MatchedProcesses),
                d.MatchedDrivers.Count == 0 ? "-" : string.Join(", ", d.MatchedDrivers),
                d.Notes);
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> RunDiagnoseAsync(IServiceProvider sp)
    {
        var handler = sp.GetRequiredService<IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport>>();

        AnsiConsole.MarkupLine("[bold green]GameOptimizer — Diagnóstico[/]");
        AnsiConsole.WriteLine();

        DiagnosticReport report = null!;
        await AnsiConsole.Status()
            .StartAsync("Coletando dados do sistema...",
                async _ => report = await handler.HandleAsync(new RunFullDiagnosticQuery()).ConfigureAwait(false))
            .ConfigureAwait(false);

        RenderHardware(report);
        RenderFindings(report);
        return 0;
    }

    private static async Task<int> ListRulesAsync(IServiceProvider sp)
    {
        var rules = await sp.GetRequiredService<IRuleRepository>().GetAllAsync().ConfigureAwait(false);
        var table = new Table().Border(TableBorder.Rounded)
            .AddColumn("Id").AddColumn("Nome").AddColumn("Categoria").AddColumn("Impacto").AddColumn("Risco");
        foreach (var r in rules.OrderByDescending(r => r.Impact))
        {
            table.AddRow(r.Id, r.Name, r.Category.ToString(), r.Impact.ToString(), r.Risk.ToString());
        }
        AnsiConsole.Write(table);
        return 0;
    }

    private static async Task<int> ApplyAsync(IServiceProvider sp, string ruleId)
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            AnsiConsole.MarkupLine("[red]Esta operação requer privilégios de Administrador.[/]");
            AnsiConsole.MarkupLine("Reabra o terminal como Administrador e tente novamente.");
            return 3;
        }

        AnsiConsole.MarkupLine($"[yellow]Aplicando[/] [bold]{ruleId}[/]...");
        var handler = sp.GetRequiredService<ICommandHandler<ApplyRuleCommand, ApplyRuleResult>>();
        var result = await handler.HandleAsync(new ApplyRuleCommand(ruleId)).ConfigureAwait(false);

        if (result.Success)
        {
            AnsiConsole.MarkupLine($"[green]OK[/] — regra aplicada.");
            if (result.RestorePointSequence is not null)
            {
                AnsiConsole.MarkupLine($"[grey]Ponto de restauração: {result.RestorePointSequence}[/]");
            }
            return 0;
        }

        AnsiConsole.MarkupLine($"[red]FALHA:[/] {result.ErrorMessage}");
        return 4;
    }

    private static async Task<int> RevertAsync(IServiceProvider sp, string? ruleId)
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            AnsiConsole.MarkupLine("[red]Esta operação requer Administrador.[/]");
            return 3;
        }

        var handler = sp.GetRequiredService<ICommandHandler<RevertRuleCommand, RevertRuleResult>>();
        var result = await handler.HandleAsync(new RevertRuleCommand(ruleId)).ConfigureAwait(false);

        if (result.Success)
        {
            AnsiConsole.MarkupLine($"[green]OK[/] — regra [bold]{result.RuleId}[/] revertida.");
            return 0;
        }

        AnsiConsole.MarkupLine($"[red]FALHA:[/] {result.ErrorMessage}");
        return 5;
    }

    private static void RenderHardware(DiagnosticReport report)
    {
        var hw = report.Hardware;
        var panel = new Panel(
            $"[bold]CPU:[/] {hw.Cpu.Name} ({hw.Cpu.PhysicalCores}c/{hw.Cpu.LogicalCores}t @ {hw.Cpu.MaxClockMhz} MHz)\n" +
            $"[bold]GPU:[/] {hw.Gpu.Name} ({hw.Gpu.Vendor}) driver {hw.Gpu.DriverVersion}\n" +
            $"[bold]RAM:[/] {hw.Memory.TotalBytes / 1_073_741_824.0:F1} GB @ {hw.Memory.ConfiguredSpeedMhz} MHz (suporta {hw.Memory.MaxSpeedMhz}) — {hw.Memory.ModuleCount} módulos\n" +
            $"[bold]Disk:[/] {hw.PrimaryStorage.Model} ({(hw.PrimaryStorage.IsSolidState ? "SSD" : "HDD")})\n" +
            $"[bold]MB:[/] {hw.Motherboard.Manufacturer} {hw.Motherboard.Product} — BIOS {hw.Motherboard.BiosVersion}\n" +
            $"[bold]OS:[/] {hw.Windows.Caption} build {hw.Windows.BuildNumber}\n" +
            $"[bold]Anticheats ativos:[/] {(report.RunningAntiCheats.Count == 0 ? "nenhum" : string.Join(", ", report.RunningAntiCheats))}")
        {
            Header = new PanelHeader("Sistema"),
            Border = BoxBorder.Rounded,
        };
        AnsiConsole.Write(panel);
        AnsiConsole.WriteLine();
    }

    private static void RenderFindings(DiagnosticReport report)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Id").AddColumn("Regra").AddColumn("Estado")
            .AddColumn("Atual").AddColumn("Desejado")
            .AddColumn("Impacto").AddColumn("Risco");

        foreach (var f in report.Findings.OrderByDescending(f => f.Rule.Impact))
        {
            var stateMarkup = f.State switch
            {
                DetectionState.Recommended => "[yellow]Recomendado[/]",
                DetectionState.Optimal => "[green]OK[/]",
                DetectionState.BlockedByAntiCheat => "[red]Bloqueado[/]",
                DetectionState.NotApplicable => "[grey]N/A[/]",
                _ => "[grey]?[/]",
            };
            table.AddRow(
                f.Rule.Id,
                f.Rule.Name,
                stateMarkup,
                f.CurrentValue ?? "-",
                f.DesiredValue ?? "-",
                f.Rule.Impact.ToString(),
                f.Rule.Risk.ToString());
        }

        AnsiConsole.Write(table);
        var recommended = report.Recommendations().Count();
        AnsiConsole.MarkupLine($"\n[bold]{recommended}[/] otimizações recomendadas.");
        AnsiConsole.MarkupLine("[grey]Dica: rode com [/][bold]--apply <id>[/][grey] como administrador para aplicar.[/]");
    }
}
