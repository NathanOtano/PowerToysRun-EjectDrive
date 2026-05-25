using System.Reflection;
using System.IO;
using System.Windows.Forms;
using Wox.Plugin;

namespace Community.PowerToys.Run.Plugin.Eject;

public sealed class Main : IPlugin, IPluginI18n
{
    private const int MaxResults = 12;
    private const string IconPath = "Images\\Eject.light.png";
    private string _pluginDirectory = AppContext.BaseDirectory;

    public string Name => "Eject Drive";

    public string Description => "Éjecte un disque amovible ou externe depuis PowerToys Run.";

    public static string PluginID => "A8C1D38E503C4C9198486E352D94D70B";

    public void Init(PluginInitContext context)
    {
        _pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppContext.BaseDirectory;
    }

    public List<Result> Query(Query query)
    {
        var search = query.Search?.Trim() ?? string.Empty;

        try
        {
            var drives = EjectableDriveCatalog.GetDrives();
            var matches = DriveMatcher.Match(search, drives).Take(MaxResults).ToList();

            if (matches.Count == 0)
            {
                return BuildNoMatchResults(search, drives.Count);
            }

            return matches.Select(CreateEjectResult).ToList();
        }
        catch (Exception ex)
        {
            return
            [
                new Result
                {
                    Title = "Impossible de lister les disques",
                    SubTitle = ex.Message,
                    IcoPath = IconPath,
                    Score = 1000,
                    Action = _ => false,
                },
            ];
        }
    }

    public string GetTranslatedPluginTitle()
    {
        return Name;
    }

    public string GetTranslatedPluginDescription()
    {
        return Description;
    }

    private Result CreateEjectResult(DriveMatch match)
    {
        var drive = match.Drive;
        return new Result
        {
            Title = $"Éjecter {drive.DisplayName}",
            SubTitle = BuildSubtitle(drive, match.Reason),
            IcoPath = IconPath,
            Score = match.Score,
            Action = _ => BeginEject(drive),
        };
    }

    private bool BeginEject(EjectableDrive selectedDrive)
    {
        _ = Task.Run(() =>
        {
            var currentDrive = EjectableDriveCatalog.GetDrives(forceRefresh: true)
                .FirstOrDefault(drive => string.Equals(drive.RootPath, selectedDrive.RootPath, StringComparison.OrdinalIgnoreCase));

            if (currentDrive is null)
            {
                NotificationService.Show("Disque introuvable", $"{selectedDrive.DisplayName} n'est plus visible.", ToolTipIcon.Warning);
                return;
            }

            var result = DriveEjector.Eject(currentDrive);
            NotificationService.Show(result.Title, result.Detail, result.Success ? ToolTipIcon.Info : ToolTipIcon.Error);
        });

        return true;
    }

    private static string BuildSubtitle(EjectableDrive drive, string reason)
    {
        var parts = new List<string>
        {
            drive.RootPath,
            drive.KindLabel,
        };

        if (!string.IsNullOrWhiteSpace(drive.DiskModel))
        {
            parts.Add(drive.DiskModel);
        }

        if (!string.IsNullOrWhiteSpace(drive.PhysicalDeviceId))
        {
            parts.Add(drive.PhysicalDeviceId);
        }

        if (!string.IsNullOrWhiteSpace(reason))
        {
            parts.Add(reason);
        }

        return string.Join(" | ", parts);
    }

    private static List<Result> BuildNoMatchResults(string search, int driveCount)
    {
        if (driveCount == 0)
        {
            return
            [
                new Result
                {
                    Title = "Aucun disque amovible ou externe détecté",
                    SubTitle = "Branche un disque, puis tape `eject F` ou `eject NOM_DU_VOLUME`.",
                    IcoPath = IconPath,
                    Score = 1000,
                    Action = _ => false,
                },
            ];
        }

        return
        [
            new Result
            {
                Title = $"Aucun disque ne correspond à \"{search}\"",
                SubTitle = "Essaie la lettre du lecteur, le nom de volume ou le début du nom du disque.",
                IcoPath = IconPath,
                Score = 1000,
                Action = _ => false,
            },
        ];
    }
}
