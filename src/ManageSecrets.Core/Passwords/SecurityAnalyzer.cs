using ManageSecrets.Core.Models;

namespace ManageSecrets.Core.Passwords;

public sealed record EntryIssues(bool IsWeak, int ReusedWith, bool IsOld)
{
    public static readonly EntryIssues None = new(false, 0, false);

    public bool IsReused => ReusedWith > 0;

    public bool HasAny => IsWeak || IsReused || IsOld;
}

public sealed record SecurityReport(
    IReadOnlyDictionary<Guid, EntryIssues> Issues,
    int WeakCount,
    int ReusedCount,
    int OldCount,
    int Score)
{
    public EntryIssues For(Guid id) => Issues.TryGetValue(id, out var issues) ? issues : EntryIssues.None;
}

/// <summary>Revisión de salud de la bóveda (inspirada en Watchtower de 1Password y los informes de Bitwarden), 100 % local.</summary>
public static class SecurityAnalyzer
{
    public const int OldPasswordDays = 365;

    public static SecurityReport Analyze(IReadOnlyCollection<VaultEntry> entries, DateTimeOffset now)
    {
        var withPassword = entries.Where(e => !string.IsNullOrEmpty(e.Password)).ToList();
        var reuseCounts = withPassword
            .GroupBy(e => e.Password, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var issues = new Dictionary<Guid, EntryIssues>();
        int weak = 0, reused = 0, old = 0, unhealthy = 0;

        foreach (var entry in withPassword)
        {
            var isWeak = PasswordStrengthEstimator.Evaluate(entry.Password).Level <= StrengthLevel.Weak;
            var reusedWith = reuseCounts[entry.Password] - 1;
            var isOld = (now - entry.PasswordChangedAt).TotalDays > OldPasswordDays;

            var entryIssues = new EntryIssues(isWeak, reusedWith, isOld);
            issues[entry.Id] = entryIssues;

            if (isWeak) weak++;
            if (reusedWith > 0) reused++;
            if (isOld) old++;
            if (isWeak || reusedWith > 0) unhealthy++;
        }

        var score = withPassword.Count == 0
            ? 100
            : (int)Math.Round(100.0 * (withPassword.Count - unhealthy) / withPassword.Count);

        return new SecurityReport(issues, weak, reused, old, score);
    }
}
