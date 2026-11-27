using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace WantedExtensions.Core
{
    public static class ChestReply
    {
        private static readonly string[] Names = { "RPC_OpenResponse", "OpenRespons", "RPC_OpenRespons", "OpenResponse" };

        // Presence of a similarly named Container method is not sufficient: verify
        // which route is actually registered on this particular ZNetView.
        public static string? Resolve(object container, IDictionary? registered, Func<string, int> hash)
        {
            if (registered == null) return null;
            foreach (var name in Names)
            {
                int key = hash(name);
                if (registered.Contains(key) && HandlesResponse(registered[key], container)) return name;
            }
            return null;
        }
        private static bool HandlesResponse(object? handler, object container)
        {
            if (handler is Delegate callback) return Matches(callback, container);
            if (handler == null) return false;
            for (Type? t = handler.GetType(); t != null; t = t.BaseType)
                foreach (var field in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    if (typeof(Delegate).IsAssignableFrom(field.FieldType) && field.GetValue(handler) is Delegate action && Matches(action, container)) return true;
            return false;
        }
        private static bool Matches(Delegate action, object container) => action.GetInvocationList().Any(callback =>
        {
            var method = callback.Method;
            var p = method.GetParameters();
            return ReferenceEquals(callback.Target, container) &&
                (method.Name == "RPC_OpenResponse" || method.Name == "RPC_OpenRespons") && method.ReturnType == typeof(void) &&
                p.Length == 2 && p[0].ParameterType == typeof(long) && p[1].ParameterType == typeof(bool);
        });
    }
}
