// Serialises with the Api's own JsonSerializerOptions: its enum, NumberOrParam and
// ScoreTerm converters are global, and plain defaults would disagree.

using System.Net.Http.Json;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.Competitions;

namespace Soarscore.Acceptance.Tests.Support;

public static class ApiClient
{
    /// <summary>What every request body is written with and every response body is read with — see this file's header.</summary>
    public static System.Text.Json.JsonSerializerOptions Options => ClassDefinitionIngestion.Options;

    /// <summary>
    /// POSTs a command, unwrapping a {value, warnings} envelope and discarding warnings.
    /// </summary>
    public static async Task<TResult> PostCommandAsync<TResult>(HttpClient client, string path, object command)
    {
        var (value, _) = await PostCommandWithWarningsAsync<TResult>(client, path, command);
        return value;
    }

    /// <summary>
    /// POSTs a command, returning the value and any advisory warnings (empty when bare).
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

    // CA1054's Uri twin: the string overload delegates here, so one place issues the call.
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
