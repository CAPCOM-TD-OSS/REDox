using System;
using System.Text.Json;

namespace REDox.Serialization.SystemTextJson.Tests;

public class RequiredConstructorParametersTest
{
    private static readonly JsonSerializerOptions Strict = new() { RespectRequiredConstructorParameters = true };

    private static T? Redox<T>(string json, JsonSerializerOptions? options = null)
    {
        return Json.JsonSerializer.Deserialize<T>(json, new SystemTextJsonSerializerSettings(options ?? Strict));
    }

    public sealed record RequiredRequest(string Name);

    public sealed class MixedParameters
    {
        public MixedParameters(int x, int y = 5)
        {
            X = x;
            Y = y;
        }

        public int X { get; }

        public int Y { get; }
    }

    public sealed class NullableParameter
    {
        public NullableParameter(string? name)
        {
            Name = name;
        }

        public string? Name { get; }
    }

    public sealed class WithSetter
    {
        public WithSetter(int id)
        {
            Id = id;
        }

        public int Id { get; }

        public string? Label { get; set; }
    }

    [Fact]
    public void MissingConstructorParameterThrows()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RequiredRequest>("{}", Strict));
        Assert.ThrowsAny<Exception>(() => Redox<RequiredRequest>("{}"));
    }

    [Fact]
    public void MissingConstructorParameterIsAcceptedByDefault()
    {
        Assert.NotNull(JsonSerializer.Deserialize<RequiredRequest>("{}"));
        Assert.NotNull(Redox<RequiredRequest>("{}", new JsonSerializerOptions()));
    }

    [Fact]
    public void PresentConstructorParameterIsAccepted()
    {
        Assert.Equal(JsonSerializer.Deserialize<RequiredRequest>("{\"Name\":\"a\"}", Strict),
            Redox<RequiredRequest>("{\"Name\":\"a\"}"));
    }

    [Fact]
    public void ConstructorParameterMatchesCaseInsensitivelyWhenConfigured()
    {
        var options = new JsonSerializerOptions
        {
            RespectRequiredConstructorParameters = true,
            PropertyNameCaseInsensitive = true
        };

        Assert.Equal(JsonSerializer.Deserialize<RequiredRequest>("{\"name\":\"a\"}", options),
            Redox<RequiredRequest>("{\"name\":\"a\"}", options));
    }

    [Fact]
    public void ParameterWithDefaultValueIsOptional()
    {
        var actual = Redox<MixedParameters>("{\"X\":1}");

        Assert.Equal(1, actual!.X);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MixedParameters>("{\"Y\":1}", Strict));
        Assert.ThrowsAny<Exception>(() => Redox<MixedParameters>("{\"Y\":1}"));
    }

    [Fact]
    public void NullableParameterWithoutDefaultIsStillRequired()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<NullableParameter>("{}", Strict));
        Assert.ThrowsAny<Exception>(() => Redox<NullableParameter>("{}"));
    }

    [Fact]
    public void NonConstructorPropertiesRemainOptional()
    {
        var expected = JsonSerializer.Deserialize<WithSetter>("{\"Id\":1}", Strict);
        var actual = Redox<WithSetter>("{\"Id\":1}");

        Assert.Equal(expected!.Id, actual!.Id);
        Assert.Null(actual.Label);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WithSetter>("{\"Label\":\"a\"}", Strict));
        Assert.ThrowsAny<Exception>(() => Redox<WithSetter>("{\"Label\":\"a\"}"));
    }
}
