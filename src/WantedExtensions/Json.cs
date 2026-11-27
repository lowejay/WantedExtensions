using Newtonsoft.Json;

namespace WantedExtensions
{
    internal static class Json
    {
        // Do not inherit JsonConvert.DefaultSettings from another plugin for RPC/journal data.
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings {
            TypeNameHandling = TypeNameHandling.None, MaxDepth = 32
        };
        internal static string Write(object value, bool pretty = false) =>
            JsonConvert.SerializeObject(value, pretty ? Formatting.Indented : Formatting.None, Settings);
        internal static T? Read<T>(string text) => JsonConvert.DeserializeObject<T>(text, Settings);
    }
}
