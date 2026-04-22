using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;

namespace GameOptimizer.Application.Bloatware;

public sealed record RemoveBloatwareCommand(string PackageId) : ICommand<RemoveBloatwareResult>;

public sealed record RemoveBloatwareResult(bool Success, string PackageId, string? ErrorMessage);

public sealed class RemoveBloatwareCommandHandler : ICommandHandler<RemoveBloatwareCommand, RemoveBloatwareResult>
{
    private readonly IBloatwareScanner _scanner;

    public RemoveBloatwareCommandHandler(IBloatwareScanner scanner) => _scanner = scanner;

    public async Task<RemoveBloatwareResult> HandleAsync(RemoveBloatwareCommand command, CancellationToken ct = default)
    {
        try
        {
            var success = await _scanner.RemoveAsync(command.PackageId, ct).ConfigureAwait(false);
            return new RemoveBloatwareResult(success, command.PackageId,
                success ? null : "Pacote não está no catálogo ou falhou ao remover.");
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return new RemoveBloatwareResult(false, command.PackageId, ex.Message);
        }
    }
}
