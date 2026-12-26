using System.Globalization;
using System.Text.Json.Nodes;

namespace LifeOs.Domain;

/// <summary>
/// The shape a typed attribute's value must have, for every door at once (code review CR174): a
/// day as <c>yyyy-MM-dd</c>, a time as <c>HH:mm</c>, a flag as <c>true</c> or <c>false</c>, a
/// Task's priority, an http(s) link, a short estimate. Only the agent door checked these, so
/// <c>bsk set due=11/30/2026</c> and the item page's edit stored the text for good, and every
/// list that compares days as text then misread the item. The services every door shares
/// (<c>AttributeService</c>, <c>SubjectCreationService</c>) refuse from this one table, in these
/// words, and store the canonical form (<c>High</c> for <c>high</c>, <c>true</c> for <c>True</c>).
/// A key not listed here is free text. A blank value clears a key and isn't checked. The key is
/// stored in its one spelling too (<see cref="CanonicalKey"/>, code review CR227).
/// </summary>
public static class AttributeValues
{
    /// <summary>The longest estimated duration kept, which is free text such as <c>45m</c> or <c>1h 30m</c>.</summary>
    public const int MaxEstimateLength = 40;

    /// <summary>The longest meeting link kept.</summary>
    public const int MaxLinkLength = 2_000;

    /// <summary>A Task's priorities, as its page offers them.</summary>
    public static readonly IReadOnlyList<string> Priorities = ["Low", "Medium", "High"];

    private enum Shape
    {
        Day,
        Time,
        Flag,
        Priority,
        Link,
        Estimate,
        PersonKind,
    }

    private sealed record Rule(string Type, string Key, Shape Shape);

    private static readonly Rule[] Table =
    [
        new(SubjectTypes.Task, TaskSeries.DueKey, Shape.Day),
        new(SubjectTypes.Task, TaskSeries.ScheduledKey, Shape.Day),
        new(SubjectTypes.Task, TaskSeries.StartKey, Shape.Day),
        new(SubjectTypes.Task, "priority", Shape.Priority),
        new(SubjectTypes.Task, "estimated_duration", Shape.Estimate),
        new(SubjectTypes.Commitment, TaskSeries.DueKey, Shape.Day),
        new(SubjectTypes.Goal, SubjectGates.TargetDateKey, Shape.Day),
        new(SubjectTypes.Project, SubjectGates.TargetDateKey, Shape.Day),
        new(SubjectTypes.Project, "start_date", Shape.Day),
        new(SubjectTypes.Appointment, AppointmentSeries.DateKey, Shape.Day),
        new(SubjectTypes.Appointment, "start_date", Shape.Day),
        new(SubjectTypes.Appointment, "start", Shape.Time),
        new(SubjectTypes.Appointment, "end", Shape.Time),
        new(SubjectTypes.Appointment, "all_day", Shape.Flag),
        new(SubjectTypes.Appointment, "meeting_link", Shape.Link),
        new(SubjectTypes.Habit, "start", Shape.Day),
        new(SubjectTypes.Habit, "end", Shape.Day),
        new(SubjectTypes.Habit, AdherenceResults.AllowsPartialKey, Shape.Flag),
        new(SubjectTypes.Problem, "date_identified", Shape.Day),
        new(SubjectTypes.Decision, "decision_date", Shape.Day),
        new(SubjectTypes.Person, PersonKinds.AttributeKey, Shape.PersonKind),
    ];

    /// <summary>The keys checked on a <paramref name="type"/>, for a door that lists them.</summary>
    public static IReadOnlyList<string> KeysFor(string type)
        => Table.Where(r => string.Equals(r.Type, type, StringComparison.Ordinal)).Select(r => r.Key).ToList();

    /// <summary>
    /// The one spelling of a typed key on a <paramref name="type"/>: <c>due</c> for <c>Due</c>, which
    /// was checked as the day it meant and then stored where no view reads it (code review CR227).
    /// A <c>recurrence</c> and a Value's <c>statement</c> count too, though their own services check
    /// them. Any other key is Chris's own and comes back as it was typed.
    /// </summary>
    public static string CanonicalKey(string type, string key)
    {
        var typed = key.Trim();
        bool Is(string known) => string.Equals(known, typed, StringComparison.OrdinalIgnoreCase);
        if (Is(Recurrence.AttributeKey))
        {
            return Recurrence.AttributeKey;
        }

        return type == SubjectTypes.Value && Is(ValueStatements.AttributeKey)
            ? ValueStatements.AttributeKey
            : Table.FirstOrDefault(r => string.Equals(r.Type, type, StringComparison.Ordinal) && Is(r.Key))?.Key ?? typed;
    }

