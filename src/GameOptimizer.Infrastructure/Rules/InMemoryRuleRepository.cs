using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Infrastructure.Rules;

/// <summary>
/// Repositório do MVP: regras hard-coded em memória. Sprint 2 substitui por JSON.
/// </summary>
public sealed class InMemoryRuleRepository : IRuleRepository
{
    private static readonly AntiCheatType[] AllAntiCheats =
    [
        AntiCheatType.Vanguard,
        AntiCheatType.EasyAntiCheat,
        AntiCheatType.BattlEye,
        AntiCheatType.Vac,
        AntiCheatType.Ricochet,
        AntiCheatType.FaceitAntiCheat,
    ];

    private readonly IReadOnlyList<OptimizationRule> _rules;

    public InMemoryRuleRepository()
    {
        _rules =
        [
            new OptimizationRule(
                id: "disable_game_dvr",
                name: "Desabilitar Game DVR e Xbox Game Bar",
                description: "Remove overhead de captura DVR; impacto mensurável em DX12.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "conditional_hags",
                name: "Hardware-Accelerated GPU Scheduling (condicional)",
                description: "Habilitar em RTX 30/40 + CPU moderna; desabilitar em GPU/CPU fraca.",
                category: RuleCategory.Gpu,
                impact: ImpactLevel.Variable,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: true,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "disable_vbs_hvci",
                name: "Desabilitar VBS/HVCI",
                description: "Reduz overhead de virtualização (pode recuperar 3–25% FPS). Reduz postura de segurança.",
                category: RuleCategory.Security,
                impact: ImpactLevel.High,
                risk: RiskLevel.Moderate,
                reversible: true,
                requiresReboot: true,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats.Except([AntiCheatType.Vanguard]).ToArray()),

            new OptimizationRule(
                id: "disable_bloat_services",
                name: "Desabilitar serviços de bloat",
                description: "SysMain, WSearch, DiagTrack, DoSvc — reduz I/O e RAM ociosa.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "disable_nagle",
                name: "Desabilitar Nagle's Algorithm",
                description: "TcpAckFrequency=1, TCPNoDelay=1 por interface — reduz jitter em online.",
                category: RuleCategory.Network,
                impact: ImpactLevel.MediumHigh,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "ultimate_power_plan",
                name: "Plano de energia Ultimate Performance",
                description: "Ativa plano Ultimate, processor state min/max 100%.",
                category: RuleCategory.Power,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "cleanup_startup",
                name: "Limpeza de programas de inicialização",
                description: "Desabilita overlays e OEM bloat que consomem CPU/RAM ociosa.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.High,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "disable_hypervisor_launch",
                name: "Desligar hypervisor launch (bcdedit)",
                description: "Complementa VBS off impedindo o hypervisor de carregar no boot.",
                category: RuleCategory.Security,
                impact: ImpactLevel.MediumHigh,
                risk: RiskLevel.Moderate,
                reversible: true,
                requiresReboot: true,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats.Except([AntiCheatType.Vanguard]).ToArray()),

            new OptimizationRule(
                id: "tcp_disable_rsc",
                name: "TCP: Desabilitar Receive Segment Coalescing (RSC)",
                description: "Remove coalescência na NIC → reduz buffer bloat e jitter em jogos.",
                category: RuleCategory.Network,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "tcp_disable_timestamps",
                name: "TCP: Desabilitar timestamps RFC 1323",
                description: "Menor overhead algorítmico por pacote em redes modernas.",
                category: RuleCategory.Network,
                impact: ImpactLevel.Low,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "tcp_fast_rto",
                name: "TCP: RTO inicial 300ms (em vez de 1000ms)",
                description: "Retransmite pacotes perdidos mais rápido em redes com packet loss.",
                category: RuleCategory.Network,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "mtu_optimization",
                name: "MTU: Descobrir e aplicar MTU ótima",
                description: "ICMP DF=1 + busca binária; evita fragmentação IP no ISP.",
                category: RuleCategory.Network,
                impact: ImpactLevel.MediumHigh,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "ssd_trim_enforce",
                name: "SSD: Garantir TRIM ativo + ReTrim agora",
                description: "fsutil DisableDeleteNotify=0 e Optimize-Volume -ReTrim no drive de sistema.",
                category: RuleCategory.Storage,
                impact: ImpactLevel.Low,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "nic_advanced_tweaks",
                name: "NIC: Power Mgmt off + Interrupt Moderation off",
                description: "Tweaks em adaptadores de rede físicos para reduzir jitter.",
                category: RuleCategory.Network,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "gpu_panel_advisory",
                name: "Ajustes manuais no painel da GPU (NVIDIA/AMD)",
                description: "Alerta — aplicação manual. Ver instruções.",
                category: RuleCategory.Gpu,
                impact: ImpactLevel.High,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "detect_xmp_disabled",
                name: "Detectar XMP/EXPO desabilitado (alerta)",
                description: "Read-only: alerta se RAM está rodando abaixo do perfil suportado.",
                category: RuleCategory.Hardware,
                impact: ImpactLevel.High,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            // ===== Sprint 9 (NFreg video catch-up) =====

            new OptimizationRule(
                id: "apps_background_off",
                name: "Apps UWP em segundo plano: bloquear",
                description: "Impede que apps da Microsoft Store fiquem rodando em background consumindo CPU/RAM.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "gpu_preference_per_game",
                name: "Preferência de GPU = Alto desempenho para jogos detectados",
                description: "Força cada .exe de jogo detectado a usar a GPU discreta (HKCU DirectX UserGpuPreferences).",
                category: RuleCategory.Gpu,
                impact: ImpactLevel.MediumHigh,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "fullscreen_exclusive_mode",
                name: "Fullscreen exclusivo (desabilitar FSO) para jogos",
                description: "Desliga Fullscreen Optimizations do Win10/11 em cada jogo detectado — reduz latência e stutter.",
                category: RuleCategory.Gpu,
                impact: ImpactLevel.MediumHigh,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "win_update_p2p_off",
                name: "Windows Update: desligar P2P (Delivery Optimization)",
                description: "Evita que seu PC distribua updates pra outros na rede/internet. Economiza banda.",
                category: RuleCategory.Network,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "game_mode_on",
                name: "Windows Game Mode: garantir ativado",
                description: "Prioriza recursos pro jogo em primeiro plano, suprime atualizações automáticas durante sessão.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Low,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "xbox_gamebar_off",
                name: "Xbox Game Bar: desligar (captura + overlay)",
                description: "Desliga captura automática e overlay; elimina overhead de background. Recomendado quando não usa o recurso.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Safe,
                reversible: true,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "directx_shader_cache_clean",
                name: "Limpar DirectX Shader Cache",
                description: "Apaga caches DX corrompidos que causam stutter após patch de jogo/driver. O cache é reconstruído no próximo boot do jogo.",
                category: RuleCategory.Storage,
                impact: ImpactLevel.Low,
                risk: RiskLevel.Safe,
                reversible: false,
                requiresReboot: false,
                requiresAdmin: false,
                antiCheatSafeFor: AllAntiCheats),

            new OptimizationRule(
                id: "bcdedit_dynamic_tick_off",
                name: "BCD: desabilitar Dynamic Tick (timer kernel)",
                description: "bcdedit /set disabledynamictick yes — timer de kernel mais determinístico. Moderate: notebook pode consumir um pouco mais de bateria ocioso.",
                category: RuleCategory.OperatingSystem,
                impact: ImpactLevel.Medium,
                risk: RiskLevel.Moderate,
                reversible: true,
                requiresReboot: true,
                requiresAdmin: true,
                antiCheatSafeFor: AllAntiCheats),
        ];
    }

    public Task<IReadOnlyList<OptimizationRule>> GetAllAsync(CancellationToken ct = default)
        => Task.FromResult(_rules);

    public Task<OptimizationRule?> GetByIdAsync(string id, CancellationToken ct = default)
        => Task.FromResult(_rules.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase)));
}
