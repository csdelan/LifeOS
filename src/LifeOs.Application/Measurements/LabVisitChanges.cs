namespace LifeOs.Application.Measurements;

/// <summary>
/// Some results of a visit changed and some dropped, as <c>bsk lab set</c> names them, turned into
/// the whole list <see cref="LabVisitService.SaveAsync"/> takes. <c>bsk</c> did this itself, and
/// what clashed went without a word before the service could refuse it (code review CR228).
/// </summary>
public static class LabVisitChanges
{
    /// <summary>
    /// <paramref name="visit"/>'s results with <paramref name="changes"/> over them, less
    /// <paramref name="drops"/> (tests by name, in any case). A change keeps the range and the note
    /// it leaves out, and one for a test the visit doesn't have is added. Refused: a test given
    /// twice, one both dropped and given, and a drop the visit doesn't have.
    /// </summary>
    public static IReadOnlyList<LabResultEntry> Apply(
        LabVisitRead visit, IReadOnlyList<LabResultEntry> changes, IReadOnlyList<string> drops)
    {
        var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in changes)
        {
            if (!given.Add(change.Test.Trim()))
            {
                throw new ArgumentException($"{change.Test.Trim()} is given twice: a visit has one result for each test.");
            }
        }

        foreach (var drop in drops)
        {
            if (!visit.Results.Any(r => Same(r.Metric.Name, drop)))
            {
                throw new ArgumentException($"This visit has no {drop.Trim()} result to drop.");
            }

            if (given.Contains(drop.Trim()))
            {
                throw new ArgumentException($"{drop.Trim()} is both dropped and given: do one or the other.");
            }
        }

        var results = new List<LabResultEntry>();
        foreach (var kept in visit.Results.Where(r => !drops.Any(d => Same(r.Metric.Name, d))))
        {
            var change = changes.FirstOrDefault(c => Same(c.Test, kept.Metric.Name));
            var reading = kept.Reading;
            results.Add(change is null
                ? new LabResultEntry(kept.Metric.Name, reading.Value, reading.Low, reading.High, reading.Note, Reading: reading.Id.ToString())
                : change with
                {
                    Low = change.Low ?? (change.High is null ? reading.Low : null),
                    High = change.High ?? (change.Low is null ? reading.High : null),
                    Note = change.Note ?? reading.Note,
                    Reading = reading.Id.ToString(),
                });
        }

        results.AddRange(changes.Where(c => !visit.Results.Any(r => Same(r.Metric.Name, c.Test))));
        return results;
    }

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
