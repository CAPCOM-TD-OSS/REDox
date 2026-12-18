// SPDX-FileCopyrightText: 2026 CAPCOM CO., LTD.
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Runtime.CompilerServices;
using REDox.Serialization;

namespace REDox;

public abstract class Serializer
{
    protected internal static TValue? DeserializeInternal<TValue>(DElement element, SerializerSettings? settings = null)
    {
        var reader = settings == null ? new DataReader(element) : new DataReader(element, settings);

        try
        {
            return reader.ReadValue<TValue>(reader.RootId, default);
        }
        catch (Exception e)
        {
            reader.HandleException(SerializationError.FailedToRead, e, null,
                reader.Settings.GetContract(typeof(TValue)), null,
                element.Id);
            return default;
        }
    }

    protected internal static object? DeserializeInternal(DElement element, Type type,
        SerializerSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(type);

        var reader = settings == null ? new DataReader(element) : new DataReader(element, settings);
        var converter = reader.Settings.GetConverter(type);

        try
        {
            return converter.ReadObject(reader, type, reader.RootId, null);
        }
        catch (Exception e)
        {
            reader.HandleException(SerializationError.FailedToRead, e, null, reader.Settings.GetContract(type), null,
                element.Id);
            return null;
        }
    }

    protected internal static TValue DeserializeToInternal<TValue>(DElement element, TValue target,
        SerializerSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        var reader = settings == null ? new DataReader(element) : new DataReader(element, settings);

        try
        {
            var result = reader.ReadValue(reader.RootId, target);

            if (result == null)
            {
                return target;
            }

            return result;
        }
        catch (Exception e)
        {
            reader.HandleException(SerializationError.FailedToRead, e, null,
                reader.Settings.GetContract(typeof(TValue)), null,
                element.Id);
            return target;
        }
    }

    protected internal static object DeserializeToInternal(DElement element, Type type, object target,
        SerializerSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(target);

        var reader = settings == null ? new DataReader(element) : new DataReader(element, settings);
        var converter = reader.Settings.GetConverter(type);

        try
        {
            var result = converter.ReadObject(reader, type, reader.RootId, target);

            if (result == null)
            {
                return target;
            }

            return result;
        }
        catch (Exception e)
        {
            reader.HandleException(SerializationError.FailedToRead, e, null, reader.Settings.GetContract(type), null,
                element.Id);
            return target;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected static DataConverter GetRootConverter<T>(SerializerSettings settings)
    {
        return settings.GetRootConverter<T>();
    }
}