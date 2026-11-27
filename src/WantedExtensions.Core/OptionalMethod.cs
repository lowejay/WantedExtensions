using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace WantedExtensions.Core
{
    // Bind the loaded runtime's public API. Extra parameters must supply defaults;
    // unknown required arguments or a changed return type are never guessed.
    public sealed class OptionalMethod
    {
        private readonly MethodInfo method;
        private readonly int suppliedCount;
        private OptionalMethod(MethodInfo method, int suppliedCount)
        { this.method = method; this.suppliedCount = suppliedCount; }

        public static OptionalMethod Bind(Type type, string name, Type result, params Type[] supplied)
        {
            var match = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name == name && !m.ContainsGenericParameters && m.ReturnType == result)
                .Where(m =>
                {
                    var p = m.GetParameters();
                    return p.Length >= supplied.Length && supplied.Select((t, i) => p[i].ParameterType == t).All(x => x) &&
                        p.Skip(supplied.Length).All(x => x.IsOptional && !x.ParameterType.IsByRef);
                })
                .OrderBy(m => m.GetParameters().Length).FirstOrDefault();
            if (match == null) throw new MissingMethodException(type.FullName,
                name + "(" + string.Join(", ", supplied.Select(t => t.Name)) + ") -> " + result.Name);
            return new OptionalMethod(match, supplied.Length);
        }

        public object? Invoke(object target, params object?[] supplied)
        {
            if (supplied.Length != suppliedCount) throw new ArgumentException("Incorrect argument count.");
            var p = method.GetParameters();
            var args = new object?[p.Length];
            Array.Copy(supplied, args, supplied.Length);
            for (int i = supplied.Length; i < args.Length; i++) args[i] = p[i].DefaultValue;
            try { return method.Invoke(target, args); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
        }
    }
}
