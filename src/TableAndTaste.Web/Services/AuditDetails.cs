using System.Text.Json;

namespace TableAndTaste.Web.Services;

public static class AuditDetails
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(object value) => JsonSerializer.Serialize(value, Options);
}

