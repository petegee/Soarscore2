// Sign-in resolves a sub's provider case-insensitively, so linking normalises the provider to
// invariant lowercase: casing variants are one link, and a second is refused.

using System.Diagnostics.CodeAnalysis;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Domain.Tests;

public class PersonLinkIdentityCaseTests
{
    private static readonly ContactDetails SampleContact = new()
    {
        Email = "pilot@example.com",
        Phone = "021 555 0100",
        HomeCity = "Auckland",
    };

    private static readonly ClubAffiliation SampleClub = new()
    {
        ClubName = "Auckland Soaring Club",
        MembershipNumber = "ASC-001",
    };

    private static Person Registered() =>
        Person.Create(new PersonRegistered(PersonId.New(), "Alex Pilot", SampleContact, SampleClub, DateTimeOffset.UtcNow));

    // CA1308 is deliberate: lowercase normalisation is the invariant under test.
    [Fact]
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The invariant under test is lowercase normalisation itself — identity links are stored and matched lowercase on both write and read sides.")]
    public void LinkIdentity_normalises_the_provider_to_invariant_lowercase_in_the_emitted_event()
    {
        // Any non-blank provider is emitted in invariant lowercase, the key sign-in resolves.
        Gen.String.Sample(provider =>
        {
            if (string.IsNullOrWhiteSpace(provider))
            {
                return;                       // blank is the decide's person.identity.blank refusal, not a case variant
            }

            var person = Registered();
            const string subject = "auth0|12345";
            var at = DateTimeOffset.UtcNow;

            var result = person.LinkIdentity(provider, subject, at);

            result.IsSuccess.Should().BeTrue();
            result.Value!.Provider.Should().Be(provider.ToLowerInvariant());
        });
    }

    [Fact]
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The invariant under test is lowercase normalisation itself — identity links are stored and matched lowercase on both write and read sides.")]
    public void LinkIdentity_of_a_case_variant_of_an_already_linked_provider_is_refused()
    {
        // Providers differing only in case are the same key: a refusal, not a second link.
        Gen.String.Sample(provider =>
        {
            if (provider.Length == 0
                || string.Equals(provider, provider.ToLowerInvariant(), StringComparison.Ordinal))
            {
                return;                       // needs a case variant to be interesting
            }

            var person = Registered();
            const string subject = "auth0|12345";
            var at = DateTimeOffset.UtcNow;

            var first = person.LinkIdentity(provider, subject, at);
            first.IsSuccess.Should().BeTrue();
            person = person.Apply(first.Value!);

            var variant = string.Equals(provider, provider.ToUpperInvariant(), StringComparison.Ordinal)
                ? provider.ToLowerInvariant()
                : provider.ToUpperInvariant();

            var second = person.LinkIdentity(variant, subject, at);

            second.IsSuccess.Should().BeFalse();
            second.Code.Should().Be("person.identityAlreadyLinked");
        });
    }

    [Fact]
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The invariant under test is lowercase normalisation itself — identity links are stored and matched lowercase on both write and read sides.")]
    public void The_folded_identities_carry_the_lowercase_provider()
    {
        // The stored IdentityLink is the normalised pair whatever the input casing.
        Gen.String.Sample(provider =>
        {
            if (string.IsNullOrWhiteSpace(provider))
            {
                return;
            }

            var person = Registered();
            const string subject = "auth0|12345";
            var at = DateTimeOffset.UtcNow;

            person = person.Apply(person.LinkIdentity(provider, subject, at).Value!);

            person.Identities.Should().ContainSingle();
            person.Identities[0].Provider.Should().Be(provider.ToLowerInvariant());
            person.Identities[0].Subject.Should().Be(subject);
        });
    }
}
