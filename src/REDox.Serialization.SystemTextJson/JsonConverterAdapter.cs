// SPDX-FileCopyrightText: 2026 CAPCOM CO., LTD.
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace REDox.Serialization.SystemTextJson;

public sealed class JsonConverterAdapter : DataConverterFactory
{
    private readonly JsonSerializerOptions _options;

    public JsonConverterAdapter(JsonConverter converter, JsonSerializerOptions? options = null)
    {
        Converter = converter ?? throw new ArgumentNullException(nameof(converter));
        _options = options ?? JsonSerializerOptions.Default;
    }

    public JsonConverter Converter { get; }

    public override bool CanConvert(Type type)
    {
        return Converter.CanConvert(type);
    }

    public override DataConverter CreateConverter(Type type, SerializerSettings settings)
    {
        var converter = Converter;

        if (converter is JsonConverterFactory factory)
        {
            converter = factory.CreateConverter(type, _options)
                        ?? throw new InvalidOperationException(
                            $"'{factory.GetType()}' cannot create a converter for '{type}'.");
        }

        var adapterType = typeof(AdapterConverter<>).MakeGenericType(type);

        return (DataConverter)Activator.CreateInstance(adapterType, converter, _options)!;
    }

    private sealed class AdapterConverter<T> : DataConverter<T>
    {
        private static readonly JsonElementConverter s_elementConverter = new();

        private readonly JsonConverter<T> _converter;
        private readonly JsonSerializerOptions _options;

        public AdapterConverter(JsonConverter converter, JsonSerializerOptions? options = null)
        {
            _converter = converter as JsonConverter<T>
                         ?? throw new ArgumentException(
                             $"'{converter.GetType()}' is not a converter for '{typeof(T)}'.", nameof(converter));
            _options = options ?? JsonSerializerOptions.Default;
        }

