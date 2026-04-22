using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Infrastructure.Drivers;

/// <summary>
/// Mapeia o Setup Class GUID de um device PnP para uma <see cref="DriverCategory"/>
/// amigável. GUIDs são oficiais do Windows (veja HKLM\SYSTEM\CurrentControlSet\Control\Class).
/// </summary>
public static class DriverCategoryClassifier
{
    // Normaliza "{GUID}" ou "GUID" para lowercase sem chaves.
    private static string Normalize(string? classGuid)
        => (classGuid ?? string.Empty).Trim().Trim('{', '}').ToLowerInvariant();

    private static readonly IReadOnlyDictionary<string, DriverCategory> Map =
        new Dictionary<string, DriverCategory>(StringComparer.OrdinalIgnoreCase)
        {
            ["4d36e968-e325-11ce-bfc1-08002be10318"] = DriverCategory.Display,
            ["4d36e96c-e325-11ce-bfc1-08002be10318"] = DriverCategory.Audio,
            ["c166523c-fe0c-4a94-a586-f1a80cfbbf3e"] = DriverCategory.Audio, // AudioEndpoint
            ["4d36e972-e325-11ce-bfc1-08002be10318"] = DriverCategory.Network,
            ["e0cbf06c-cd8b-4647-bb8a-263b43f0f974"] = DriverCategory.Bluetooth,
            ["4d36e97d-e325-11ce-bfc1-08002be10318"] = DriverCategory.System,
            ["4d36e96a-e325-11ce-bfc1-08002be10318"] = DriverCategory.Storage, // HDC
            ["4d36e967-e325-11ce-bfc1-08002be10318"] = DriverCategory.Storage, // DiskDrive
            ["36fc9e60-c465-11cf-8056-444553540000"] = DriverCategory.Usb,
            ["4d36e96b-e325-11ce-bfc1-08002be10318"] = DriverCategory.Input, // Keyboard
            ["4d36e96f-e325-11ce-bfc1-08002be10318"] = DriverCategory.Input, // Mouse
            ["745a17a0-74d3-11d0-b6fe-00a0c90f57da"] = DriverCategory.Input, // HID
            ["4d36e979-e325-11ce-bfc1-08002be10318"] = DriverCategory.Printer,
            ["6bdd1fc6-810f-11d0-bec7-08002be2092f"] = DriverCategory.Imaging,
            ["ca3e7ab9-b4c3-4ae6-8251-579ef933890f"] = DriverCategory.Imaging, // Camera
            ["4d36e971-e325-11ce-bfc1-08002be10318"] = DriverCategory.System, // Ports
            ["4d36e978-e325-11ce-bfc1-08002be10318"] = DriverCategory.System, // Ports (COM/LPT)
        };

    public static DriverCategory Classify(string? classGuid)
    {
        var key = Normalize(classGuid);
        return Map.TryGetValue(key, out var category) ? category : DriverCategory.Other;
    }
}
