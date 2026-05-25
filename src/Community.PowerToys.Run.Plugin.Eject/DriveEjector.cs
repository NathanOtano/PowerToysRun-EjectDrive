using System.Runtime.InteropServices;
using System.Text;
using System.IO;

namespace Community.PowerToys.Run.Plugin.Eject;

public static class DriveEjector
{
    private const int CrSuccess = 0;
    private const int MaxDeviceIdLength = 4096;

    public static EjectResult Eject(EjectableDrive drive)
    {
        if (!string.IsNullOrWhiteSpace(drive.PnpDeviceId))
        {
            var pnpResult = TryRequestDeviceEject(drive.PnpDeviceId);
            if (pnpResult.Success)
            {
                var visible = WaitForDriveToDisappear(drive.RootPath, TimeSpan.FromSeconds(5));
                return visible
                    ? new EjectResult(true, "Éjection demandée", $"{drive.DisplayName} : Windows a accepté la demande d'éjection.")
                    : new EjectResult(true, "Disque éjecté", $"{drive.DisplayName} n'est plus visible.");
            }

            if (pnpResult.Detail.Contains("veto", StringComparison.OrdinalIgnoreCase))
            {
                return new EjectResult(false, "Éjection refusée", $"{drive.DisplayName} : {pnpResult.Detail}");
            }
        }

        var shellResult = TryShellEject(drive.RootPath);
        if (!shellResult.Success)
        {
            return new EjectResult(false, "Éjection impossible", $"{drive.DisplayName} : {shellResult.Detail}");
        }

        var stillVisible = WaitForDriveToDisappear(drive.RootPath, TimeSpan.FromSeconds(5));
        return stillVisible
            ? new EjectResult(true, "Éjection demandée", $"{drive.DisplayName} : demande envoyée à Windows, vérifie la notification système.")
            : new EjectResult(true, "Disque éjecté", $"{drive.DisplayName} n'est plus visible.");
    }

    private static EjectResult TryRequestDeviceEject(string pnpDeviceId)
    {
        var locateResult = CM_Locate_DevNode(out var devInst, pnpDeviceId, 0);
        if (locateResult != CrSuccess)
        {
            return new EjectResult(false, "Devnode introuvable", $"CM_Locate_DevNode={locateResult}");
        }

        var result = TryRequestDeviceEjectOnNode(devInst);
        if (result.Success)
        {
            return result;
        }

        var parentResult = CM_Get_Parent(out var parentDevInst, devInst, 0);
        if (parentResult != CrSuccess)
        {
            return result;
        }

        var parentDeviceId = GetDeviceId(parentDevInst);
        if (LooksLikeControllerOrHub(parentDeviceId))
        {
            return result;
        }

        var parentEjectResult = TryRequestDeviceEjectOnNode(parentDevInst);
        return parentEjectResult.Success ? parentEjectResult : result;
    }

    private static EjectResult TryRequestDeviceEjectOnNode(uint devInst)
    {
        var vetoName = new StringBuilder(MaxDeviceIdLength);
        var result = CM_Request_Device_Eject(
            devInst,
            out var vetoType,
            vetoName,
            vetoName.Capacity,
            0);

        if (result == CrSuccess)
        {
            return new EjectResult(true, "PNP eject accepted", "Windows accepted the Plug and Play eject request.");
        }

        var veto = vetoType == PnpVetoType.Ok ? "unknown" : vetoType.ToString();
        var vetoTarget = vetoName.Length > 0 ? $" ({vetoName})" : string.Empty;
        return new EjectResult(false, "PNP eject failed", $"veto={veto}{vetoTarget}; cfgmgr32={result}");
    }

    private static EjectResult TryShellEject(string rootPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is null)
            {
                return new EjectResult(false, "Shell indisponible", "Shell.Application est introuvable.");
            }

            var shell = Activator.CreateInstance(shellType);
            if (shell is null)
            {
                return new EjectResult(false, "Shell indisponible", "Shell.Application n'a pas pu démarrer.");
            }

            var drivesFolder = shellType.InvokeMember(
                "NameSpace",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shell,
                [17]);

            if (drivesFolder is null)
            {
                return new EjectResult(false, "Shell indisponible", "Le dossier Shell des lecteurs est introuvable.");
            }

            var item = drivesFolder.GetType().InvokeMember(
                "ParseName",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                drivesFolder,
                [rootPath]);

            if (item is null)
            {
                return new EjectResult(false, "Lecteur introuvable", $"Windows Shell ne voit pas {rootPath}.");
            }

            item.GetType().InvokeMember(
                "InvokeVerb",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                item,
                ["Eject"]);

            return new EjectResult(true, "Shell eject sent", "Windows Shell a reçu la demande d'éjection.");
        }
        catch (Exception ex)
        {
            return new EjectResult(false, "Shell eject failed", ex.Message);
        }
    }

    private static bool WaitForDriveToDisappear(string rootPath, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.Now + timeout;
        while (DateTimeOffset.Now < deadline)
        {
            if (!DriveStillVisible(rootPath))
            {
                return false;
            }

            Thread.Sleep(300);
        }

        return DriveStillVisible(rootPath);
    }

    private static bool DriveStillVisible(string rootPath)
    {
        try
        {
            return Directory.Exists(rootPath);
        }
        catch
        {
            return false;
        }
    }

    private static string GetDeviceId(uint devInst)
    {
        var buffer = new StringBuilder(MaxDeviceIdLength);
        var result = CM_Get_Device_ID(devInst, buffer, buffer.Capacity, 0);
        return result == CrSuccess ? buffer.ToString() : string.Empty;
    }

    private static bool LooksLikeControllerOrHub(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return true;
        }

        return deviceId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase) ||
            deviceId.Contains("ROOT_HUB", StringComparison.OrdinalIgnoreCase) ||
            deviceId.Contains("USBHUB", StringComparison.OrdinalIgnoreCase);
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNode(out uint pdnDevInst, string pDeviceID, uint ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Request_Device_Eject(
        uint dnDevInst,
        out PnpVetoType pVetoType,
        StringBuilder pszVetoName,
        int ulNameLength,
        uint ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Parent(out uint pdnDevInst, uint dnDevInst, uint ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID(uint dnDevInst, StringBuilder buffer, int bufferLen, uint ulFlags);

    private enum PnpVetoType
    {
        Ok = 0,
        TypeUnknown,
        LegacyDevice,
        PendingClose,
        WindowsApp,
        WindowsService,
        OutstandingOpen,
        Device,
        Driver,
        IllegalDeviceRequest,
        InsufficientPower,
        NonDisableable,
        LegacyDriver,
        InsufficientRights,
    }
}
