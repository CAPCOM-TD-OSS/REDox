using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace REDox.Serialization.SystemTextJson.Tests;

public class ScalarConverterAdapterTest
{
    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new GuidConverter());
        options.Converters.Add(new DurationConverter());
        options.Converters.Add(new NumberStringConverter());
        options.Converters.Add(new EscapedStringConverter());
        return options;
    }

    [Fact]
    public void ScalarConvertersMatchSystemTextJsonOnWrite()
    {
        var options = CreateOptions();
        var settings = new SystemTextJsonSerializerSettings(options);
        var rows = CreateRows();

        var expected = JsonSerializer.Serialize(rows, options);
        var actual = Json.JsonSerializer.Serialize(rows, settings);

        Assert.Equal(JsonDocument.Parse(expected).RootElement.GetRawText(),
            JsonDocument.Parse(actual).RootElement.GetRawText());
    }

    [Fact]
    public void ScalarConvertersRoundTrip()
    {
        var options = CreateOptions();
        var settings = new SystemTextJsonSerializerSettings(options);
        var rows = CreateRows();

        var json = Json.JsonSerializer.SerializeToUtf8Bytes(rows, settings);
        var result = Json.JsonSerializer.Deserialize<Row[]>(json, settings);

        Assert.NotNull(result);
        Assert.Equal(rows.Length, result!.Length);

        for (var i = 0; i < rows.Length; i++)
        {
            Assert.Equal(rows[i].Id, result[i].Id);
            Assert.Equal(rows[i].Name, result[i].Name);
            Assert.Equal(rows[i].Duration, result[i].Duration);
            Assert.Equal(rows[i].Value, result[i].Value);
            Assert.Equal(rows[i].Count, result[i].Count);
            Assert.Equal(rows[i].Text, result[i].Text);
        }
    }

    [Fact]
    public void ScalarConvertersAreReentrantSafeAcrossRepeatedCalls()
    {
        var options = CreateOptions();
        var settings = new SystemTextJsonSerializerSettings(options);
        var rows = CreateRows();

        var first = Json.JsonSerializer.Serialize(rows, settings);
        var second = Json.JsonSerializer.Serialize(rows, settings);

        Assert.Equal(first, second);
    }

    private static Row[] CreateRows()
    {
        return Enumerable.Range(0, 50).Select(index => new Row
        {
            Id = new Guid(index, 0, 0, new byte[8]),
            Name = $"Row{index}",
            Duration = TimeSpan.FromSeconds(index),
            Value = index * 1.25,
            Count = index % 2 == 0 ? index : -index,
            Text = index % 3 == 0 ? "quote\" \\ \u3042 \n" : "plain"
        }).ToArray();
    }

    public sealed class Row
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = "";

        public TimeSpan Duration { get; set; }

        public double Value { get; set; }

        public long Count { get; set; }

        public Escaped Text { get; set; }
    }

    public readonly record struct Escaped(string Value)
    {
        public static implicit operator Escaped(string value) => new(value);

        public static implicit operator string(Escaped value) => value.Value;
    }

    private sealed class GuidConverter : JsonConverter<Guid>
    {
        public override Guid Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.GetGuid();

        public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value);
    }

    private sealed class DurationConverter : JsonConverter<TimeSpan>
    {
        public override TimeSpan Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            TimeSpan.Parse(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, TimeSpan value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }

    private sealed class NumberStringConverter : JsonConverter<long>
    {
        public override long Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.GetInt64();

        public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(value);
    }

    private sealed class EscapedStringConverter : JsonConverter<Escaped>
    {
        public override Escaped Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            new(reader.GetString()!);

        public override void Write(Utf8JsonWriter writer, Escaped value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }
}
