using System.CommandLine;
using LifeOs.Application.Abstractions;
using LifeOs.Application.Subjects;
using LifeOs.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOs.Cli.Commands;

/// <summary>
/// <c>bsk log activity "text" [--evidences &lt;commitment&gt;] [--violates
/// &lt;commitment&gt;] [--on &lt;day&gt;] [--about &lt;item&gt;]</c> — record something that
/// happened, on its day and about its items (CAP-7), and mark it as evidence for or a breach of a
/// Commitment. <c>bsk log correct &lt;id&gt;</c> and <c>bsk log remove &lt;id&gt;</c> change or take back
/// one that was logged.
/// </summary>
internal static class LogCommand
{
    public static Command Create(Option<string?> connectionOption, Option<bool> jsonOption)
    {
        var log = new Command("log", "Log events such as activities.");
        log.Subcommands.Add(CreateActivity(connectionOption, jsonOption));
        log.Subcommands.Add(CreateCorrect(connectionOption, jsonOption));
        log.Subcommands.Add(CreateRemove(connectionOption, jsonOption));
        return log;
    }

    private static Command CreateActivity(Option<string?> connectionOption, Option<bool> jsonOption)
    {
        var textArgument = new Argument<string>("text") { Description = "What happened." };

        var evidencesOption = new Option<string[]>("--evidences")
        {
            Description = "A Commitment this activity is evidence for (urn, short id, or title; repeatable).",
            Arity = ArgumentArity.ZeroOrMore,
            AllowMultipleArgumentsPerToken = true
        };
        var violatesOption = new Option<string[]>("--violates")
        {
            Description = "A Commitment this activity breaches (urn, short id, or title; repeatable).",
            Arity = ArgumentArity.ZeroOrMore,
            AllowMultipleArgumentsPerToken = true
        };

        var onOption = new Option<string?>("--on") { Description = "The day it happened, yyyy-MM-dd or yesterday; today when left out." };
        var aboutOption = new Option<string[]>("--about")
        {
            Description = "An item it's about (urn, short id, or title; repeatable).",
            Arity = ArgumentArity.ZeroOrMore,
            AllowMultipleArgumentsPerToken = true
        };

        var command = new Command("activity", "Log something you did (CAP-7), optionally evidencing or violating a Commitment.");
        command.Arguments.Add(textArgument);
        command.Options.Add(evidencesOption);
        command.Options.Add(violatesOption);
        command.Options.Add(onOption);
        command.Options.Add(aboutOption);

        command.SetAction((parseResult, cancellationToken) =>
        {
            var connectionString = KernelConnectionString.Resolve(parseResult.GetValue(connectionOption));
            var asJson = parseResult.GetValue(jsonOption);

            return Cli.RunAsync(asJson, async () =>
            {
                await using var provider = Cli.BuildServices(connectionString);
                var today = await provider.GetRequiredService<IHomeCalendar>().TodayAsync(cancellationToken);
                var input = new ActivityInput(
                    Text: parseResult.GetValue(textArgument)!,
                    Evidences: parseResult.GetValue(evidencesOption),
                    Violates: parseResult.GetValue(violatesOption),
                    On: parseResult.GetValue(onOption) is { Length: > 0 } day ? DomainsExceptionCommand.ParseDay(day, today) : null,
                    About: parseResult.GetValue(aboutOption));
                var result = await provider.GetRequiredService<ActivityService>()
                    .LogAsync(input, cancellationToken);

                if (asJson)
                {
                    Cli.WriteJson(new
                    {
                        eventId = result.EventId,
                        evidences = result.EvidencesCommitmentIds,
                        violates = result.ViolatesCommitmentIds,
                        about = result.About.Select(a => a.Id)
                    });
                }
                else
                {
                    Console.WriteLine($"Logged activity {result.EventId}.");
                }

                return 0;
            });
        });

        return command;
    }

    private static Argument<Guid> EntryArgument() => new("id") { Description = "The entry's id, as bsk log activity printed it." };

    private static Command CreateCorrect(Option<string?> connectionOption, Option<bool> jsonOption)
    {
        var idArgument = EntryArgument();
        var textOption = new Option<string?>("--text") { Description = "What happened, in place of what it says." };
        var onOption = new Option<string?>("--on") { Description = "The day it happened, yyyy-MM-dd, today or yesterday." };
        var aboutOption = new Option<string[]>("--about")
        {
            Description = "The items it's about, in place of those it has (urn, short id, or title; repeatable).",
            AllowMultipleArgumentsPerToken = true
        };

        var command = new Command("correct", "Correct something you logged (CAP-7). What you leave out stays as it is.");
        command.Arguments.Add(idArgument);
        command.Options.Add(textOption);
        command.Options.Add(onOption);
        command.Options.Add(aboutOption);
        command.SetAction((parseResult, cancellationToken) => ChangeAsync(
            parseResult, connectionOption, jsonOption, "Corrected", async (activities, calendar) => await activities.CorrectAsync(
                parseResult.GetValue(idArgument),
                new DoneCorrection(
                    parseResult.GetValue(textOption),
                    parseResult.GetValue(onOption) is { Length: > 0 } day
                        ? DomainsExceptionCommand.ParseDay(day, await calendar.TodayAsync(cancellationToken))
                        : null,
                    parseResult.GetValue(aboutOption) is { Length: > 0 } about ? about : null),
                cancellationToken)));
        return command;
    }

    private static Command CreateRemove(Option<string?> connectionOption, Option<bool> jsonOption)
    {
        var idArgument = EntryArgument();
        var command = new Command("remove", "Take something you logged out of your record (CAP-7).");
        command.Arguments.Add(idArgument);
        command.SetAction((parseResult, cancellationToken) => ChangeAsync(
            parseResult, connectionOption, jsonOption, "Removed",
            (activities, _) => activities.RemoveAsync(parseResult.GetValue(idArgument), cancellationToken: cancellationToken)));
        return command;
    }

    private static Task<int> ChangeAsync(
        ParseResult parseResult, Option<string?> connectionOption, Option<bool> jsonOption, string did,
        Func<ActivityService, IHomeCalendar, Task<LoggedEntry>> change)
    {
        var connectionString = KernelConnectionString.Resolve(parseResult.GetValue(connectionOption));
        var asJson = parseResult.GetValue(jsonOption);
        return Cli.RunAsync(asJson, async () =>
        {
            await using var provider = Cli.BuildServices(connectionString);
            var entry = await change(provider.GetRequiredService<ActivityService>(), provider.GetRequiredService<IHomeCalendar>());
            if (asJson)
            {
                Cli.WriteJson(new { entryId = entry.Id, text = entry.Text, removed = entry.Removed });
            }
            else
            {
                Console.WriteLine($"{did} entry {entry.Id}.");
            }

            return 0;
        });
    }
}
