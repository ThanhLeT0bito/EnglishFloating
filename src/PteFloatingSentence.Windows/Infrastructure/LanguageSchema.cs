namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>Response schemas whose field names depend on the learner's language. Fields keep the order given.</summary>
internal static class LanguageSchema
{
    public static readonly object Text = new { type = "STRING" };

    public static object Object(params (string Name, object Schema)[] fields) =>
        Object(fields, fields.Select(field => field.Name).ToArray());

    public static object Object((string Name, object Schema)[] fields, string[] required)
    {
        var properties = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, schema) in fields)
            properties.Add(name, schema);
        return new { type = "OBJECT", properties, required };
    }

    public static object List(object items) => new { type = "ARRAY", items };
}
