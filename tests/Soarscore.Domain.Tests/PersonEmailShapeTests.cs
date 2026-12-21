using AwesomeAssertions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>The email shape check refuses a domain that starts or ends with a dot, and accepts an
/// ordinary one.</summary>
public class PersonEmailShapeTests
{
    private static Result<PersonRegistered> RegisterWith(string email) =>
        Person.Register(
            PersonId.New(),
            "Alex Pilot",
            new ContactDetails { Email = email, Phone = "021 555 0100", HomeCity = "Auckland" },
            null,
            DateTimeOffset.UtcNow);

    [Theory]
    [InlineData("alex@.example.com")]
    [InlineData("alex@example.com.")]
    [InlineData("alex@.example.com.")]
    [InlineData("alex@example")]
    [InlineData("@example.com")]
    [InlineData("a@b@example.com")]
    public void A_malformed_email_is_refused(string email)
    {
        var result = RegisterWith(email);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("person.email.invalid");
    }

    [Theory]
    [InlineData("alex@example.com")]
    [InlineData("alex@mail.example.co.nz")]
    public void A_plausible_email_is_accepted(string email)
    {
        RegisterWith(email).IsSuccess.Should().BeTrue();
    }
}
