// rem_auth-test-coverage-gaps.md WI-6 (I4). Identity links are stored and
// resolved as exact (provider, subject) pairs, but sign-in resolves the
// provider part of a sub case-insensitively, so the decide must normalise the
// provider to its invariant lowercase form at link time: the same provider
// written with different casing is one link, not two, and a case variant of an
// already-linked provider is refused rather than silently duplicated.
//
// Red-first: written against the FIXED behaviour. The current decide keeps the
// provider as given, so the case-variant assertions fail until the decide
// normalises.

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

    // CA1308 is deliberate in these tests: the invariant under test IS the
    // lowercase normalisation (identity links are stored and resolved as
    // exact lowercase strings — HttpCurrentUser's own CA1308 justification).
    [Fact]
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "The invariant under test is lowercase normalisation itself — identity links are stored and matched lowercase on both write and read sides.")]
    public void LinkIdentity_normalises_the_provider_to_invariant_lowercase_in_the_emitted_event()
    {
        // WI-6 (I4): for any non-blank provider string P, the decide emits
        // IdentityLinked with the provider's invariant lowercase form — the
        // same key the sign-in path resolves against.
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
        // WI-6 (I4): P1 and P2 with P1.ToLowerInvariant() == P2.ToLowerInvariant()
        // are the same (provider, subject) key — the decide's refusal, not a
        // second link.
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
        // WI-6 (I4): the fold is invariant to the casing of the input provider
        // — the stored IdentityLink is the normalised pair.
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
