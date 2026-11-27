using System;
using System.Linq;
using System.Reflection;

namespace WantedExtensions.Core
{
    public static class Notification
    {
        // Valheim has changed the trailing parameters on notification methods. Resolve
        // the loaded runtime's method, including its own optional argument defaults.
        public static bool TryShow(object? target, string methodName, object messageType, string text, out Exception? error)
        {
            error = null;
            if (target == null) return false;
            try
            {
                var method = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Where(m => m.Name == methodName && !m.ContainsGenericParameters)
                    .Where(m =>
                    {
                        var p = m.GetParameters();
                        return p.Length >= 2 && p[0].ParameterType == messageType.GetType() && p[1].ParameterType == typeof(string) &&
                            p.Skip(2).All(CanSupply);
                    })
                    .OrderBy(m => m.GetParameters().Length).FirstOrDefault();
                if (method == null) { error = new MissingMethodException(target.GetType().FullName, methodName); return false; }
                var parameters = method.GetParameters();
                var args = new object?[parameters.Length];
                args[0] = messageType; args[1] = text;
                for (int i = 2; i < args.Length; i++)
                {
                    var p = parameters[i];
                    args[i] = p.IsOptional ? p.DefaultValue : p.ParameterType == typeof(int) ? (object)0 :
                        p.ParameterType == typeof(bool) ? false : null;
                }
                method.Invoke(target, args);
                return true;
            }
            catch (Exception e)
            {
                error = e is TargetInvocationException invocation && invocation.InnerException != null ? invocation.InnerException : e;
                return false;
            }
        }
        private static bool CanSupply(ParameterInfo p) => !p.ParameterType.IsByRef &&
            (p.IsOptional || p.ParameterType == typeof(int) || p.ParameterType == typeof(bool) || p.ParameterType.FullName == "UnityEngine.Sprite");
    }
}
