// 401/403 or no email returns null (missing profile scopes); other failures throw
// UserInfoLookupException, except caller cancellation. The HttpClient is never disposed here.

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Soarscore.Application.Auth;

namespace Soarscore.Infrastructure.Auth;

public sealed record OidcUserInfoOptions(string Domain);

public sealed class OidcUserInfoProvider(
    HttpClient http,
    OidcUserInfoOptions options,
    CallerAccessToken tokens) : IUserInfoProvider
{
    public async Task<UserInfoResult?> LookupAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tokens.Token))
        {
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://{options.Domain}/userinfo");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Token);
            using var response = await http.SendAsync(request, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UserInfoLookupException(
                    string.Create(CultureInfo.InvariantCulture, $"The identity provider answered the profile lookup with {(int)response.StatusCode} — sign-in cannot recover the email right now."));
            }

            return Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UserInfoLookupException(
                "The identity provider did not answer the profile lookup in time — sign-in cannot recover the email right now.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new UserInfoLookupException(
                "The identity provider could not be reached for the profile lookup — sign-in cannot recover the email right now.", ex);
        }
        catch (JsonException ex)
        {
            throw new UserInfoLookupException(
                "The identity provider answered the profile lookup unusably — sign-in cannot recover the email right now.", ex);
        }
    }

    // email_verified may be a JSON boolean or a "true"/"false" string; anything else is unverified
    // (fail closed).
    private static UserInfoResult Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        var email = root.TryGetProperty("email", out var emailElement)
            && emailElement.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(emailElement.GetString())
            ? emailElement.GetString()
            : null;

        var verified = root.TryGetProperty("email_verified", out var verifiedElement)
            && verifiedElement.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String => bool.TryParse(verifiedElement.GetString(), out var parsed) && parsed,
                _ => false,
            };

        var name = root.TryGetProperty("name", out var nameElement)
            && nameElement.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(nameElement.GetString())
            ? nameElement.GetString()
            : null;

        return new UserInfoResult(email, verified, name);
    }
}
