namespace LifeOs.Domain;

/// <summary>
/// What kind of Person a Person is (<c>attributes.person_kind</c>): a human, or an AI agent that
/// can take a job and act through <c>/mcp</c>. Whether a Person is an agent decides whether a job
/// pays (<see cref="AgentJobClose"/>) and whether a client may write as it, and it was written six
/// times, trimming in some and not others (code review CR176). This is the one spelling: the
/// services check <see cref="IsAgent"/>, a write stores <see cref="Canonical"/>'s form, and SQL
/// reads it through <see cref="IsAgentSql"/>.
/// </summary>
public static class PersonKinds
{
    public const string AttributeKey = "person_kind";

    public const string Human = "human";

    /// <summary>An AI agent: a Person a connected client acts as, which can be given a job.</summary>
    public const string Ai = "ai";

    public static readonly IReadOnlyList<string> All = [Human, Ai];

    /// <summary>
    /// The stored form of <paramref name="kind"/>: trimmed and lower case; none is
    /// <see cref="Human"/>. Null when it isn't a kind at all.
    /// </summary>
    public static string? Canonical(string? kind)
    {
        var trimmed = kind?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(trimmed) ? Human : All.Contains(trimmed) ? trimmed : null;
    }

    /// <summary>Whether a stored <paramref name="kind"/> is an AI agent's, read as a write before CR176 may have stored it.</summary>
    public static bool IsAgent(string? kind) => string.Equals(kind?.Trim(), Ai, StringComparison.OrdinalIgnoreCase);

    /// <summary>The same test in SQL, over a subject's <paramref name="attributes"/> column.</summary>
    public static string IsAgentSql(string attributes)
        => $"lower(coalesce({attributes}->>'{AttributeKey}', '{Human}')) = '{Ai}'";
}
