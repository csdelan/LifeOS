using LifeOs.Domain;

namespace LifeOs.Application.Subjects;

/// <summary>
/// A space's name is unique among the spaces not archived (HOME-1), and a metric's among the
/// metrics not archived (MEASURE-1), in any case and spacing, whichever verb names one: its own
/// service's add and set, the generic rename and restore (code review CR159). The rule lives here
/// once, and each verb words its own refusal.
/// </summary>
public static class UniqueNames
{
    /// <summary>Whether two names are the same name.</summary>
    public static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>The live space other than <paramref name="except"/> called <paramref name="name"/>, or null.</summary>
    public static Space? TakenBy(IEnumerable<Space> spaces, string name, Guid? except)
        => spaces.FirstOrDefault(s => !s.Archived && s.Id != except && Same(s.Name, name));

    /// <summary>The live metric other than <paramref name="except"/> called <paramref name="name"/>, or null.</summary>
    public static Metric? TakenBy(IEnumerable<Metric> metrics, string name, Guid? except)
        => metrics.FirstOrDefault(m => !m.Archived && m.Id != except && Same(m.Name, name));
}
