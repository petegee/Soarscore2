using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Domain;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>A decimal in a stored event is always a JSON string, however deep or custom its converter.</summary>
public sealed class EventDecimalTests
{
    private const decimal Marker = 7654.321m;

    [Fact]
    public void Every_decimal_an_event_stores_is_written_as_a_string()
    {
        var events = typeof(IDomainEvent).Assembly.GetExportedTypes()
            .Where(type => type != typeof(IDomainEvent) && typeof(IDomainEvent).IsAssignableFrom(type))
            .ToList();
        events.Should().NotBeEmpty();

        var scan = Scan(SoarscoreEventJson.Options, events);

        scan.Decimals.Should().BeGreaterThan(5, "a scan that sees few decimals proves nothing");
        RepoScan.Report(scan.Violations).Should().BeEmpty();
    }

    [Fact]
    public void A_converter_that_writes_a_number_is_caught()
    {
        var scan = Scan(StringOptions(new EventDecimalPlantNumberConverter()), [typeof(EventDecimalPlantEvent)]);

        scan.Violations.Should().ContainSingle().Which.Should().Contain(nameof(EventDecimalPlantMoney));
    }

    [Fact]
    public void A_decimal_in_a_nested_list_is_caught()
    {
        var scan = Scan(new JsonSerializerOptions(), [typeof(EventDecimalPlantListEvent)]);

        scan.Violations.Should().ContainSingle().Which.Should().Contain("decimal");
        scan.Decimals.Should().Be(1);
    }

    [Fact]
    public void A_nullable_decimal_is_caught()
    {
        var scan = Scan(new JsonSerializerOptions(), [typeof(EventDecimalPlantNullableEvent)]);

        scan.Violations.Should().ContainSingle().Which.Should().Contain("decimal");
    }

    [Fact]
    public void A_decimal_under_a_polymorphic_base_is_found()
    {
        var scan = Scan(new JsonSerializerOptions(), [typeof(EventDecimalPlantBase)]);

        scan.Decimals.Should().Be(1);
        scan.Violations.Should().ContainSingle();
    }

    [Fact]
    public void Decimals_written_as_strings_pass()
    {
        var scan = Scan(
            StringOptions(new EventDecimalPlantStringConverter()),
            [typeof(EventDecimalPlantEvent), typeof(EventDecimalPlantListEvent), typeof(EventDecimalPlantNullableEvent), typeof(EventDecimalPlantBase)]);

        scan.Decimals.Should().BeGreaterThan(3);
        scan.Violations.Should().BeEmpty();
    }

