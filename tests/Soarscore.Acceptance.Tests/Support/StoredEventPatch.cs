// The one acceptance write the typed event append cannot make: the store's
// converters write enum member names, so a configuration whose mode name the
// model no longer binds reaches a store only as raw bytes — the shape a store
// predating the removal holds. The capture-policy event row and the
// read-model summary that folded it are patched in one transaction, so both
// of the store's deserialisation paths read the same bytes. Each patch must
// touch exactly its one row: a wrong table, column or value fails loudly
// here, never as a quietly passing scenario.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;
using Npgsql;
using Soarscore.Infrastructure;

namespace Soarscore.Acceptance.Tests.Support;

public static class StoredEventPatch
{
    /// <summary>
    /// Overwrites the mode string in the stored capture-policy configuration's
    /// raw bytes — its event row and its read-model summary — in one
    /// transaction.
    /// </summary>
    /// <param name="connectionString">The store's own connection string.</param>
    /// <param name="store">Which backend's row shape and table names to patch.</param>
    /// <param name="streamId">The stream whose capture-policy configuration is patched.</param>
    /// <param name="storedMode">The member name the typed append wrote, and the only replace target.</param>
    /// <param name="storedAs">The name the store holds instead — one that no longer binds.</param>
    /// <param name="cancellationToken">The test run's cancellation token.</param>
    public static async Task OverwriteCapturePolicyModeAsync(
        string connectionString, SoarscoreStore store, Guid streamId, string storedMode, string storedAs,
        CancellationToken cancellationToken)
    {
        switch (store)
        {
            case SoarscoreStore.Sqlite:
                {
                    // Fisher/SQLite: event rows in fi_events keyed by the text
                    // stream id and the event-type alias; document rows in
                    // fi_doc_<alias> keyed by the document data.
                    const string eventRows = """
                        UPDATE fi_events SET data = replace(data, @storedMode, @storedAs)
                        WHERE stream_id = @streamId AND type = 'capturePolicyConfigured'
                        """;
                    const string summaryRows = """
                        UPDATE fi_doc_competitionsummary SET data = replace(data, @storedMode, @storedAs)
                        WHERE data LIKE '%' || @streamId || '%'
                        """;
                    await using var connection = new SqliteConnection(connectionString);
                    await connection.OpenAsync(cancellationToken);
                    await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                    var eventCount = await ExecuteAsync(
                        connection, transaction, eventRows, streamId.ToString(), storedMode, storedAs, cancellationToken);
                    var summaryCount = await ExecuteAsync(
                        connection, transaction, summaryRows, streamId.ToString(), storedMode, storedAs, cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    RequireOneRowEach(eventCount, summaryCount);
                    break;
                }

            case SoarscoreStore.Postgres:
                {
                    // Marten/PostgreSQL: the same two rows, jsonb data and the
                    // uuid stream id; the tables are Marten's fixed mt_ names.
                    const string eventRows = """
                        UPDATE mt_events SET data = replace(data::text, @storedMode, @storedAs)::jsonb
                        WHERE stream_id = @streamId AND type = 'capturePolicyConfigured'
                        """;
                    const string summaryRows = """
                        UPDATE mt_doc_competitionsummary SET data = replace(data::text, @storedMode, @storedAs)::jsonb
                        WHERE data::text LIKE '%' || @streamId::text || '%'
                        """;
                    await using var connection = new NpgsqlConnection(connectionString);
                    await connection.OpenAsync(cancellationToken);
                    await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                    var eventCount = await ExecuteAsync(
                        connection, transaction, eventRows, streamId, storedMode, storedAs, cancellationToken);
                    var summaryCount = await ExecuteAsync(
                        connection, transaction, summaryRows, streamId, storedMode, storedAs, cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    RequireOneRowEach(eventCount, summaryCount);
                    break;
                }

            default:
                throw new InvalidOperationException($"Unknown Soarscore store '{store}'.");
        }
    }

    private static void RequireOneRowEach(int eventCount, int summaryCount)
    {
        if (eventCount != 1 || summaryCount != 1)
        {
            throw new InvalidOperationException(
                $"The stored-mode patch must touch exactly one event row and one summary row, touched {eventCount} and {summaryCount}.");
        }
    }

    [SuppressMessage(
        "Quality", "CA2100:Review if the query string passed to string DbCommand.CommandText",
        Justification = "Both command texts are compile-time constants declared at the call site — no user input reaches them; only the parameter VALUES are bound.")]
    private static async Task<int> ExecuteAsync(
        System.Data.Common.DbConnection connection,
        System.Data.Common.DbTransaction transaction,
        string commandText,
        object streamId, string storedMode, string storedAs,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = commandText;
        Bind(command, "@streamId", streamId);
        Bind(command, "@storedMode", storedMode);
        Bind(command, "@storedAs", storedAs);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void Bind(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
