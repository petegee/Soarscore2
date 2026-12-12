// The one acceptance write the typed append cannot make: a mode name the model no longer binds reaches a store only as raw
// bytes. The event row and its read-model summary are patched in one transaction; each patch must hit exactly one row.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;
using Npgsql;
using Soarscore.Infrastructure;

namespace Soarscore.Acceptance.Tests.Support;

public static class StoredEventPatch
{
    /// <summary>
    /// Overwrites the stored mode string (the member name the typed append wrote, with the name the store holds instead) in the
    /// capture-policy event row and read-model summary of one stream, in one transaction, for the given backend.
    /// </summary>
    public static async Task OverwriteCapturePolicyModeAsync(
        string connectionString, SoarscoreStore store, Guid streamId, string storedMode, string storedAs,
        CancellationToken cancellationToken)
    {
        switch (store)
        {
            case SoarscoreStore.Sqlite:
                {
                    // Fisher/SQLite: event rows in fi_events keyed by text stream id and event-type alias;
                    // document rows in fi_doc_<alias> keyed by the document data.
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