    /// <summary>
    /// <paramref name="value"/> as it's stored on a <paramref name="type"/>'s <paramref name="key"/>,
    /// and null when it can't be, with <paramref name="refusal"/> saying why. A key this table
    /// doesn't list, or a blank value, is answered as it came.
    /// </summary>
    public static bool TryCanonical(string type, string key, string value, out string canonical, out string? refusal)
    {
        canonical = value;
        refusal = null;
        var rule = Table.FirstOrDefault(r =>
            string.Equals(r.Type, type, StringComparison.Ordinal) && string.Equals(r.Key, key, StringComparison.OrdinalIgnoreCase));
        if (rule is null || string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();
        switch (rule.Shape)
        {
            case Shape.Day:
                if (DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    canonical = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    return true;
                }

                refusal = $"{rule.Key} is a day as yyyy-MM-dd; '{text}' isn't one.";
                return false;
            case Shape.Time:
                if (TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                {
                    canonical = time.ToString("HH:mm", CultureInfo.InvariantCulture);
                    return true;
                }

                refusal = $"{rule.Key} is a time as HH:mm on a 24-hour clock; '{text}' isn't one.";
                return false;
            case Shape.Flag:
                var flag = text.ToLowerInvariant();
                if (flag is "true" or "false")
                {
                    canonical = flag;
                    return true;
                }

                refusal = $"{rule.Key} is true or false; got '{text}'.";
                return false;
            case Shape.Priority:
                if (Priorities.FirstOrDefault(p => string.Equals(p, text, StringComparison.OrdinalIgnoreCase)) is { } priority)
                {
                    canonical = priority;
                    return true;
                }

                refusal = $"{rule.Key} is {string.Join(", ", Priorities)}; got '{text}'.";
                return false;
            case Shape.Link:
                if (text.Length <= MaxLinkLength
                    && Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                {
                    canonical = text;
                    return true;
                }

                refusal = $"{rule.Key} is an http or https address.";
                return false;
            case Shape.Estimate:
                if (text.Length <= MaxEstimateLength)
                {
                    canonical = text;
                    return true;
                }

                refusal = $"{rule.Key} is a short duration such as 45m or 1h 30m, at most {MaxEstimateLength} characters.";
                return false;
            case Shape.PersonKind:
                if (PersonKinds.Canonical(text) is { } kind)
                {
                    canonical = kind;
                    return true;
                }

                refusal = $"{rule.Key} is {string.Join(" or ", PersonKinds.All)}; got '{text}'.";
                return false;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), rule.Shape, "A shape with no check.");
        }
    }

    /// <summary>The stored form of <paramref name="value"/>, or an <see cref="ArgumentException"/> in the refusal's words.</summary>
    public static string Check(string type, string key, string value)
        => TryCanonical(type, key, value, out var canonical, out var refusal)
            ? canonical
            : throw new ArgumentException(refusal);

    /// <summary>
    /// Checks every string value in <paramref name="attributes"/> for a new <paramref name="type"/>,
    /// writing each canonical form back under its one spelling, and answers whether any changed. A
    /// value that isn't text (a recurrence object, a flag written as JSON true) is left to its own
    /// check, and a key given in two spellings is refused.
    /// </summary>
    public static bool Canonicalize(string type, JsonObject attributes)
    {
        var changed = false;
        foreach (var (typed, node) in attributes.ToList())
        {
            var key = CanonicalKey(type, typed);
            if (!string.Equals(key, typed, StringComparison.Ordinal))
            {
                attributes.Remove(typed);
                if (!attributes.TryAdd(key, node))
                {
                    throw new ArgumentException($"{key} is given twice.");
                }

                changed = true;
            }

            if (node is not JsonValue value || !value.TryGetValue<string>(out var text))
            {
                continue;
            }

            var canonical = Check(type, key, text);
            if (!string.Equals(canonical, text, StringComparison.Ordinal))
            {
                attributes[key] = canonical;
                changed = true;
            }
        }

        return changed;
    }
}
