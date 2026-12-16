#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor.Compilation;
using Assembly = System.Reflection.Assembly;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// <c>call &lt;Type.Method&gt;</c> runs a static, parameterless method of the project's own code (assemblies compiled from
    /// <c>Assets/</c>). It exists so scripts that used a private bridge file can go through the queue and the Editor
    /// lease instead. Off by default; <c>run</c> with <see cref="AgentCommandAttribute"/> is the safer way to expose code.
    /// </summary>
    internal sealed class CallVerb : IAgentVerb
    {
        public string Name => "call";
        public string Usage => "call <Type.Method>";
        public bool ReadOnly => false;

        public AgentVerbResult Start(AgentVerbCall call)
        {
            if (!ConsoleProjectSettings.instance.aiAllowCallCommands)
                return AgentVerbResult.Failure("call commands are off (Project Settings › Utility Tools › AI Console › AI agents)");

            var method = Resolve(ProjectAssemblies(), call.Arg, out string problem);
            if (method == null) return AgentVerbResult.Failure(problem);

            object value;
            try
            {
                value = method.Invoke(null, null);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                return AgentVerbResult.Failure(e.InnerException.GetType().Name + ": " + e.InnerException.Message);
            }

            return AgentVerbResult.Success(value == null ? "ok" : value.ToString());
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");

        /// <summary>Loaded assemblies whose source files live under <c>Assets/</c>.</summary>
        private static IEnumerable<Assembly> ProjectAssemblies()
        {
            var names = new HashSet<string>(
                CompilationPipeline.GetAssemblies()
                    .Where(a => a.sourceFiles.Any(f => f.StartsWith("Assets/", StringComparison.Ordinal)))
                    .Select(a => a.name));
            return AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && names.Contains(a.GetName().Name));
        }

        /// <summary>Finds <c>Namespace.Type.Method</c> among <paramref name="assemblies"/>; <c>null</c> and a reason when it can't be called.</summary>
        internal static MethodInfo Resolve(IEnumerable<Assembly> assemblies, string target, out string problem)
        {
            problem = null;
            target = (target ?? "").Trim();
            int dot = target.LastIndexOf('.');
            if (dot <= 0 || dot == target.Length - 1)
            {
                problem = "usage: call <Type.Method>";
                return null;
            }

            string typeName = target.Substring(0, dot);
            string methodName = target.Substring(dot + 1);
            Type type = null;
            foreach (var assembly in assemblies)
            {
                type = assembly.GetType(typeName);
                if (type != null) break;
            }

            if (type == null)
            {
                problem = $"no type `{typeName}` in the project's own assemblies";
                return null;
            }

            var method = type.GetMethod(methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (method == null)
            {
                problem = $"no static method `{methodName}` without parameters on `{typeName}`";
                return null;
            }

            return method;
        }
    }
}
#endif
