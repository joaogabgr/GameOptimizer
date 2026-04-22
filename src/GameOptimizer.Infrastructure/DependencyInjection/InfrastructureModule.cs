using System.Runtime.Versioning;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.AntiCheat;
using GameOptimizer.Application.Bloatware;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Application.Drivers;
using GameOptimizer.Application.Games;
using GameOptimizer.Application.History;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Application.Telemetry;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.AntiCheat;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Bloatware;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Infrastructure.Detectors;
using GameOptimizer.Infrastructure.Drivers;
using GameOptimizer.Infrastructure.Games;
using GameOptimizer.Infrastructure.Games.Profiles;
using GameOptimizer.Infrastructure.Hardware;
using GameOptimizer.Infrastructure.Network;
using GameOptimizer.Infrastructure.Persistence;
using GameOptimizer.Infrastructure.Registry;
using GameOptimizer.Infrastructure.Telemetry;
using Microsoft.EntityFrameworkCore;
using GameOptimizer.Infrastructure.Rules;
using GameOptimizer.Infrastructure.SystemRestore;
using Microsoft.Extensions.DependencyInjection;

namespace GameOptimizer.Infrastructure.DependencyInjection;

[SupportedOSPlatform("windows")]
public static class InfrastructureModule
{
    public static IServiceCollection AddGameOptimizer(this IServiceCollection services)
    {
        services.AddSingleton<IRegistryReader, WindowsRegistryReader>();
        services.AddSingleton<IRegistryWriter, WindowsRegistryWriter>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();

        services.AddSingleton<IHardwareInspector, WmiHardwareInspector>();

        // Anti-cheat (Sprint 5): detector abrangente com signatures em JSON + drivers kernel.
        services.AddSingleton<IAntiCheatSignatureProvider, EmbeddedAntiCheatSignatureProvider>();
        services.AddSingleton<ISystemDriverEnumerator, WmiSystemDriverEnumerator>();
        services.AddSingleton<ComprehensiveAntiCheatDetector>();
        services.AddSingleton<IAntiCheatDetector>(sp => sp.GetRequiredService<ComprehensiveAntiCheatDetector>());
        services.AddSingleton<IAntiCheatDetailedDetector>(sp => sp.GetRequiredService<ComprehensiveAntiCheatDetector>());

        services.AddSingleton<IRuleRepository, InMemoryRuleRepository>();

        // Persistência (Sprint 6): EF Core + SQLite substitui o JSON legado.
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameOptimizer", "data.db");
        var dbDir = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrEmpty(dbDir))
        {
            Directory.CreateDirectory(dbDir);
        }
        services.AddDbContextFactory<GameOptimizerDbContext>(opts =>
            opts.UseSqlite($"Data Source={dbPath}"));
        services.AddSingleton<SessionContext>();
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<IRuleExecutionRepository>(sp =>
            new EfRuleExecutionRepository(
                sp.GetRequiredService<IDbContextFactory<GameOptimizerDbContext>>(),
                sp.GetRequiredService<SessionContext>()));

        // Detectors (Sprint 1)
        services.AddSingleton<IRuleDetector, GameDvrDetector>();
        services.AddSingleton<IRuleDetector, HagsDetector>();
        services.AddSingleton<IRuleDetector, VbsDetector>();
        services.AddSingleton<IRuleDetector, BloatServicesDetector>();
        services.AddSingleton<IRuleDetector, NagleDetector>();
        services.AddSingleton<IRuleDetector, PowerPlanDetector>();
        services.AddSingleton<IRuleDetector, StartupProgramsDetector>();
        services.AddSingleton<IRuleDetector, XmpDetector>();

        // Detectors (Sprint 3)
        services.AddSingleton<IRuleDetector, HypervisorLaunchDetector>();
        services.AddSingleton<IRuleDetector, NicAdvancedDetector>();
        services.AddSingleton<IRuleDetector, GpuDriverAdvisor>();

        // Detectors (Sprint 8 catch-up) — TCP global + MTU + TRIM
        services.AddSingleton<INetshTcpGlobalProbe, NetshTcpGlobalProbe>();
        services.AddSingleton<IRuleDetector, TcpRscDetector>();
        services.AddSingleton<IRuleDetector, TcpTimestampsDetector>();
        services.AddSingleton<IRuleDetector, TcpInitialRtoDetector>();
        services.AddSingleton<IRuleDetector, MtuDetector>();
        services.AddSingleton<IRuleDetector, SsdTrimDetector>();

