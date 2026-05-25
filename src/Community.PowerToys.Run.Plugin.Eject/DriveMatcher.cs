using System.Text.RegularExpressions;

namespace Community.PowerToys.Run.Plugin.Eject;

public static class DriveMatcher
{
    private static readonly Regex DriveLetterPattern = new(@"^\s*([A-Za-z])\s*:?\s*\\?\s*$", RegexOptions.Compiled);

    public static List<DriveMatch> Match(string? query, IEnumerable<EjectableDrive> drives)
    {
        var normalizedQuery = Normalize(query);
        var driveLetterQuery = TryNormalizeDriveLetter(query);

        return drives
            .Select(drive => ScoreDrive(drive, normalizedQuery, driveLetterQuery))
            .Where(match => string.IsNullOrWhiteSpace(normalizedQuery) || match.Score > 0)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Drive.VolumeLabel, StringComparer.OrdinalIgnoreCase)
            .ThenBy(match => match.Drive.DriveLetter, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static DriveMatch ScoreDrive(EjectableDrive drive, string normalizedQuery, string? driveLetterQuery)
    {
        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            var defaultScore = drive.DriveType == System.IO.DriveType.Removable ? 900 : 760;
            return new DriveMatch(drive, defaultScore, "liste des disques ejectables");
        }

        if (!string.IsNullOrWhiteSpace(driveLetterQuery) &&
            string.Equals(drive.DriveLetter.TrimEnd(':'), driveLetterQuery, StringComparison.OrdinalIgnoreCase))
        {
            return new DriveMatch(drive, 1200, "lettre exacte");
        }

        if (!string.IsNullOrWhiteSpace(driveLetterQuery))
        {
            return new DriveMatch(drive, 0, string.Empty);
        }

        var best = new DriveMatch(drive, 0, string.Empty);
        foreach (var field in drive.MatchFields())
        {
            var score = ScoreField(field, normalizedQuery, out var reason);
            if (score > best.Score)
            {
                best = new DriveMatch(drive, score, reason);
            }
        }

        return best;
    }

    private static int ScoreField(string field, string normalizedQuery, out string reason)
    {
        var normalizedField = Normalize(field);
        reason = string.Empty;

        if (string.IsNullOrWhiteSpace(normalizedField))
        {
            return 0;
        }

        if (string.Equals(normalizedField, normalizedQuery, StringComparison.OrdinalIgnoreCase))
        {
            reason = "correspondance exacte";
            return 1100;
        }

        if (normalizedField.StartsWith(normalizedQuery, StringComparison.OrdinalIgnoreCase))
        {
            reason = "debut du nom";
            return 1000 - Math.Min(200, normalizedField.Length - normalizedQuery.Length);
        }

        var compactField = Compact(normalizedField);
        var compactQuery = Compact(normalizedQuery);
        if (compactField.StartsWith(compactQuery, StringComparison.OrdinalIgnoreCase))
        {
            reason = "debut du nom simplifie";
            return 960 - Math.Min(180, compactField.Length - compactQuery.Length);
        }

        var containsIndex = normalizedField.IndexOf(normalizedQuery, StringComparison.OrdinalIgnoreCase);
        if (containsIndex >= 0)
        {
            reason = "contient le texte";
            return 820 - Math.Min(220, containsIndex);
        }

        var compactContainsIndex = compactField.IndexOf(compactQuery, StringComparison.OrdinalIgnoreCase);
        if (compactContainsIndex >= 0)
        {
            reason = "contient le texte simplifie";
            return 760 - Math.Min(180, compactContainsIndex);
        }

        return 0;
    }

    private static string? TryNormalizeDriveLetter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return null;
        }

        var match = DriveLetterPattern.Match(query);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty)
            .Trim()
            .Trim('"')
            .Trim()
            .TrimEnd('\\')
            .ToUpperInvariant();
    }

    private static string Compact(string value)
    {
        return new string(value.Where(char.IsLetterOrDigit).ToArray());
    }
}
