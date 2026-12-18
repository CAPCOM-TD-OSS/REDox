using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace REDox.Serialization.SystemTextJson.Tests;

public class UnsupportedOptionsTest
{
    [Fact]
    public void DefaultOptionsAreAccepted()
    {
        _ = new SystemTextJsonSerializerSettings();
        _ = new SystemTextJsonSerializerSettings(null);
        _ = new SystemTextJsonSerializerSettings(new JsonSerializerOptions());
        _ = new SystemTextJsonSerializerSettings(JsonSerializerOptions.Default);
        _ = new SystemTextJsonSerializerSettings(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    [Fact]
    public void StrictPresetIsRejectedBecauseItEnablesUnsupportedOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Strict);

        Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));
    }

    [Fact]
    public void OptionsAlreadyUsedBySystemTextJsonAreAccepted()
    {
        var options = new JsonSerializerOptions();
        _ = JsonSerializer.Serialize(1, options);

        _ = new SystemTextJsonSerializerSettings(options);
    }

    [Fact]
    public void UnmodifiedDefaultResolverIsAccepted()
    {
        _ = new SystemTextJsonSerializerSettings(new JsonSerializerOptions
        {
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        });

        var combined = new JsonSerializerOptions
        {
            TypeInfoResolver = JsonTypeInfoResolver.Combine(new DefaultJsonTypeInfoResolver())
        };

        _ = new SystemTextJsonSerializerSettings(combined);
    }

    [Fact]
    public void ResolverWithModifierIsRejected()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            foreach (var property in info.Properties.Where(p => p.Name == nameof(Payload.Secret)).ToArray())
            {
                info.Properties.Remove(property);
            }
        });

        var ex = Assert.Throws<NotSupportedException>(() =>
            new SystemTextJsonSerializerSettings(new JsonSerializerOptions { TypeInfoResolver = resolver }));

        Assert.Contains(nameof(JsonSerializerOptions.TypeInfoResolver), ex.Message);
    }

    [Fact]
    public void CombinedResolverWithModifierIsRejected()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(_ => { });

        var options = new JsonSerializerOptions
        {
            TypeInfoResolver = JsonTypeInfoResolver.Combine(new DefaultJsonTypeInfoResolver(), resolver)
        };

        Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));
    }

    [Fact]
    public void ResolverChainWithModifierIsRejected()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(_ => { });

        var options = new JsonSerializerOptions();
        options.TypeInfoResolverChain.Add(resolver);

        Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));
    }

    [Fact]
    public void CustomResolverIsRejected()
    {
        var options = new JsonSerializerOptions { TypeInfoResolver = new CustomResolver() };

        Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));
    }

    [Fact]
    public void RespectNullableAnnotationsIsRejected()
    {
        var options = new JsonSerializerOptions { RespectNullableAnnotations = true };

        var ex = Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));

        Assert.Contains(nameof(JsonSerializerOptions.RespectNullableAnnotations), ex.Message);
    }

    [Fact]
    public void AllowDuplicatePropertiesFalseIsRejected()
    {
        var options = new JsonSerializerOptions { AllowDuplicateProperties = false };

        var ex = Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));

        Assert.Contains(nameof(JsonSerializerOptions.AllowDuplicateProperties), ex.Message);
    }

    [Fact]
    public void AllowOutOfOrderMetadataPropertiesIsRejected()
    {
        var options = new JsonSerializerOptions { AllowOutOfOrderMetadataProperties = true };

        var ex = Assert.Throws<NotSupportedException>(() => new SystemTextJsonSerializerSettings(options));

        Assert.Contains(nameof(JsonSerializerOptions.AllowOutOfOrderMetadataProperties), ex.Message);
    }

    public sealed class Payload
    {
        public string Name { get; set; } = "public";

        public string Secret { get; set; } = "synthetic-secret";
    }

    private sealed class CustomResolver : IJsonTypeInfoResolver
    {
        public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) => null;
    }
}
