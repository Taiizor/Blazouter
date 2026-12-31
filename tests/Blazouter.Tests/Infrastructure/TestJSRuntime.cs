using Microsoft.JSInterop;
using System.Text.Json;

namespace Blazouter.Tests.Infrastructure
{
    /// <summary>
    /// Records JavaScript calls and answers them with a fixed result, which it deserializes in the same way as Blazor.
    /// </summary>
    public sealed class TestJSRuntime(string json = "null") : IJSRuntime
    {
        private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

        public List<(string Identifier, object?[] Arguments)> Calls { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Calls.Add((identifier, args ?? []));

            // InvokeVoidAsync asks for an internal type and ignores the result
            return typeof(TValue).Namespace?.StartsWith("Microsoft.JSInterop", StringComparison.Ordinal) == true
                ? default
                : ValueTask.FromResult(JsonSerializer.Deserialize<TValue>(json, _options)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            return InvokeAsync<TValue>(identifier, args);
        }
    }
}
