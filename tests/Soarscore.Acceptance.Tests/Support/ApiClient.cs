// kanban/completed/capture-a-score-steel-thread-plan.md WI-13. A thin wrapper over
// HttpClient/System.Net.Http.Json so every step definition serialises and
// deserialises with the SAME JsonSerializerOptions the real Api uses for
// every request and response — Composition.cs's ConfigureHttpJsonOptions
// installs ClassDefinitionIngestion.Options's enum/NumberOrParam/FlagOrParam
// converters onto the app's global JSON options, not onto one endpoint, so a
// client using anything else (plain camelCase STJ defaults, say) would
// disagree with the server on how a MeasuredKind or a ClassDefinition's
// polymorphic ScoreTerm hierarchy round-trips.

using System.Net.Http.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.Competitions;

namespace Soarscore.Acceptance.Tests.Support;

public static class ApiClient
{
    /// <summary>What every request body is written with and every response body is read with — see this file's header.</summary>
    public static System.Text.Json.JsonSerializerOptions Options => ClassDefinitionIngestion.Options;

    /// <summary>
    /// POST a command, unwrapping the WI-2 {value, warnings} envelope when the
    /// endpoint returns one (a 200 with advisories carries the value beside the
    /// warnings; empty advisories return the value bare). Warnings are
    /// discarded here — use <see cref="PostCommandWithWarningsAsync{TResult}"/>
    /// when the test must assert on them.
    /// </summary>
    public static async Task<TResult> PostCommandAsync<TResult>(HttpClient client, string path, object command)
    {
        var (value, _) = await PostCommandWithWarningsAsync<TResult>(client, path, command);
        return value;
    }

    /// <summary>
    /// POST a command, returning the value plus any advisory warnings carried
    /// in the WI-2 {value, warnings} envelope (empty when the endpoint returned
    /// the value bare).
    /// </summary>
    public static async Task<(TResult Value, IReadOnlyList<Advisory> Warnings)> PostCommandWithWarningsAsync<TResult>(
        HttpClient client, string path, object command)
    {
        var response = await client.PostAsJsonAsync(path, command, Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await EnsureSuccessAsync(response, path);
        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
        using var document = System.Text.Json.JsonDocument.Parse(body);
        if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
            && document.RootElement.TryGetProperty("warnings", out var warningsElement))
        {
            var value = System.Text.Json.JsonSerializer.Deserialize<TResult>(
                document.RootElement.GetProperty("value").GetRawText(), Options)!;
            var warnings = System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Advisory>>(
                warningsElement.GetRawText(), Options) ?? [];
            return (value, warnings);
        }

        return (System.Text.Json.JsonSerializer.Deserialize<TResult>(body, Options)!, []);
    }

    public static async Task<HttpResponseMessage> PostCommandRawAsync(HttpClient client, string path, object command) =>
        await client.PostAsJsonAsync(path, command, Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);

    public static async Task<TResult> GetAsync<TResult>(HttpClient client, string url)
    {
        ArgumentNullException.ThrowIfNull(client);
        return await GetAsync<TResult>(client, new Uri(url, UriKind.RelativeOrAbsolute));
    }

    // CA1054's Uri twin of the string overload above — same read, Uri-typed.
    // The string form stays the shape every caller passes (interpolated
    // relative paths against the client's base address) and delegates here, so
    // exactly one overload issues the HttpClient call.
    public static async Task<TResult> GetAsync<TResult>(HttpClient client, Uri url)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(url);
        var response = await client.GetAsync(url, Xunit.TestContext.Current.CancellationToken);
        await EnsureSuccessAsync(response, url.ToString());
        return (await response.Content.ReadFromJsonAsync<TResult>(Options, cancellationToken: Xunit.TestContext.Current.CancellationToken))!;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string path)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
            throw new InvalidOperationException(
                $"{path} returned {(int)response.StatusCode} {response.StatusCode}: {body}");
        }
    }
}
