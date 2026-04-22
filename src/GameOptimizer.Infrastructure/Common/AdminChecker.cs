using System.Runtime.Versioning;
using System.Security.Principal;

namespace GameOptimizer.Infrastructure.Common;

[SupportedOSPlatform("windows")]
public static class AdminChecker
{
    public static bool IsRunningAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
