using System.Globalization;
using System.Numerics;

namespace WW.Content.Bsp;

/// <summary>Parses the Quake entity text (<c>{ "key" "value" ... }</c> blocks) into typed entities.</summary>
// orig: SetRuntimeEntities_ (bspfile.c) and COM_Parse_ (bspfile.c)
internal static class BspEntityParser
{
    /// <summary>Splits the text into entity blocks and extracts the light and door entities.</summary>
    public static (IReadOnlyList<BspEntity> All, IReadOnlyList<BspLightEntity> Lights, IReadOnlyList<BspDoorEntity> Doors) Parse(string text)
    {
        var all = new List<BspEntity>();
        var lights = new List<BspLightEntity>();
        var doors = new List<BspDoorEntity>();
        var tokens = Tokenize(text);
        for (var i = 0; i < tokens.Count;)
        {
            if (tokens[i] != "{")
            {
                throw new ContentFormatException($"BSP entities: expected an opening brace, found '{tokens[i]}'");
            }
            i++;
            var props = new Dictionary<string, string>();
            while (i < tokens.Count && tokens[i] != "}")
            {
                if (i + 1 >= tokens.Count)
                {
                    throw new ContentFormatException("BSP entities: key without value");
                }
                props[tokens[i]] = tokens[i + 1];
                i += 2;
            }
            if (i >= tokens.Count)
            {
                throw new ContentFormatException("BSP entities: block not closed");
            }
            i++; // the closing brace
            var entity = new BspEntity(props.GetValueOrDefault("classname", ""), props);
            all.Add(entity);
            switch (entity.ClassName)
            {
                case "light":
                    lights.Add(ToLight(props));
                    break;
                case "func_door":
                    doors.Add(ToDoor(props));
                    break;
            }
        }
        return (all, lights, doors);
    }

    /// <summary>Quoted strings are one token each; braces are tokens of their own.</summary>
    private static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '{' or '}')
            {
                tokens.Add(c.ToString());
            }
            else if (c == '"')
            {
                var end = text.IndexOf('"', i + 1);
                if (end < 0)
                {
                    throw new ContentFormatException("BSP entities: unterminated string");
                }
                tokens.Add(text.Substring(i + 1, end - i - 1));
                i = end;
            }
            else if (!char.IsWhiteSpace(c))
            {
                throw new ContentFormatException($"BSP entities: unexpected character '{c}'");
            }
        }
        return tokens;
    }

    private static BspLightEntity ToLight(Dictionary<string, string> p)
    {
        var origin = Required(p, "origin").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (origin.Length != 3)
        {
            throw new ContentFormatException("BSP entities: light origin needs 3 numbers");
        }
        return new BspLightEntity(new Vector3(Float(origin[0]), Float(origin[1]), Float(origin[2])), Int(p, "d6light"), Int(p, "d6entid"));
    }

    private static BspDoorEntity ToDoor(Dictionary<string, string> p)
    {
        var model = Required(p, "model");
        if (!model.StartsWith('*'))
        {
            throw new ContentFormatException($"BSP entities: door model '{model}' is not '*n'");
        }
        return new BspDoorEntity(
            int.Parse(model.AsSpan(1), CultureInfo.InvariantCulture),
            (BspDoorKind)Int(p, "d6type"),
            Int(p, "d6axis"),
            Float(Required(p, "d6maxmove")),
            Int(p, "d6rotx"), Int(p, "d6roty"), Int(p, "d6rotz"),
            Int(p, "d6flags"), Int(p, "d6entid"),
            p.GetValueOrDefault("d6string"));
    }

    private static string Required(Dictionary<string, string> p, string key) =>
        p.TryGetValue(key, out var v) ? v : throw new ContentFormatException($"BSP entities: missing key '{key}'");

    private static int Int(Dictionary<string, string> p, string key) =>
        int.TryParse(Required(p, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)
            ? v : throw new ContentFormatException($"BSP entities: '{key}' is not an integer");

    private static float Float(string s) =>
        float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v : throw new ContentFormatException($"BSP entities: '{s}' is not a number");
}
