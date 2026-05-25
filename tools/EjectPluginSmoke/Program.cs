using Community.PowerToys.Run.Plugin.Eject;
using System.Management;

var query = GetOption(args, "--query") ?? string.Empty;
if (HasFlag(args, "--debug-wmi"))
{
    PrintWmiDebug();
}

var drives = EjectableDriveCatalog.GetDrives(forceRefresh: true);
var matches = DriveMatcher.Match(query, drives);

Console.WriteLine($"query={query}");
Console.WriteLine($"drives={drives.Count}");
Console.WriteLine($"matches={matches.Count}");

foreach (var match in matches)
{
    var drive = match.Drive;
    Console.WriteLine($"{match.Score}\t{drive.DisplayName}\t{drive.RootPath}\t{drive.KindLabel}\t{drive.DiskModel}\t{match.Reason}");
}

static string? GetOption(string[] args, string name)
{
    for (var index = 0; index < args.Length - 1; index++)
    {
        if (string.Equals(args[index], name, StringComparison.OrdinalIgnoreCase))
        {
            return args[index + 1];
        }
    }

    return null;
}

static bool HasFlag(string[] args, string name)
{
    return args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
}

static void PrintWmiDebug()
{
    try
    {
        Console.WriteLine("WMI logical disks:");
        using var logicalSearcher = new ManagementObjectSearcher(
            "SELECT DeviceID, Description, DriveType, VolumeName FROM Win32_LogicalDisk WHERE DriveType = 2 OR DriveType = 3");
        foreach (ManagementObject logicalDisk in logicalSearcher.Get())
        {
            Console.WriteLine($"  {logicalDisk["DeviceID"]}\t{logicalDisk["DriveType"]}\t{logicalDisk["VolumeName"]}\t{logicalDisk["Description"]}");
        }

        Console.WriteLine("WMI physical disks:");
        using var diskSearcher = new ManagementObjectSearcher(
            "SELECT DeviceID, Model, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive");
        foreach (ManagementObject disk in diskSearcher.Get())
        {
            Console.WriteLine($"  {disk["DeviceID"]}\t{disk["Model"]}\t{disk["InterfaceType"]}\t{disk["MediaType"]}\t{disk["PNPDeviceID"]}");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"WMI debug failed: {ex.GetType().FullName}: {ex.Message}");
    }
}
