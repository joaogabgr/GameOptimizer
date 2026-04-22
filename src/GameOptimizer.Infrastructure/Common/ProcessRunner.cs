using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

namespace GameOptimizer.Infrastructure.Common;

/// <summary>
/// Wrapper em torno de <see cref="Process"/> para simplificar chamadas a bcdedit,
/// powercfg, sc, netsh etc. com captura de stdout/exit code.
/// </summary>
public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr)
{
    public bool Success => ExitCode == 0;
}

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> args, CancellationToken ct = default);
}

[SupportedOSPlatform("windows")]
public sealed class ProcessRunner : IProcessRunner
{
    private static readonly Encoding OutputEncoding = ResolveConsoleEncoding();

    public async Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> args, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = OutputEncoding,
            StandardErrorEncoding = OutputEncoding,
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        using var p = Process.Start(psi)
                      ?? throw new InvalidOperationException($"Falha ao iniciar {fileName}");

        var stdoutTask = p.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct).ConfigureAwait(false);

        return new ProcessResult(p.ExitCode, await stdoutTask.ConfigureAwait(false), await stderrTask.ConfigureAwait(false));
    }

    /// <summary>
    /// Ferramentas nativas do Windows (powercfg, netsh, fsutil, bcdedit) escrevem
    /// em OEM code page (CP850 em PT-BR, CP437 em EN-US) quando stdout está
    /// redirecionado. Sem setar a encoding, strings com acento voltam corrompidas
    /// e a detecção de nomes como "Desempenho Máximo" falha.
    /// </summary>
    private static Encoding ResolveConsoleEncoding()
    {
        // Registra provider de encodings legados (CP850 etc.) — Encoding.GetEncoding
        // de code pages não-Unicode exige esse opt-in em .NET Core+.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        try
        {
            var oem = CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            if (oem > 0)
            {
                return Encoding.GetEncoding(oem);
            }
        }
#pragma warning disable CA1031
        catch { /* fallback abaixo */ }
#pragma warning restore CA1031

        return Encoding.UTF8;
    }
}
