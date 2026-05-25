using System.IO;

namespace Community.PowerToys.Run.Plugin.Eject;

public sealed record EjectableDrive(
    string DriveLetter,
    string RootPath,
    string VolumeLabel,
    DriveType DriveType,
    string Description,
    string? DiskModel,
    string? InterfaceType,
    string? MediaType,
    string? PhysicalDeviceId,
    string? PnpDeviceId)
{
    public string DisplayName
    {
        get
        {
            if (string.IsNullOrWhiteSpace(VolumeLabel))
            {
                return DriveLetter;
            }

            return $"{VolumeLabel} ({DriveLetter})";
        }
    }

    public string KindLabel
    {
        get
        {
            if (DriveType == DriveType.Removable)
            {
                return "disque amovible";
            }

            if (IsExternal)
            {
                return "disque externe";
            }

            return "volume";
        }
    }

    public bool IsExternal =>
        Contains(InterfaceType, "USB") ||
        Contains(MediaType, "External") ||
        Contains(MediaType, "Removable") ||
        StartsWith(PnpDeviceId, "USBSTOR\\") ||
        StartsWith(PnpDeviceId, "USB\\");

    public bool IsEjectCandidate => DriveType == DriveType.Removable || IsExternal;

    public IEnumerable<string> MatchFields()
    {
        yield return DriveLetter;
        yield return RootPath;

        if (!string.IsNullOrWhiteSpace(VolumeLabel))
        {
            yield return VolumeLabel;
        }

        if (!string.IsNullOrWhiteSpace(DiskModel))
        {
            yield return DiskModel;
        }

        if (!string.IsNullOrWhiteSpace(Description))
        {
            yield return Description;
        }

        if (!string.IsNullOrWhiteSpace(PhysicalDeviceId))
        {
            yield return PhysicalDeviceId;
        }

        if (!string.IsNullOrWhiteSpace(PnpDeviceId))
        {
            yield return PnpDeviceId;
        }
    }

    private static bool Contains(string? value, string expected)
    {
        return value?.Contains(expected, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static bool StartsWith(string? value, string expected)
    {
        return value?.StartsWith(expected, StringComparison.OrdinalIgnoreCase) == true;
    }
}

