using System;
using System.Collections.Generic;
using System.Text;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Tests.Data;

public class JsonReaderTests
{
    [Test]
    public void Parses_primitives()
    {
        Assert.That(JsonReader.Parse("null").Kind, Is.EqualTo(JsonKind.Null));
        Assert.That(JsonReader.Parse("true").AsBool(), Is.True);
        Assert.That(JsonReader.Parse("false").AsBool(), Is.False);
        Assert.That(JsonReader.Parse("-12.5e2").AsNumber(), Is.EqualTo(-1250.0));
        Assert.That(JsonReader.Parse("0").AsNumber(), Is.EqualTo(0.0));
        Assert.That(JsonReader.Parse("\"hi\"").AsString(), Is.EqualTo("hi"));
    }

    [Test]
    public void Parses_nested_objects_and_arrays_keeping_property_order()
    {
        JsonValue v = JsonReader.Parse(" { \"b\": [1, 2, {\"c\": null}], \"a\": {\"x\": true} } ");

        Assert.That(v.Kind, Is.EqualTo(JsonKind.Object));
        Assert.That(v.PropertyNames, Is.EqualTo(new[] { "b", "a" }));
        Assert.That(v["b"].Items.Count, Is.EqualTo(3));
        Assert.That(v["b"].Items[1].AsNumber(), Is.EqualTo(2.0));
        Assert.That(v["b"].Items[2]["c"].Kind, Is.EqualTo(JsonKind.Null));
        Assert.That(v["a"]["x"].AsBool(), Is.True);
    }

    [Test]
    public void Decodes_string_escapes_including_surrogate_pairs()
    {
        JsonValue v = JsonReader.Parse("\"q\\\" b\\\\ s\\/ n\\n t\\t u\\u00e9 \\ud83d\\ude00\"");
        Assert.That(v.AsString(), Is.EqualTo("q\" b\\ s/ n\n t\t u\u00e9 \U0001F600"));
    }

    [Test]
    public void TryGet_and_missing_properties()
    {
        JsonValue v = JsonReader.Parse("{\"a\": 1}");
        Assert.That(v.TryGet("a", out JsonValue? a), Is.True);
        Assert.That(a!.AsNumber(), Is.EqualTo(1.0));
        Assert.That(v.TryGet("missing", out _), Is.False);
        Assert.Throws<JsonException>(() => _ = v["missing"]);
    }

    [Test]
    public void Wrong_type_access_throws_with_a_clear_message()
    {
        var ex = Assert.Throws<JsonException>(() => JsonReader.Parse("\"text\"").AsNumber());
        Assert.That(ex!.Message, Does.Contain("String").And.Contain("Number"));
    }

    [TestCase("", TestName = "empty")]
    [TestCase("{", TestName = "unclosed object")]
    [TestCase("[1, 2,]", TestName = "trailing comma in array")]
    [TestCase("{\"a\": 1,}", TestName = "trailing comma in object")]
    [TestCase("\"abc", TestName = "unterminated string")]
    [TestCase("01", TestName = "leading zero")]
    [TestCase("1.", TestName = "missing fraction digits")]
    [TestCase("-", TestName = "lone minus")]
    [TestCase("tru", TestName = "bad literal")]
    [TestCase("{a: 1}", TestName = "unquoted key")]
    [TestCase("{\"a\": 1} x", TestName = "trailing garbage")]
    [TestCase("{\"a\": 1, \"a\": 2}", TestName = "duplicate key")]
    [TestCase("\"bad \\x escape\"", TestName = "bad escape")]
    [TestCase("\"tab\tinside\"", TestName = "raw control character")]
    [TestCase("NaN", TestName = "NaN")]
    public void Rejects_invalid_json(string text)
    {
        Assert.Throws<JsonException>(() => JsonReader.Parse(text));
    }

    [Test]
    public void Error_reports_line_and_column()
    {
        var ex = Assert.Throws<JsonException>(() => JsonReader.Parse("{\n  \"a\": tru\n}"));
        Assert.That(ex!.Message, Does.Contain("line 2"));
    }

    [Test]
    public void Rejects_absurd_nesting()
    {
        string deep = new string('[', 200) + new string(']', 200);
        Assert.Throws<JsonException>(() => JsonReader.Parse(deep));
    }

    [Test]
    public void Numbers_ignore_the_machine_culture()
    {
        var saved = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("da-DK");
            Assert.That(JsonReader.Parse("1.5").AsNumber(), Is.EqualTo(1.5));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = saved;
        }
    }

    [Test]
    public void Agrees_with_System_Text_Json_on_random_documents()
    {
        var rng = new Pcg32(21, 21);
        for (int doc = 0; doc < 300; doc++)
        {
            string text = RandomJson(rng, depth: 0);
            using var reference = System.Text.Json.JsonDocument.Parse(text);
            JsonValue ours = JsonReader.Parse(text);
            AssertSame(reference.RootElement, ours, $"document {doc}: {text}");
        }
    }

    private static string RandomJson(Pcg32 rng, int depth)
    {
        int kind = depth > 3 ? rng.NextInt(4) : rng.NextInt(6);
        switch (kind)
        {
            case 0: return "null";
            case 1: return rng.NextInt(2) == 0 ? "true" : "false";
            case 2:
                return (rng.Range(-1e6f, 1e6f)).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            case 3:
            {
                var sb = new StringBuilder();
                int len = rng.NextInt(8);
                for (int i = 0; i < len; i++) sb.Append((char)(rng.NextInt(0x2FF) + 0x20));
                return System.Text.Json.JsonSerializer.Serialize(sb.ToString());
            }
            case 4:
            {
                var parts = new List<string>();
                int n = rng.NextInt(4);
                for (int i = 0; i < n; i++) parts.Add(RandomJson(rng, depth + 1));
                return "[" + string.Join(", ", parts) + "]";
            }
            default:
            {
                var parts = new List<string>();
                int n = rng.NextInt(4);
                for (int i = 0; i < n; i++) parts.Add($"\"k{i}\": {RandomJson(rng, depth + 1)}");
                return "{" + string.Join(", ", parts) + "}";
            }
        }
    }

    private static void AssertSame(System.Text.Json.JsonElement expected, JsonValue actual, string where)
    {
        switch (expected.ValueKind)
        {
            case System.Text.Json.JsonValueKind.Null:
                Assert.That(actual.Kind, Is.EqualTo(JsonKind.Null), where); break;
            case System.Text.Json.JsonValueKind.True:
            case System.Text.Json.JsonValueKind.False:
                Assert.That(actual.AsBool(), Is.EqualTo(expected.GetBoolean()), where); break;
            case System.Text.Json.JsonValueKind.Number:
                Assert.That(actual.AsNumber(), Is.EqualTo(expected.GetDouble()), where); break;
            case System.Text.Json.JsonValueKind.String:
                Assert.That(actual.AsString(), Is.EqualTo(expected.GetString()), where); break;
            case System.Text.Json.JsonValueKind.Array:
                Assert.That(actual.Items.Count, Is.EqualTo(expected.GetArrayLength()), where);
                int i = 0;
                foreach (var item in expected.EnumerateArray()) AssertSame(item, actual.Items[i++], where);
                break;
            case System.Text.Json.JsonValueKind.Object:
                foreach (var prop in expected.EnumerateObject()) AssertSame(prop.Value, actual[prop.Name], where);
                break;
        }
    }
}
