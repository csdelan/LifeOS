using LifeOs.Cli;
using LifeOs.Infrastructure;

var bsk = BskRoot.Create();
var parsed = bsk.Parse(args);
// A command line that doesn't parse gets its errors, before anything reads an option: reading one
// whose value is missing (`bsk check -c`) throws.
if (parsed.Errors.Count > 0)
{
    return await parsed.InvokeAsync();
}

// A connection string left in the environment says where it points before anything runs (code review CR59).
if (KernelConnectionString.AmbientRemoteNotice(
        parsed.GetValue(bsk.Connection),
        Environment.GetEnvironmentVariable(KernelConnectionString.EnvironmentVariable)) is { } notice)
{
    Console.Error.WriteLine(notice);
}

// A bsk older than the database won't run against it (code review CR66).
if (await StaleBskGuard.RefusalAsync(parsed, bsk.Connection, CancellationToken.None) is { } refusal)
{
    Cli.WriteError(parsed.GetValue(bsk.Json), refusal);
    return 1;
}

return await parsed.InvokeAsync();
