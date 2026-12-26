using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vk.Core;

/// <summary>Leximi/shkrimi i vk_cad.json. Pikat ruhen si vargje [x,y] / [x,y,z].</summary>
public static class VkJson
{
    public static readonly JsonSerializerOptions Options = Make();

    static JsonSerializerOptions Make()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        o.Converters.Add(new JsonStringEnumConverter());
        o.Converters.Add(new P2Conv());
        o.Converters.Add(new P3Conv());
        return o;
    }

    public static VkProject Load(string path)
    {
        var p = JsonSerializer.Deserialize<VkProject>(File.ReadAllText(path), Options)
                ?? throw new InvalidDataException("vk_cad.json bosh: " + path);
        if (!p.Schema.StartsWith("vk-cad/1"))
            throw new InvalidDataException($"Skema e panjohur '{p.Schema}' (pritet vk-cad/1).");
        Rules.Footings.Recognise(p);
        return p;
    }

    public static void Save(VkProject p, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(p, Options));
    }

    sealed class P2Conv : JsonConverter<P2>
    {
        public override P2 Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            var v = ReadArr(ref r);
            return new P2(v.Length > 0 ? v[0] : 0, v.Length > 1 ? v[1] : 0);
        }
        public override void Write(Utf8JsonWriter w, P2 p, JsonSerializerOptions o)
        {
            w.WriteStartArray(); w.WriteNumberValue(Math.Round(p.X, 3)); w.WriteNumberValue(Math.Round(p.Y, 3)); w.WriteEndArray();
        }
    }

    sealed class P3Conv : JsonConverter<P3>
    {
        public override P3 Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            var v = ReadArr(ref r);
            return new P3(v.Length > 0 ? v[0] : 0, v.Length > 1 ? v[1] : 0, v.Length > 2 ? v[2] : 0);
        }
        public override void Write(Utf8JsonWriter w, P3 p, JsonSerializerOptions o)
        {
            w.WriteStartArray(); w.WriteNumberValue(Math.Round(p.X, 3)); w.WriteNumberValue(Math.Round(p.Y, 3)); w.WriteNumberValue(Math.Round(p.Z, 3)); w.WriteEndArray();
        }
    }

    /// <summary>Pranon [x,y,z] ose {"x":..,"y":..,"z":..}.</summary>
    static double[] ReadArr(ref Utf8JsonReader r)
    {
        var list = new List<double>(3);
        if (r.TokenType == JsonTokenType.StartArray)
        {
            while (r.Read() && r.TokenType != JsonTokenType.EndArray) list.Add(r.GetDouble());
            return list.ToArray();
        }
        if (r.TokenType == JsonTokenType.StartObject)
        {
            double x = 0, y = 0, z = 0;
            while (r.Read() && r.TokenType != JsonTokenType.EndObject)
            {
                var name = r.GetString()?.ToLowerInvariant(); r.Read();
                var v = r.GetDouble();
                if (name == "x") x = v; else if (name == "y") y = v; else if (name == "z") z = v;
            }
            return new[] { x, y, z };
        }
        throw new JsonException("Pritej pikë [x,y,z].");
    }
}
