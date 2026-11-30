using System;
using Jint;
using Jint.Native;

namespace JipperOverlayer.Overlayer.Scripting;

internal static class PatchPrimitives
{
    private const int MaxStringLength = 4096;
    private const double MaxSafeInteger = 9007199254740991d;

    internal static bool Supports(Type type) => Kind(type) != TypeCode.Object;

    private static TypeCode Kind(Type type) => type.IsEnum ? TypeCode.Object : Type.GetTypeCode(type) switch
    {
        TypeCode.Boolean or TypeCode.Char or TypeCode.String or TypeCode.Single or TypeCode.Double
            or TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32
            or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 => Type.GetTypeCode(type),
        _ => TypeCode.Object
    };

    internal static JsValue Read(Type type, object value)
    {
        if (!Supports(type)) throw new PatchScriptException("That slot is not a supported primitive.");
        return value switch
        {
            null when type == typeof(string) => JsValue.Null,
            string s when s.Length <= MaxStringLength => JsString.Create(s),
            char c => JsString.Create(c.ToString()),
            bool b => b ? JsBoolean.True : JsBoolean.False,
            sbyte v => JsNumber.Create(v), byte v => JsNumber.Create(v),
            short v => JsNumber.Create(v), ushort v => JsNumber.Create(v),
            int v => JsNumber.Create(v), uint v => JsNumber.Create((double)v),
            long v when v >= -9007199254740991L && v <= 9007199254740991L
                => JsNumber.Create((double)v),
            ulong v when v <= 9007199254740991UL => JsNumber.Create((double)v),
            float v when Finite(v) => JsNumber.Create((double)v),
            double v when Finite(v) => JsNumber.Create(v),
            _ => throw new PatchScriptException("That value cannot be represented within the script's primitive limits.")
        };
    }

    internal static object Write(Type type, JsValue value)
    {
        if (type == typeof(bool) && value.IsBoolean()) return value.AsBoolean();
        if (type == typeof(string) && value.IsNull()) return null;
        if (value is JsString text)
        {
            if (type == typeof(string) && text.Length <= MaxStringLength) return text.AsString();
            if (type == typeof(char) && text.Length == 1) return text.AsString()[0];
        }
        if (value.IsNumber())
        {
            var number = value.AsNumber();
            if (Finite(number))
            {
                if (type == typeof(double)) return number;
                if (type == typeof(float) && Math.Abs(number) <= float.MaxValue) return (float)number;
                if (number == Math.Truncate(number) && Math.Abs(number) <= MaxSafeInteger)
                {
                    // Separate return branches keep the exact boxed CLR type; no numeric promotions.
                    switch (Kind(type))
                    {
                        case TypeCode.SByte when number is >= sbyte.MinValue and <= sbyte.MaxValue: return (sbyte)number;
                        case TypeCode.Byte when number is >= byte.MinValue and <= byte.MaxValue: return (byte)number;
                        case TypeCode.Int16 when number is >= short.MinValue and <= short.MaxValue: return (short)number;
                        case TypeCode.UInt16 when number is >= ushort.MinValue and <= ushort.MaxValue: return (ushort)number;
                        case TypeCode.Int32 when number is >= int.MinValue and <= int.MaxValue: return (int)number;
                        case TypeCode.UInt32 when number is >= uint.MinValue and <= uint.MaxValue: return (uint)number;
                        case TypeCode.Int64: return (long)number;
                        case TypeCode.UInt64 when number >= 0: return (ulong)number;
                    }
                }
            }
        }
        throw new PatchScriptException("Invalid value for " + type.Name + " (no coercion, overflow or non-finite values).");
    }

    private static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
}