        // Detectors (Sprint 9 NFreg catch-up)
        services.AddSingleton<IRuleDetector, AppsBackgroundDetector>();
        services.AddSingleton<IRuleDetector, WinUpdateP2pDetector>();
        services.AddSingleton<IRuleDetector, GameModeDetector>();
        services.AddSingleton<IRuleDetector, XboxGameBarDetector>();
        services.AddSingleton<IRuleDetector, GpuPreferencePerGameDetector>();
        services.AddSingleton<IRuleDetector, FullscreenExclusiveModeDetector>();
        services.AddSingleton<IRuleDetector, DirectXShaderCacheDetector>();
        services.AddSingleton<IRuleDetector, BcdeditDynamicTickDetector>();

        // Appliers (Sprint 2)
        services.AddSingleton<IRuleApplier, GameDvrApplier>();
        services.AddSingleton<IRuleApplier, NagleApplier>();
        services.AddSingleton<IRuleApplier, HagsApplier>();
        services.AddSingleton<IRuleApplier, VbsApplier>();
        services.AddSingleton<IRuleApplier, BloatServicesApplier>();
        services.AddSingleton<IRuleApplier, PowerPlanApplier>();
        // cleanup_startup agora é um applier real (whitelist embarcada).
        services.AddSingleton<IRuleApplier, StartupCleanupApplier>();
        // detect_xmp_disabled e gpu_panel_advisory permanecem informational — BIOS/painel proprietário não são scriptáveis.
        services.AddSingleton<IRuleApplier>(_ => new ReadOnlyAlertApplier("detect_xmp_disabled"));
        services.AddSingleton<IRuleApplier>(_ => new ReadOnlyAlertApplier("gpu_panel_advisory"));

        // Appliers (Sprint 3)
        services.AddSingleton<IRuleApplier, BcdeditHypervisorApplier>();
        services.AddSingleton<IRuleApplier, NicAdvancedApplier>();

        // Appliers (Sprint 8) — TCP tuning paramétrico + MTU + TRIM
        services.AddSingleton<IRuleApplier>(sp => new NetshTcpGlobalApplier(
            "tcp_disable_rsc", "rsc", "disabled", sp.GetRequiredService<IProcessRunner>()));
        services.AddSingleton<IRuleApplier>(sp => new NetshTcpGlobalApplier(
            "tcp_disable_timestamps", "timestamps", "disabled", sp.GetRequiredService<IProcessRunner>()));
        services.AddSingleton<IRuleApplier>(sp => new NetshTcpGlobalApplier(
            "tcp_fast_rto", "initialRto", "300", sp.GetRequiredService<IProcessRunner>()));
        services.AddSingleton<IRuleApplier, MtuApplier>();
        services.AddSingleton<IRuleApplier, SsdTrimApplier>();

        // Appliers (Sprint 9 NFreg catch-up)
        services.AddSingleton<IRuleApplier, AppsBackgroundApplier>();
        services.AddSingleton<IRuleApplier, WinUpdateP2pOffApplier>();
        services.AddSingleton<IRuleApplier, GameModeOnApplier>();
        services.AddSingleton<IRuleApplier, XboxGameBarOffApplier>();
        services.AddSingleton<IRuleApplier, GpuPreferencePerGameApplier>();
        services.AddSingleton<IRuleApplier, FullscreenExclusiveModeApplier>();
        services.AddSingleton<IRuleApplier, DirectXShaderCacheClearApplier>();
        services.AddSingleton<IRuleApplier, BcdeditDynamicTickApplier>();

        // Telemetria (Sprint 8)
        services.AddSingleton<IBootMetricsReader, EtwBootMetricsReader>();
        services.AddSingleton<IPerformanceSampler, PerfCounterSampler>();
        services.AddSingleton<IMtuDiscovery, PingMtuDiscovery>();

        // Bloatware (Sprint 8)
        services.AddSingleton<IBloatwareScanner, PowerShellBloatwareScanner>();

