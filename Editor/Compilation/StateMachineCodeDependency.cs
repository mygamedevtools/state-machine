using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Assemblies;

namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Reimports every state machine graph when code that builds or runs it changes.</summary>
    /// <remarks>
    /// An import's result is cached until its inputs change, and editing a <c>Build()</c> method or a runtime state
    /// isn't an input of the graph file. So every importer depends on a custom dependency whose hash combines the
    /// module version IDs of the package's assemblies and of every assembly that references them. Assemblies compile
    /// deterministically, so the hash only moves when one of those assemblies actually changed.
    /// </remarks>
    [InitializeOnLoad]
    internal static class StateMachineCodeDependency
    {
        public const string Name = "MyGameDevTools.StateMachine/Code";

        static StateMachineCodeDependency()
        {
            Hash128 hash = ComputeHash();
            AssetDatabase.RegisterCustomDependency(Name, hash);

            // Only when the code actually changed, and never inside the domain reload itself.
            string key = Name + "/LastHash";
            if (SessionState.GetString(key, string.Empty) == hash.ToString())
                return;
            SessionState.SetString(key, hash.ToString());
            EditorApplication.delayCall += AssetDatabase.Refresh;
        }

        internal static Hash128 ComputeHash()
        {
            var hash = new Hash128();
            foreach (Assembly assembly in Covered())
            {
                hash.Append(assembly.GetName().Name);
                hash.Append(assembly.ManifestModule.ModuleVersionId.ToString());
            }

            return hash;
        }

        internal static System.Collections.Generic.List<string> CoveredAssemblies()
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (Assembly assembly in Covered())
                names.Add(assembly.GetName().Name);
            return names;
        }

        static System.Collections.Generic.IEnumerable<Assembly> Covered()
        {
            string runtimeName = typeof(StateMachineAsset).Assembly.GetName().Name;
            foreach (Assembly assembly in CurrentAssemblies.GetLoadedAssemblies())
            {
                if (!assembly.IsDynamic && DependsOn(assembly, runtimeName))
                    yield return assembly;
            }
        }

        static bool DependsOn(Assembly assembly, string runtimeName)
        {
            if (assembly.GetName().Name == runtimeName)
                return true;

            foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name == runtimeName)
                    return true;
            }

            return false;
        }
    }
}
