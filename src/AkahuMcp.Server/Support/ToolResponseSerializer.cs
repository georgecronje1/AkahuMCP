using System.Text.Json;

namespace AkahuMcp.Server.Support;

internal static class ToolResponseSerializer
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, SerializerOptions);
    }

    public static string SerializeError(string message)
    {
        return Serialize(new { success = false, error = message });
    }
}