        public override T ReadAsPropertyName(in DataReader reader, uint tokenId)
        {
            var propertyName = reader.ReadString(tokenId);
            var buffer = new ArrayBufferWriter<byte>();

            using (var utf8Writer = new Utf8JsonWriter(buffer))
            {
                utf8Writer.WriteStartObject();
                utf8Writer.WritePropertyName(propertyName);
                utf8Writer.WriteNullValue();
                utf8Writer.WriteEndObject();
            }

            var utf8Reader = new Utf8JsonReader(buffer.WrittenSpan);

            if (!utf8Reader.Read() || utf8Reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            if (!utf8Reader.Read() || utf8Reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException();
            }

            return _converter.ReadAsPropertyName(ref utf8Reader, typeof(T), _options);
        }

        public override void WriteAsPropertyName(DataWriter writer, T value)
        {
            if (value is null)
            {
                throw new JsonException();
            }

            var buffer = new ArrayBufferWriter<byte>();

            using (var utf8Writer = new Utf8JsonWriter(buffer))
            {
                utf8Writer.WriteStartObject();
                _converter.WriteAsPropertyName(utf8Writer, value, _options);
                utf8Writer.WriteNullValue();
                utf8Writer.WriteEndObject();
            }

            var utf8Reader = new Utf8JsonReader(buffer.WrittenSpan);

            if (!utf8Reader.Read() || utf8Reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            if (!utf8Reader.Read() || utf8Reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException();
            }

            writer.WriteString(utf8Reader.GetString() ?? throw new JsonException());
        }

        public override T? Read(in DataReader reader, uint tokenId, T? existingValue)
        {
            var token = reader.GetToken(tokenId);

            // Scalars are re-encoded into a reusable scratch buffer instead of materializing a JSON byte[].
            if (IsFastReadKind(token))
            {
                using var cache = Helper.InstanceCache<Scratch>.Get(static () => new Scratch());
                var scratch = cache.Value;

                scratch.Reset();
                WriteScalar(scratch.Writer, reader, tokenId, token);
                scratch.Writer.Flush();

                var scalarReader = new Utf8JsonReader(scratch.Buffer.WrittenSpan);

                return ReadCore(ref scalarReader);
            }

            var json = Json.JsonDocument.Encode(reader.ReadElement(tokenId));
            var utf8Reader = new Utf8JsonReader(json);

            return ReadCore(ref utf8Reader);
        }

        private T? ReadCore(ref Utf8JsonReader utf8Reader)
        {
            if (!utf8Reader.Read())
            {
                return default;
            }

            if (utf8Reader.TokenType == JsonTokenType.Null && !_converter.HandleNull)
            {
                return default;
            }

            return _converter.Read(ref utf8Reader, typeof(T), _options);
        }

        public override void Write(DataWriter writer, T? value)
        {
            if (value == null && !_converter.HandleNull)
            {
                writer.WriteNull();
                return;
            }

            using var cache = Helper.InstanceCache<Scratch>.Get(static () => new Scratch());
            var scratch = cache.Value;

            scratch.Reset();
            _converter.Write(scratch.Writer, value!, _options);
            scratch.Writer.Flush();

            if (TryWriteScalar(writer, scratch.Buffer.WrittenSpan))
            {
                return;
            }

            using var document = JsonDocument.Parse(scratch.Buffer.WrittenMemory);

            s_elementConverter.Write(writer, document.RootElement);
        }

        private static bool IsFastReadKind(DToken token)
        {
            switch (token.Kind)
            {
                case DTokenKind.String:
                case DTokenKind.Boolean:
                case DTokenKind.Null:
                    return true;
                case DTokenKind.Integer:
                    return token.Variant is DTokenVariant.Integer or DTokenVariant.IntegerUnsigned;
                default:
                    return false;
            }
        }

        private static void WriteScalar(Utf8JsonWriter utf8Writer, in DataReader reader, uint tokenId, DToken token)
        {
            switch (token.Kind)
            {
                case DTokenKind.String:
                    utf8Writer.WriteStringValue(reader.ReadUtf8String(tokenId));
                    break;
                case DTokenKind.Boolean:
                    utf8Writer.WriteBooleanValue(reader.ReadBoolean(tokenId));
                    break;
                case DTokenKind.Integer:
                    if (token.Variant == DTokenVariant.IntegerUnsigned)
                    {
                        utf8Writer.WriteNumberValue(reader.ReadUInt64(tokenId));
                    }
                    else
                    {
                        utf8Writer.WriteNumberValue(reader.ReadInt64(tokenId));
                    }

                    break;
                default:
                    utf8Writer.WriteNullValue();
                    break;
            }
        }

        // Returns false when the converter output is not a single scalar, so the caller can use the document path.
        private static bool TryWriteScalar(DataWriter writer, ReadOnlySpan<byte> json)
        {
            var utf8Reader = new Utf8JsonReader(json);

            if (!utf8Reader.Read())
            {
                return false;
            }

            var tokenType = utf8Reader.TokenType;

            if (tokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            {
                return false;
            }

            switch (tokenType)
            {
                case JsonTokenType.String:
                    if (!utf8Reader.ValueIsEscaped && !utf8Reader.HasValueSequence)
                    {
                        writer.WriteString(utf8Reader.ValueSpan);
                    }
                    else
                    {
                        writer.WriteString(utf8Reader.GetString()!);
                    }

                    break;
                case JsonTokenType.Number:
                    if (utf8Reader.TryGetInt64(out var integer))
                    {
                        writer.WriteInt64(integer);
                    }
                    else
                    {
                        writer.WriteBigNumber(utf8Reader.ValueSpan);
                    }

                    break;
                case JsonTokenType.True:
                    writer.WriteBoolean(true);
                    break;
                case JsonTokenType.False:
                    writer.WriteBoolean(false);
                    break;
                case JsonTokenType.Null:
                    writer.WriteNull();
                    break;
                default:
                    return false;
            }

            return true;
        }
    }

    /// <summary>A reusable buffer and writer pair, pooled through <see cref="Helper.InstanceCache{T}"/>.</summary>
    private sealed class Scratch : IDisposable
    {
        private const int MaxRetainedCapacity = 64 * 1024;

        public ArrayBufferWriter<byte> Buffer { get; private set; } = new();

        public Utf8JsonWriter Writer { get; }

        public Scratch()
        {
            Writer = new Utf8JsonWriter(Buffer);
        }

        public void Reset()
        {
            // Drop oversized buffers so a single large value doesn't keep the pooled instance large.
            if (Buffer.Capacity > MaxRetainedCapacity)
            {
                Buffer = new ArrayBufferWriter<byte>();
            }
            else
            {
                Buffer.ResetWrittenCount();
            }

            Writer.Reset(Buffer);
        }

        public void Dispose()
        {
            Writer.Dispose();
        }
    }
}