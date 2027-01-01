using System.Globalization;
using Dapper;
using LifeOs.Application.Abstractions;
using Npgsql;

namespace LifeOs.Infrastructure.Persistence;

/// <summary>Reads what an item is now, for <see cref="IParkingRepository"/> (INBOX-5).</summary>
public sealed class NpgsqlParkingRepository(NpgsqlDataSource dataSource) : IParkingRepository
{
    public async Task<ParkingState> GetAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var connection = dataSource.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleAsync<Row>(new CommandDefinition(
            StateSql, new { id = itemId, key = itemId.ToString() }, cancellationToken: cancellationToken));
        var until = DateOnly.TryParseExact(row.Until, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day : (DateOnly?)null;
        return new ParkingState(row.State, until, row.Status, row.Archived, row.Series);
    }

    private const string StateSql = """
        SELECT t.state, t.until, c.status,
               s.id IS NOT NULL AND bsk.is_archived(s.id) AS archived,
               s.id IS NOT NULL AND bsk.is_task_series(s.type, s.attributes) AS series
        FROM (SELECT @id::uuid AS id) item
        LEFT JOIN bsk.subject s ON s.id = item.id
        LEFT JOIN bsk_derived.subject_current_source c ON c.subject_id = item.id
        LEFT JOIN LATERAL (
            SELECT e.payload->>'state' AS state, e.payload->>'until' AS until
            FROM bsk.event e
            WHERE e.kind = 'triage' AND e.payload->>'item_id' = @key
            ORDER BY e.occurred_at DESC, e.recorded_at DESC, e.id DESC
            LIMIT 1
        ) t ON true;
        """;

    private sealed class Row
    {
        public string? State { get; set; }
        public string? Until { get; set; }
        public string? Status { get; set; }
        public bool Archived { get; set; }
        public bool Series { get; set; }
    }
}
