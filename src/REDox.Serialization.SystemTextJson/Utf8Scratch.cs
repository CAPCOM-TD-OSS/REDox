// SPDX-FileCopyrightText: 2026 CAPCOM CO., LTD.
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Buffers;
using System.Text.Json;

namespace REDox.Serialization.SystemTextJson;

/// <summary>A reusable buffer and writer pair, pooled through <see cref="Helper.InstanceCache{T}"/>.</summary>
internal sealed class Utf8Scratch : IDisposable
{
    private const int MaxRetainedCapacity = 64 * 1024;

    public Utf8Scratch()
    {
        Buffer = new ArrayBufferWriter<byte>();
        Writer = new Utf8JsonWriter(Buffer);
    }

    public ArrayBufferWriter<byte> Buffer { get; private set; }

    public Utf8JsonWriter Writer { get; }

    public static Helper.InstanceCache<Utf8Scratch> Rent()
    {
        var cache = Helper.InstanceCache<Utf8Scratch>.Get(static () => new Utf8Scratch());

        cache.Value.Reset();

        return cache;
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

    /// <summary>Encodes the element as JSON into the scratch buffer and returns the written bytes.</summary>
    public ReadOnlySpan<byte> Encode(DElement element)
    {
        Json.JsonDocument.EncodeTo(element, Buffer);

        return Buffer.WrittenSpan;
    }

    public void Dispose()
    {
        Writer.Dispose();
    }
}