    private static JsonSerializerOptions StringOptions(JsonConverter<EventDecimalPlantMoney> money)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new DecimalAsStringConverter());
        options.Converters.Add(money);
        return options;
    }

    private static DecimalScan Scan(JsonSerializerOptions options, IEnumerable<Type> roots)
    {
        // A copy with the reflection resolver, so the converters and conventions are the real ones.
        var walk = new DecimalWalk(new JsonSerializerOptions(options) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() });
        foreach (var root in roots)
        {
            walk.Visit(root, root.Name);
        }

        return new DecimalScan(walk.Decimals, walk.Violations);
    }

    private sealed record DecimalScan(int Decimals, IReadOnlyList<string> Violations);

    private sealed class DecimalWalk(JsonSerializerOptions options)
    {
        private readonly HashSet<Type> seen = [];

        public int Decimals { get; private set; }

        public List<string> Violations { get; } = [];

        public void Visit(Type type, string path)
        {
            if (type == typeof(decimal) || type == typeof(decimal?))
            {
                Decimals++;
                CheckDecimal(type, path);
            }
            else if (this.seen.Add(type))
            {
                VisitStructure(type, path);
            }
        }

        private void CheckDecimal(Type type, string path)
        {
            var json = JsonSerializer.Serialize(Marker, type, options);
            if (!json.StartsWith('"'))
            {
                Violations.Add($"{path} (decimal) is written as {json}, not as a string");
            }
        }

        private void VisitStructure(Type type, string path)
        {
            if (OwnConverter(type))
            {
                CheckOwnConverter(type, path);
                return;
            }

            var info = options.GetTypeInfo(type);
            foreach (var property in info.Properties)
            {
                Visit(property.PropertyType, $"{path}.{property.Name}");
            }

            foreach (var derived in info.PolymorphismOptions?.DerivedTypes ?? [])
            {
                Visit(derived.DerivedType, derived.DerivedType.Name);
            }

            if (Element(type) is { } element)
            {
                Visit(element, $"{path}[]");
            }
        }

        private bool OwnConverter(Type type) =>
            !type.IsPrimitive
            && options.GetConverter(type).GetType().Assembly.GetName().Name!.StartsWith("Soarscore", StringComparison.Ordinal);

        private void CheckOwnConverter(Type type, string path)
        {
            foreach (var instance in Samples(type))
            {
                Decimals++;
                if (WritesNumber(JsonSerializer.Serialize(instance, type, options)))
                {
                    Violations.Add($"{path} ({type.Name}) holds a decimal that its converter writes as a number");
                }
            }
        }

        private static IEnumerable<object> Samples(Type type) =>
            new[] { type }
                .Concat(type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                .Concat(type.Assembly.GetTypes().Where(candidate => candidate != type && type.IsAssignableFrom(candidate)))
                .Distinct()
                .Where(candidate => !candidate.IsAbstract)
                .SelectMany(candidate => candidate.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic))
                .Where(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == typeof(decimal)))
                .Select(constructor => constructor.Invoke([.. constructor.GetParameters().Select(Argument)]));

        private static object? Argument(ParameterInfo parameter)
        {
            var type = parameter.ParameterType;
            if (type == typeof(decimal))
            {
                return Marker;
            }

            if (type == typeof(string))
            {
                return "x";
            }

            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        private static bool WritesNumber(string json) => ContainsMarkerNumber(JsonDocument.Parse(json).RootElement);

        private static bool ContainsMarkerNumber(JsonElement element) => element.ValueKind switch
        {
            JsonValueKind.Number => element.GetDecimal() == Marker,
            JsonValueKind.Object => element.EnumerateObject().Any(property => ContainsMarkerNumber(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().Any(ContainsMarkerNumber),
            _ => false,
        };

        private static Type? Element(Type type)
        {
            if (type.IsArray)
            {
                return type.GetElementType();
            }

            var enumerable = new[] { type }.Concat(type.GetInterfaces())
                .FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            var element = enumerable?.GetGenericArguments()[0];
            return element is { IsGenericType: true } && element.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)
                ? element.GetGenericArguments()[1]
                : element;
        }
    }
}

public sealed record EventDecimalPlantMoney(decimal Amount);

public sealed class EventDecimalPlantNumberConverter : JsonConverter<EventDecimalPlantMoney>
{
    public override EventDecimalPlantMoney Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(reader.GetDecimal());

    public override void Write(Utf8JsonWriter writer, EventDecimalPlantMoney value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteNumberValue(value.Amount);
    }
}

public sealed class EventDecimalPlantStringConverter : JsonConverter<EventDecimalPlantMoney>
{
    public override EventDecimalPlantMoney Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(decimal.Parse(reader.GetString()!, CultureInfo.InvariantCulture));

    public override void Write(Utf8JsonWriter writer, EventDecimalPlantMoney value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);
        writer.WriteStringValue(value.Amount.ToString(CultureInfo.InvariantCulture));
    }
}

public sealed record EventDecimalPlantEvent(EventDecimalPlantMoney Price);

public sealed record EventDecimalPlantListedItem(decimal Weight);

public sealed record EventDecimalPlantListEvent(IReadOnlyList<EventDecimalPlantListedItem> Items);

public sealed record EventDecimalPlantNullableEvent(decimal? Bonus);

[JsonDerivedType(typeof(EventDecimalPlantDerived), "derived")]
public abstract record EventDecimalPlantBase;

public sealed record EventDecimalPlantDerived(decimal Share) : EventDecimalPlantBase;
