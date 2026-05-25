using System.IO;
using System.Management;

namespace Community.PowerToys.Run.Plugin.Eject;

public static class EjectableDriveCatalog
{
    private static readonly object CacheLock = new();
    private static DateTimeOffset _lastRefresh = DateTimeOffset.MinValue;
    private static List<EjectableDrive> _cachedDrives = [];

    public static List<EjectableDrive> GetDrives(bool forceRefresh = false)
    {
        lock (CacheLock)
        {
            if (!forceRefresh && DateTimeOffset.Now - _lastRefresh < TimeSpan.FromSeconds(2))
            {
                return _cachedDrives.ToList();
            }

            _cachedDrives = LoadDrives()
                .Where(drive => drive.IsEjectCandidate)
                .GroupBy(drive => drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(drive => drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _lastRefresh = DateTimeOffset.Now;
            return _cachedDrives.ToList();
        }
    }

    private static IEnumerable<EjectableDrive> LoadDrives()
    {
        try
        {
            var wmiDrives = LoadDrivesFromWmi().ToList();
            if (wmiDrives.Count > 0)
            {
                return wmiDrives;
            }
        }
        catch
        {
            // Fall back to DriveInfo below when WMI is unavailable or slow to initialize.
        }

        return LoadDrivesFromDriveInfo();
    }

    private static IEnumerable<EjectableDrive> LoadDrivesFromWmi()
    {
        var physicalDisksByDriveLetter = LoadPhysicalDiskMap();
        using var searcher = new ManagementObjectSearcher(
            "SELECT DeviceID, Description, DriveType, VolumeName FROM Win32_LogicalDisk WHERE DriveType = 2 OR DriveType = 3");

        foreach (ManagementObject logicalDisk in searcher.Get())
        {
            var driveLetter = Convert.ToString(logicalDisk["DeviceID"]) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(driveLetter))
            {
                continue;
            }

            var rootPath = driveLetter.EndsWith(':') ? driveLetter + "\\" : driveLetter;
            if (!IsReadyRoot(rootPath))
            {
                continue;
            }

            var driveType = ToDriveType(logicalDisk["DriveType"]);
            physicalDisksByDriveLetter.TryGetValue(driveLetter, out var disk);
            disk ??= new PhysicalDiskInfo(null, null, null, null, null);
            yield return new EjectableDrive(
                DriveLetter: driveLetter,
                RootPath: rootPath,
                VolumeLabel: Convert.ToString(logicalDisk["VolumeName"]) ?? string.Empty,
                DriveType: driveType,
                Description: Convert.ToString(logicalDisk["Description"]) ?? string.Empty,
                DiskModel: disk.Model,
                InterfaceType: disk.InterfaceType,
                MediaType: disk.MediaType,
                PhysicalDeviceId: disk.DeviceId,
                PnpDeviceId: disk.PnpDeviceId);
        }
    }

    private static Dictionary<string, PhysicalDiskInfo> LoadPhysicalDiskMap()
    {
        var result = new Dictionary<string, PhysicalDiskInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var diskSearcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Model, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive");

            foreach (ManagementObject disk in diskSearcher.Get())
            {
                var diskInfo = new PhysicalDiskInfo(
                    DeviceId: Convert.ToString(disk["DeviceID"]),
                    Model: Convert.ToString(disk["Model"]),
                    InterfaceType: Convert.ToString(disk["InterfaceType"]),
                    MediaType: Convert.ToString(disk["MediaType"]),
                    PnpDeviceId: Convert.ToString(disk["PNPDeviceID"]));

                using var partitionSearcher = new ManagementObjectSearcher(
                    $"ASSOCIATORS OF {{{disk.Path.RelativePath}}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");

                foreach (ManagementObject partition in partitionSearcher.Get())
                {
                    using var logicalDiskSearcher = new ManagementObjectSearcher(
                        $"ASSOCIATORS OF {{{partition.Path.RelativePath}}} WHERE AssocClass=Win32_LogicalDiskToPartition");

                    foreach (ManagementObject logicalDisk in logicalDiskSearcher.Get())
                    {
                        var driveLetter = Convert.ToString(logicalDisk["DeviceID"]);
                        if (!string.IsNullOrWhiteSpace(driveLetter))
                        {
                            result[driveLetter] = diskInfo;
                        }
                    }
                }
            }
        }
        catch
        {
            return result;
        }

        return result;
    }

    private static IEnumerable<EjectableDrive> LoadDrivesFromDriveInfo()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType != DriveType.Removable)
            {
                continue;
            }

            var driveLetter = drive.Name.TrimEnd('\\');
            yield return new EjectableDrive(
                DriveLetter: driveLetter,
                RootPath: drive.Name,
                VolumeLabel: drive.VolumeLabel,
                DriveType: drive.DriveType,
                Description: "Removable Disk",
                DiskModel: null,
                InterfaceType: null,
                MediaType: null,
                PhysicalDeviceId: null,
                PnpDeviceId: null);
        }
    }

    private static bool IsReadyRoot(string rootPath)
    {
        try
        {
            var drive = new DriveInfo(rootPath);
            return drive.IsReady;
        }
        catch
        {
            return false;
        }
    }

    private static DriveType ToDriveType(object? value)
    {
        return Convert.ToInt32(value) switch
        {
            2 => DriveType.Removable,
            3 => DriveType.Fixed,
            4 => DriveType.Network,
            5 => DriveType.CDRom,
            6 => DriveType.Ram,
            _ => DriveType.Unknown,
        };
    }

    private sealed record PhysicalDiskInfo(
        string? DeviceId,
        string? Model,
        string? InterfaceType,
        string? MediaType,
        string? PnpDeviceId);
}
