using System.Diagnostics.CodeAnalysis;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Domain.Tests;

// Emails are stored in one case-insensitive form, lowercase. The generator
// builds plausible ASCII addresses from letters of both cases, digits and
// ._- so it reaches already-lowercase, all-uppercase and mixed-case inputs.
[SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
    Justification = "The invariant under test is lowercase normalisation itself.")]
public class PersonEmailNormalisationPropertyTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);

    private static readonly Gen<string> Part =
        Gen.Char["abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-"]
            .Array[1, 12]
            .Select(chars => new string(chars));

    private static readonly Gen<string> Email =
        Gen.Select(Part, Part, Part, (local, domain, tld) => $"{local}@d{domain}x.{tld}z");

    [Fact]
    public void Register_emits_the_email_lowercased_and_deciding_twice_agrees()
    {
        Email.Sample(email =>
        {
            var contact = new ContactDetails { Email = email };

            var first = Person.Register(PersonId.New(), "Aroha Pilot", contact, null, At);
            var second = Person.Register(PersonId.New(), "Aroha Pilot", contact, null, At);

            first.IsSuccess.Should().BeTrue();
            first.Value!.Contact.Email.Should().Be(email.ToLowerInvariant());
            second.Value!.Contact.Email.Should().Be(first.Value.Contact.Email);
        });
    }

    [Fact]
    public void ChangeContactDetails_emits_the_email_lowercased_and_deciding_twice_agrees()
    {
        Email.Sample(email =>
        {
            var contact = new ContactDetails { Email = email };

            var first = Person.ChangeContactDetails(contact, At);
            var second = Person.ChangeContactDetails(contact, At);

            first.IsSuccess.Should().BeTrue();
            first.Value!.Contact.Email.Should().Be(email.ToLowerInvariant());
            second.Value!.Contact.Email.Should().Be(first.Value.Contact.Email);
        });
    }

    [Fact]
    public void NormaliseEmail_is_the_lowercase_form_and_idempotent()
    {
        Email.Sample(email =>
        {
            var once = Person.NormaliseEmail(email);

            once.Should().Be(email.ToLowerInvariant());
            Person.NormaliseEmail(once).Should().Be(once);
        });
    }
}
