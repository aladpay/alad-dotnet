using System.Text.Json.Nodes;

namespace Alad;

/// <summary>Raised for API errors (non-2xx responses) and transport failures.</summary>
public sealed class AladException : Exception
{
    /// <summary>HTTP status code, or 0 for transport failures.</summary>
    public int StatusCode { get; }

    /// <summary>The decoded error body, if any.</summary>
    public JsonObject? Body { get; }

    /// <summary>Create an exception.</summary>
    public AladException(string message, int statusCode = 0, JsonObject? body = null, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
        Body = body;
    }
}
