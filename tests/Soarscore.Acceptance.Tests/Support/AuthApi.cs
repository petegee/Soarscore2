// authentication-and-authorisation.md WI-10 — the HTTP surface the four auth
// features drive: the auth-mode factory's client with a bearer token per
// request (persona tokens never go on DefaultRequestHeaders — the client is
// shared run-wide). Every call lazily ensures the mock-mode factory exists.
// Bodies and reads use ApiClient.Options — the same serialiser options the
// server uses, so ids/enums round-trip identically.

using System.Net.Http.Json;
using System.Text;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;

namespace Soarscore.Acceptance.Tests.Support;

public static class AuthApi
{
    public static async Task<HttpResponseMessage> PostAsync(string bearer, string path, object command)
    {
        ArgumentNullException.ThrowIfNull(command);
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(command, command.GetType(), ApiClient.Options);
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Content = new ByteArrayContent(json) { Headers = { ContentType = new("application/json") } };
        request.Headers.Authorization = new("Bearer", bearer);
        return await AuthAcceptanceFixture.Client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// POST a body the test built verbatim — for a request whose shape the
    /// typed command record cannot carry (a mode string the model does not
    /// bind). Same client, token and content-type handling as PostAsync.
    /// </summary>
    public static async Task<HttpResponseMessage> PostRawJsonAsync(string bearer, string path, string json)
    {
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        request.Headers.Authorization = new("Bearer", bearer);
        return await AuthAcceptanceFixture.Client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
    }

    public static async Task<HttpResponseMessage> PostAnonymousAsync(string path, object command)
    {
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        return await AuthAcceptanceFixture.Client.PostAsJsonAsync(path, command, ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The GET counterpart of <see cref="PostAnonymousAsync"/>
    /// (ui_task-round-entries-read.md): a query with no bearer token at all,
    /// for the scenarios proving a read is closed to anonymous callers.
    /// </summary>
    public static async Task<HttpResponseMessage> GetAnonymousAsync(string path)
    {
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.RelativeOrAbsolute));
        return await AuthAcceptanceFixture.Client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
    }


    public static async Task<HttpResponseMessage> GetAsync(string bearer, string url)
    {
        return await GetAsync(bearer, new Uri(url, UriKind.RelativeOrAbsolute));
    }

    // CA1054's Uri twin of the string overload above — same read, Uri-typed;
    // the string form delegates here, so exactly one overload sends the request.
    public static async Task<HttpResponseMessage> GetAsync(string bearer, Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        await AuthAcceptanceFixture.EnsureInitializedAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new("Bearer", bearer);
        return await AuthAcceptanceFixture.Client.SendAsync(request, Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// The bearer twin of ApiClient.PostCommandAsync: POST a command, unwrap
    /// the WI-2 {value, warnings} envelope when one is present, and throw with
    /// the body when the endpoint refuses (use the Raw/ProblemTitle pair for
    /// refusals the feature must assert on).
    /// </summary>
    public static async Task<T> PostCommandAsync<T>(string bearer, string path, object command)
    {
        var response = await PostAsync(bearer, path, command);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"{path} returned {(int)response.StatusCode} {response.StatusCode}: {await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken)}");
        }

        var body = await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken);
        using var document = System.Text.Json.JsonDocument.Parse(body);
        return document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
            && document.RootElement.TryGetProperty("warnings", out _)
                ? System.Text.Json.JsonSerializer.Deserialize<T>(
                    document.RootElement.GetProperty("value").GetRawText(), ApiClient.Options)!
                : System.Text.Json.JsonSerializer.Deserialize<T>(body, ApiClient.Options)!;
    }

    /// <summary>
    /// The typed read of a 200 body, through the server's own options. Reads
    /// the body as a string first — ReadAsStringAsync caches, so a response a
    /// step already inspected can be read again by its Then.
    /// </summary>
    public static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return System.Text.Json.JsonSerializer.Deserialize<T>(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken), ApiClient.Options)!;
    }

    /// <summary>The ProblemDetails title — where the refusal code surfaces (the house pattern).</summary>
    public static async Task<string> ProblemTitleAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
        return document.RootElement.GetProperty("title").GetString()!;
    }

    /// <summary>
    /// The group id for (round, taskRound 1, group) of the scenario's
    /// competition — the same resolution CapturingAScoreSteps performs, minus
    /// the caching this feature's short scenarios do not need.
    /// </summary>
    public static async Task<GroupId> ResolveGroupIdAsync(string bearer, Guid competitionId, int roundOrdinal, int groupOrdinal)
    {
        var view = await ReadAsync<CompetitionView>(await GetAsync(
            bearer, new Uri($"/competition?id={competitionId}", UriKind.RelativeOrAbsolute)));
        var phase = view.Competition.Phases.Single();
        var round = phase.Rounds.Single(r => r.Ordinal == roundOrdinal);
        return round.TaskRounds.Single().Groups.Single(g => g.Ordinal == groupOrdinal).Id;
    }
}
