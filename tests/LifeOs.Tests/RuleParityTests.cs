using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using LifeOs.Api.Mcp;
using LifeOs.Api.Read;
using LifeOs.Desktop.Live;
using LifeOs.Domain;

namespace LifeOs.Tests;

/// <summary>
/// The web keeps TypeScript copies of some kernel rules, to show a day's XP or a level without a
/// round trip. <c>tests/rules/*.json</c> holds cases for them, each a rule, its arguments and the
/// kernel's answer; this checks the C# rules give those answers, and
/// <c>web/src/lib/rule-parity.test.ts</c> checks the TypeScript copies give the same (code review
/// CR8). After changing a rule on purpose, run with <c>LIFEOS_WRITE_RULES=1</c> to write the
/// kernel's new answers, and change the TypeScript until its test passes.
/// </summary>
public sealed class RuleParityTests
{
    /// <summary>Set to 1 to write the kernel's answers into the fixtures instead of checking them.</summary>
    public const string WriteVariable = "LIFEOS_WRITE_RULES";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> Files => new(["activity", "home", "reviews", "levels", "diet", "statuses", "catalogs", "browse", "alignment", "gates", "titles", "parking"]);

    [Theory]
    [MemberData(nameof(Files))]
    public async Task The_kernel_gives_each_shared_case_its_answer(string file)
    {
        var path = Path.Combine(RepoRoot.Path, "tests", "rules", $"{file}.json");
        var document = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))!;
        var writing = Environment.GetEnvironmentVariable(WriteVariable) == "1";

        var wrong = new List<string>();
        foreach (var testCase in document["cases"]!.AsArray())
        {
            var rule = testCase!["rule"]!.GetValue<string>();
            var args = testCase["args"]!.AsArray();
            var actual = Answer(file, rule, args);
            if (!JsonNode.DeepEquals(actual, testCase["out"]))
            {
                wrong.Add($"{rule}({args.ToJsonString()}) is {actual?.ToJsonString() ?? "null"}, not {testCase["out"]?.ToJsonString() ?? "null"}");
                testCase["out"] = actual;
            }
        }

        if (writing)
        {
            // Only a file whose answers moved is written, so the rest keep their layout and don't
            // show as changed.
            if (wrong.Count > 0)
            {
                var text = document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n") + "\n";
                await File.WriteAllTextAsync(path, text, new UTF8Encoding(false), TestContext.Current.CancellationToken);
            }

            return;
        }

        Assert.True(wrong.Count == 0, $"tests/rules/{file}.json:\n" + string.Join("\n", wrong));
    }

    /// <summary>
    /// The fields an agent may set that the type's form in the web doesn't have, each with why it
    /// stands. <c>AgentItemWrites.FieldTypes</c> exists so an agent can't store a key the item's
    /// page never shows, and these two are that: for Chris to decide whether the forms gain an Area
    /// field or the agent loses it (code review CR217).
    /// </summary>
    private static readonly Dictionary<string, string> AgentFieldsNoFormHas = new(StringComparer.Ordinal)
    {
        ["area Idea"] = "An Idea's form has no Area field (subject-forms.ts), though create_item and update_item take one.",
        ["area Person"] = "A Person's form has no Area field (subject-forms.ts), though update_item takes one.",
    };

    /// <summary>
    /// Code review CR217: every field an agent may set on a type has a case in
    /// <c>tests/rules/catalogs.json</c>, which the web answers from the type's form
    /// (<c>rule-parity.test.ts</c>), or is listed above. So a field added for agents, or taken off
    /// a form, fails one of the two until the other follows.
    /// </summary>
    [Fact]
    public async Task Every_field_an_agent_may_set_is_one_the_webs_form_is_asked_about()
    {
        var path = Path.Combine(RepoRoot.Path, "tests", "rules", "catalogs.json");
        var document = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))!;
        var asked = document["cases"]!.AsArray()
            .Where(c => c!["rule"]!.GetValue<string>() == "agentField" && c["out"]!.GetValue<bool>())
            .Select(c => $"{c!["args"]![0]!.GetValue<string>()} {c["args"]![1]!.GetValue<string>()}")
            .ToHashSet(StringComparer.Ordinal);
        var allowed = AgentItemWrites.FieldTypes
            .SelectMany(field => field.Value.Select(type => $"{field.Key} {type}"))
            .ToList();

        Assert.Equal(
            allowed.Order(StringComparer.Ordinal),
            asked.Concat(AgentFieldsNoFormHas.Keys).Order(StringComparer.Ordinal));
    }

    /// <summary>The kernel's answer to one case, as JSON; a rule that refuses answers <c>{"throws": true}</c>.</summary>
    private static JsonNode? Answer(string file, string rule, JsonArray args)
    {
        try
        {
            return JsonSerializer.SerializeToNode(Compute(file, rule, args), Json);
        }
        catch (ArgumentException)
        {
            return new JsonObject { ["throws"] = true };
        }
    }

    private static object? Compute(string file, string rule, JsonArray a) => (file, rule) switch
    {
        ("activity", "stepsXp") => ActivityRules.Default.StepsXp(Int(a[0])),
        ("activity", "sleepXp") => ActivityRules.Default.SleepXp(Int(a[0])),
        ("activity", "exerciseXp") => ActivityRules.Default.ExerciseXp(Long(a[0])),
        ("activity", "exerciseVerdict") => ExerciseRules.Counts(Text(a[0]), Text(a[1])),
        ("activity", "pays") => ActivityRules.Default.Pays(DateOnly.ParseExact(Text(a[0])!, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)),
        ("activity", "dayStartHour") => ActivityAwards.DayStartHour,

        ("home", "points") => HomeRules.Points(Decimal(a[0])),
        ("home", "fade") => HomeRules.Fade(Text(a[0])!, Int(a[1]), Int(a[2])),
        ("home", "partValue") => HomeRules.Value(Text(a[0])!, Decimal(a[1]), Int(a[2]), Int(a[3])),
        ("home", "spaceScore") => HomeRules.SpaceScore(Long(a[0]), Long(a[1]), Long(a[2])),
        ("home", "partDrag") => HomeRules.Drag(Int(a[0]), Text(a[1])!, Long(a[2]), Long(a[3])),

        ("reviews", "period") => Period(Text(a[0])!, DateOnly.Parse(Text(a[1])!, System.Globalization.CultureInfo.InvariantCulture)),

        ("levels", "totalFor") => Curve(Text(a[0])!).TotalFor(Int(a[1])),
        ("levels", "levelFor") => Curve(Text(a[0])!).LevelFor(Long(a[1])),

        ("diet", "isScore") => FoodEntries.IsScore(Decimal(a[0])),
        ("diet", "caloriesPart") => DietRules.Default.CaloriesPartFor(Long(a[0])),
        ("diet", "fasting") => DietRules.Default.FastingFor(Long(a[0])),
        ("diet", "drinkFactor") => DietRules.Default.DrinkFactorFor(Int(a[0])),
        ("diet", "score") => Diet(a),
        ("diet", "mealType") => FoodEntries.GuessMealType(new TimeOnly(Int(a[0]), 30)),

        ("statuses", "statuses") => StatusVocabulary.For(Text(a[0])!),
        ("statuses", "initial") => StatusVocabulary.InitialStatusFor(Text(a[0])!) ?? StatusVocabulary.For(Text(a[0])!).FirstOrDefault() ?? "",
        ("statuses", "terminal") => StatusVocabulary.IsTerminal(Text(a[0])),

        ("catalogs", "currencies") => Currencies.All.Select(c => new { key = c.Key, label = c.Label, spendable = c.Spendable, lifeDomain = c.LifeDomain }),
        ("catalogs", "metricCatalog") => MetricCatalog.All.Select(t => new
        {
            key = t.Key, name = t.Name, unit = t.Unit, decimals = t.Decimals, better = t.Better, low = t.Low, high = t.High, panel = t.Panel,
        }),
        ("catalogs", "personRoles") => PersonRoles.All,
        ("catalogs", "priorities") => AttributeValues.Priorities,
        ("catalogs", "personKinds") => PersonKinds.All,
        ("catalogs", "agentField") => AgentItemWrites.FieldTypes.TryGetValue(Text(a[0])!, out var types) && types.Contains(Text(a[1])!),

        ("browse", "typeOrder") => BrowseRules.TypeOrder,
        ("browse", "page") => BrowsePage(a),

        ("alignment", "forest") => Forest(a),
        ("alignment", "childRelation") => ParentChildRelations.Infer(Text(a[0])!, Text(a[1])!),
        ("alignment", "childTypes") => ParentChildRelations.ChildTypesFor(Text(a[0])!),

        ("gates", "goal") => SubjectGates.GoalRefusal(Text(a[0]), Bool(a[1]), Text(a[2]), Bool(a[3])),
        ("parking", "parkDays") => Days.ToParkUntil(DateOnly.Parse(Text(a[0])!, System.Globalization.CultureInfo.InvariantCulture))
            .Select(d => new { name = d.Name, day = d.Day }),

        ("titles", "normalize") => Titles.Normalize(Text(a[0])!),

        ("gates", "habit") => SubjectGates.HabitRefusal(a[0] is null ? null : Int(a[0]), Int(a[1])),

        _ => throw new InvalidOperationException($"tests/rules/{file}.json names a rule this test doesn't know: {rule}."),
    };

    /// <summary>
    /// A Browse query over items on a day (code review CR120): the items of its type, and the
    /// type list's counts, as the reader reads them, and an Entered day starting at midnight UTC.
    /// </summary>
    private static object BrowsePage(JsonArray a)
    {
        var query = a[0].Deserialize<BrowseQuery>(Json)!;
        var today = Text(a[1])!;
        var items = a[2].Deserialize<List<SubjectListItem>>(Json)!.Where(i => query.Archived || !i.Archived).ToList();
        var counts = items.Where(i => BrowseRules.TypeOrder.Contains(i.Type)).GroupBy(i => i.Type).ToDictionary(g => g.Key, g => g.Count());
        DateTime? since = BrowseRules.EnteredDays(query.Entered) is { } days
            ? DateOnly.ParseExact(today, "yyyy-MM-dd").AddDays(-(days - 1)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            : null;
        var page = BrowseRules.Page(query, [.. items.Where(i => BrowseRules.TypesFor(query.Type).Contains(i.Type))], today, since, counts);
        return new
        {
            types = page.Types.Select(t => new { type = t.Type, count = t.Count }),
            total = page.Total,
            matching = page.Matching,
            options = page.Options,
            columns = page.Columns,
            rows = page.Rows.Select(r => r.Id),
        };
    }

    /// <summary>The alignment tree's roots and their children, ids only, finished items in (code review CR120).</summary>
    private static object Forest(JsonArray a)
    {
        var includeArchived = a[2]!.GetValue<bool>();
        var subjects = a[0].Deserialize<List<SubjectListItem>>(Json)!.Where(s => includeArchived || !s.Archived);
        var edges = a[1].Deserialize<List<AlignmentEdge>>(Json)!;
        return new AlignmentForest(subjects, edges, includeDone: true, maxNodes: 10_000).Forest().Select(Tree).ToList();
    }

    private static object Tree(AlignmentNodeRead node)
        => new { id = node.Id, children = (node.Children ?? []).Select(Tree).ToList() };

    private static object Period(string kind, DateOnly day)
    {
        var period = ReviewPeriods.PeriodFor(kind, day);
        var (start, end) = ReviewPeriods.LooksBack(kind, period);
        var (planStart, planEnd) = ReviewPeriods.Plans(kind, period);
        return new { date = period, start, end, planStart, planEnd };
    }

    /// <summary>A day's awards, from its calories, Σ score × calories, longest fast (or null) and drinks.</summary>
    private static object Diet(JsonArray a)
    {
        var score = DietRules.Default.Score(new DietDayFacts(
            Long(a[0]), Decimal(a[1]), a[2] is null ? null : Long(a[2]), Int(a[3])));
        return new { foodAward = score.FoodAward, fastAward = score.FastAward, fastAwardUncut = score.FastAwardUncut, total = score.Total };
    }

    private static ILevelCurve Curve(string domain) => domain switch
    {
        "health" => LifeDomains.Health.Curve,
        "environment" => LifeDomains.Environment.Curve,
        _ => throw new InvalidOperationException($"No domain {domain}."),
    };

    private static int Int(JsonNode? node) => node!.GetValue<int>();

    private static bool Bool(JsonNode? node) => node!.GetValue<bool>();

    private static long Long(JsonNode? node) => node!.GetValue<long>();

    private static decimal Decimal(JsonNode? node) => node!.GetValue<decimal>();

    private static string? Text(JsonNode? node) => node?.GetValue<string>();
}