        // Drivers (Sprint A)
        services.AddSingleton<IDriverEnumerator, WmiDriverEnumerator>();
        services.AddSingleton<IDriverBackupService, PnpUtilBackupService>();

        // Drivers (Sprint B)
        services.AddSingleton<IDriverUpdateSource, WindowsUpdateDriverSource>();
        services.AddSingleton<IDriverInstaller, WindowsUpdateDriverInstaller>();

        // System Restore
        services.AddSingleton<ISystemRestoreService, WmiSystemRestoreService>();

        // Game profiles (Sprint 4)
        services.AddSingleton<SteamLibraryLocator>();
        services.AddSingleton<IGameProfile, Cs2GameProfile>();
        services.AddSingleton<IGameProfile, FortniteGameProfile>();
        services.AddSingleton<IGameProfile, ApexGameProfile>();
        services.AddSingleton<IGameProfile, ValorantGameProfile>();

        // Handlers
        services.AddScoped<IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport>, RunFullDiagnosticQueryHandler>();
        services.AddScoped<ICommandHandler<ApplyRuleCommand, ApplyRuleResult>, ApplyRuleCommandHandler>();
        services.AddScoped<ICommandHandler<RevertRuleCommand, RevertRuleResult>, RevertRuleCommandHandler>();
        services.AddScoped<IQueryHandler<DetectGamesQuery, IReadOnlyList<DetectedGameEntry>>, DetectGamesQueryHandler>();
        services.AddScoped<IQueryHandler<GetGameTweaksQuery, GameTweaksResult>, GetGameTweaksQueryHandler>();
        services.AddScoped<ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult>, ApplyGameTweaksCommandHandler>();
        services.AddScoped<ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult>, RevertGameTweaksCommandHandler>();
        services.AddScoped<IQueryHandler<CheckAntiCheatStatusQuery, IReadOnlyList<AntiCheatDetection>>, CheckAntiCheatStatusQueryHandler>();
        services.AddScoped<IQueryHandler<ListHistoryQuery, IReadOnlyList<RuleExecution>>, ListHistoryQueryHandler>();
        services.AddScoped<ICommandHandler<RollbackSessionCommand, RollbackSessionResult>, RollbackSessionCommandHandler>();

        // Sprint 8 — Telemetria + Bloatware
        services.AddScoped<IQueryHandler<GetBootMetricsQuery, IReadOnlyList<BootMetrics>>, GetBootMetricsQueryHandler>();
        services.AddScoped<IQueryHandler<TakePerformanceSnapshotQuery, PerformanceSnapshot>, TakePerformanceSnapshotQueryHandler>();
        services.AddScoped<IQueryHandler<DiscoverMtuQuery, IReadOnlyList<MtuInfo>>, DiscoverMtuQueryHandler>();
        services.AddScoped<IQueryHandler<ListBloatwareQuery, IReadOnlyList<BloatwarePackage>>, ListBloatwareQueryHandler>();
        services.AddScoped<ICommandHandler<RemoveBloatwareCommand, RemoveBloatwareResult>, RemoveBloatwareCommandHandler>();
        services.AddScoped<ICommandHandler<ApplyAllRecommendedCommand, ApplyAllRecommendedResult>, ApplyAllRecommendedCommandHandler>();
        services.AddScoped<IQueryHandler<ListInformationalRulesQuery, IReadOnlySet<string>>, ListInformationalRulesQueryHandler>();

        // Drivers (Sprint A)
        services.AddScoped<IQueryHandler<ScanDriversQuery, IReadOnlyList<InstalledDriver>>, ScanDriversQueryHandler>();
        services.AddScoped<ICommandHandler<BackupAllDriversCommand, DriverBackupResult>, BackupAllDriversCommandHandler>();

        // Drivers (Sprint B)
        services.AddScoped<IQueryHandler<CheckDriverUpdatesQuery, DriverUpdateReport>, CheckDriverUpdatesQueryHandler>();
        services.AddScoped<ICommandHandler<InstallDriverUpdateCommand, DriverInstallResult>, InstallDriverUpdateCommandHandler>();
        services.AddScoped<ICommandHandler<InstallAllOutdatedCommand, InstallAllOutdatedResult>, InstallAllOutdatedCommandHandler>();

        return services;
    }
}
