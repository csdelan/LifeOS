using LifeOs.Application.Home;
using LifeOs.Application.Measurements;
using LifeOs.Application.Subjects;

namespace LifeOs.Tests;

/// <summary>
/// Code review CR159 (R19 in part): a space's name is unique among the spaces not archived
/// (HOME-1), and a metric's among the metrics (MEASURE-1), whichever verb names one. The generic
/// rename that <c>bsk rename</c>, <c>/api/rename</c> and <c>/mcp</c>'s <c>update_item</c> share
/// skipped both rules, so two spaces could share a name, and a rating by name then landed on
/// either. Each test runs in a database of its own, since the names are unique across the home.
/// </summary>
public sealed class UniqueNameRenameTests(PostgresFixture postgres)
{
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Renaming_a_space_onto_a_name_another_live_space_has_is_refused()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var spaces = db.Get<SpaceService>();
        var rename = db.Get<RenameService>();
        await spaces.AddAsync("Kitchen", cancellationToken: Ct);
        var study = await spaces.AddAsync("Study", cancellationToken: Ct);

        var taken = await Assert.ThrowsAsync<InvalidOperationException>(() => rename.RenameAsync(study.Urn, " kitchen ", Ct));
        Assert.Contains("already have a space called 'Kitchen'", taken.Message);
        var tooLong = await Assert.ThrowsAsync<ArgumentException>(() => rename.RenameAsync(study.Urn, new string('x', 61), Ct));
        Assert.Contains("up to 60 characters", tooLong.Message);
        Assert.Equal("Study", (await spaces.ResolveAsync(study.Id.ToString(), Ct)).Name);

        // Its own name in another case, and an archived space's name, are free.
        await spaces.AddAsync("Garage", cancellationToken: Ct);
        await spaces.ArchiveAsync("Garage", Ct);
        Assert.True((await rename.RenameAsync(study.Urn, "garage", Ct)).Changed);
        Assert.True((await rename.RenameAsync(study.Urn, "Garage", Ct)).Changed);
    }

    [Fact]
    public async Task Renaming_a_metric_onto_a_name_another_live_metric_has_is_refused()
    {
        await using var db = await DomainTestDatabase.CreateAsync(postgres, Ct);
        var metrics = db.Get<MetricService>();
        var rename = db.Get<RenameService>();
        await metrics.AddAsync("Weight", cancellationToken: Ct);
        var resting = await metrics.AddAsync("Resting pulse", unit: "bpm", cancellationToken: Ct);

        var taken = await Assert.ThrowsAsync<InvalidOperationException>(() => rename.RenameAsync(resting.Urn, "WEIGHT", Ct));
        Assert.Contains("already have a metric called 'Weight'", taken.Message);
        await Assert.ThrowsAsync<ArgumentException>(() => rename.RenameAsync(resting.Urn, new string('x', 61), Ct));
        Assert.Equal("Resting pulse", (await metrics.ResolveAsync(resting.Id.ToString(), Ct)).Name);

        Assert.True((await rename.RenameAsync(resting.Urn, "Heart rate", Ct)).Changed);
    }
}
