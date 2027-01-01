using System.ComponentModel;
using System.Globalization;

namespace LifeOs.Desktop.Live;

/// <summary>A day offered at a click, such as Park's Next Monday.</summary>
internal sealed record NamedDay(string Name, DateOnly Day)
{
    public string Label => Days.Say(Day);

    public string Says => $"{Name}, {Label}";
}

/// <summary>One square of a month. <see cref="PickAsync"/> does what the month is open for.</summary>
internal sealed record DayCell(DateOnly Day, bool Allowed, bool InMonth, Func<DateOnly, Task> Pick)
{
    public string Number => Day.Day.ToString(CultureInfo.InvariantCulture);

    public string Label => Days.Say(Day);

    public Task PickAsync() => Pick(Day);
}

/// <summary>A month to pick a day from, Monday first, offering none outside its limits.</summary>
internal sealed class MonthModel : INotifyPropertyChanged
{
    private readonly DateOnly? _min;
    private readonly DateOnly? _max;
    private readonly Func<DateOnly, Task> _pick;
    private DateOnly _first;

    public MonthModel(DateOnly start, DateOnly? min, DateOnly? max, Func<DateOnly, Task> pick)
    {
        (_min, _max, _pick) = (min, max, pick);
        Show(new DateOnly(start.Year, start.Month, 1));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title => _first.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public IReadOnlyList<DayCell> Cells { get; private set; } = [];

    public bool CanGoBack => _min is not { } min || _first > min;

    public bool CanGoOn => _max is not { } max || _first.AddMonths(1) <= max;

    /// <summary>A month earlier (-1) or later (1).</summary>
    public void Turn(int months)
    {
        if (months < 0 ? CanGoBack : CanGoOn)
        {
            Show(_first.AddMonths(months));
        }
    }

    private void Show(DateOnly first)
    {
        _first = first;
        DateOnly monday = Days.Monday(first);
        int weeks = (first.AddMonths(1).DayNumber - monday.DayNumber + 6) / 7;
        Cells =
        [
            .. Enumerable.Range(0, weeks * 7).Select(n => monday.AddDays(n)).Select(day => new DayCell(
                day, !(day < _min) && !(day > _max), day.Month == first.Month, _pick)),
        ];
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }
}

/// <summary>Where an item can be parked until. The month is open once "Pick a day" is asked for.</summary>
internal sealed record ParkChoices(Guid Item, IReadOnlyList<NamedDay> Days, MonthModel? Month)
{
    public bool Listing => Month is null;
}

/// <summary>The strip's dates, as the web says and counts them.</summary>
internal static class Days
{
    /// <summary>The days Park offers at a click (INBOX-5): the web's <c>parkDays</c>, which <c>tests/rules/parking.json</c> checks too.</summary>
    public static IReadOnlyList<NamedDay> ToParkUntil(DateOnly today) =>
    [
        new("Tomorrow", today.AddDays(1)),
        new("Next Monday", Monday(today).AddDays(7)),
        new("In a month", today.AddMonths(1)),
        new("In three months", today.AddMonths(3)),
    ];

    /// <summary>The Monday its week starts on.</summary>
    public static DateOnly Monday(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    public static string Say(DateOnly day) => day.ToString("ddd MMM d", CultureInfo.InvariantCulture);

    public static DateOnly? Read(string? text)
        => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ? day : null;
}
