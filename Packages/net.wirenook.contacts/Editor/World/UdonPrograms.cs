using System;
using System.Collections.Generic;
using System.IO;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VRC.Udon;

namespace Wirenook.SkillChecks.Editor
{
    /// <summary>
    /// What a generator needs from UdonSharp when nobody is in the editor: program assets and
    /// assembly definitions made from code, a compile that waits, and behaviours added to objects
    /// with their UdonBehaviour behind them. Each of these is something UdonSharp otherwise does
    /// from a menu or from the editor's update loop, which a batch run never reaches.
    /// </summary>
    public static class UdonPrograms
    {
        /// <summary>
        /// UdonSharp only compiles scripts of Assembly-CSharp and of assemblies that have one of
        /// these assets pointing at their asmdef. An engine-free assembly whose static methods a
        /// behaviour calls needs one as well.
        /// </summary>
        public static void EnsureAssembly(string asmdefPath, string assetPath, List<string> report)
        {
            var definition = AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(asmdefPath);
            if (definition == null) throw new InvalidOperationException("no assembly definition at " + asmdefPath);

            var assembly = AssetDatabase.LoadAssetAtPath<UdonSharpAssemblyDefinition>(assetPath);
            if (assembly == null)
            {
                assembly = ScriptableObject.CreateInstance<UdonSharpAssemblyDefinition>();
                assembly.sourceAssembly = definition;
                AssetDatabase.CreateAsset(assembly, assetPath);
                UdonSharpEditorUtility.ResetAssemblyCaches();
                report?.Add("udon: created " + assetPath);
            }
            else if (assembly.sourceAssembly != definition)
            {
                assembly.sourceAssembly = definition;
                EditorUtility.SetDirty(assembly);
                UdonSharpEditorUtility.ResetAssemblyCaches();
            }
        }

        /// <summary>The program asset of a behaviour, beside its script and named like it; made if it is not there.</summary>
        public static UdonSharpProgramAsset EnsureProgram(Type behaviour, string folder, List<string> report)
        {
            string scriptPath = folder + "/" + behaviour.Name + ".cs";
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);
            if (script == null || script.GetClass() != behaviour)
                throw new InvalidOperationException($"{behaviour.Name} must be the class in {scriptPath}");

            string programPath = ProgramPath(behaviour, folder);
            var program = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(programPath);
            if (program == null)
            {
                program = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                program.sourceCsScript = script;
                AssetDatabase.CreateAsset(program, programPath);
                report?.Add("udon: created " + programPath);
            }
            else if (program.sourceCsScript != script)
            {
                program.sourceCsScript = script;
                EditorUtility.SetDirty(program);
            }

            // A new asset is "version unknown" until UdonSharp's upgrader has looked at its script
            // for syntax from before 1.0, which it does from the editor's update loop. Until then
            // UdonSharp refuses to copy values into the behaviour.
            program.ScriptVersion = UdonSharpProgramVersion.CurrentVersion;
            return program;
        }

        public static string ProgramPath(Type behaviour, string folder)
        {
            return folder + "/" + behaviour.Name + ".asset";
        }

        /// <summary>
        /// Compiles every UdonSharp program and waits. CompileSync first waits for a compile already
        /// under way; call this once before creating assets too, because a compile UdonSharp started
        /// by itself while loading runs on another thread and reads caches that new assets reset.
        /// </summary>
        public static void Compile()
        {
            UdonSharpCompilerV1.CompileSync(new UdonSharpCompileOptions { IsEditorBuild = true });
        }

        public static void ThrowOnErrors()
        {
            if (UdonSharpProgramAsset.AnyUdonSharpScriptHasError())
                throw new InvalidOperationException("UdonSharp did not compile; its errors are in the log");
        }

        /// <summary>The compiled program the SDK keeps for a program asset, or null before the first compile.</summary>
        public static string SerializedPath(UdonSharpProgramAsset program)
        {
            if (program == null || program.SerializedProgramAsset == null) return null;
            return AssetDatabase.GetAssetPath(program.SerializedProgramAsset);
        }

        /// <summary>
        /// The SDK's exporter signs every compiled program with a key it makes for that one build
        /// and leaves the signature in the asset. It means nothing afterwards and differs every
        /// time; clearing it keeps the committed file the same from build to build.
        /// </summary>
        public static void ClearSignature(UdonSharpProgramAsset program)
        {
            if (program == null || program.SerializedProgramAsset == null) return;
            var serialized = new SerializedObject(program.SerializedProgramAsset);
            SerializedProperty signature = serialized.FindProperty("serializedSignature");
            if (signature == null || !signature.isArray || signature.arraySize == 0) return;
            signature.ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// An UdonSharp behaviour on an object, with the UdonBehaviour behind it: found, or added.
        /// Set its fields, then call <see cref="Apply"/>: a world runs on the values stored in the
        /// UdonBehaviour, not on the C# component's.
        /// </summary>
        public static T Behaviour<T>(GameObject target) where T : UdonSharpBehaviour
        {
            T behaviour = target.GetComponent<T>();
            if (behaviour == null) behaviour = target.AddUdonSharpComponent<T>();

            UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
            if (backing == null || backing.programSource == null)
                throw new InvalidOperationException($"{typeof(T).Name} on {target.name} has no Udon program behind it");
            return behaviour;
        }

        /// <summary>Copies a behaviour's fields into its UdonBehaviour. Optionally sets what a player reads when aiming at it.</summary>
        public static void Apply(UdonSharpBehaviour behaviour, string interactionText = null)
        {
            UdonSharpEditorUtility.CopyProxyToUdon(behaviour);
            UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
            if (interactionText != null) backing.InteractionText = interactionText;

            // UdonSharp writes the sync method the script declares into the UdonBehaviour on a later
            // pass over the scene, so a behaviour added in this run would be saved without it and
            // change again on the next run. Write it now.
            if (backing.programSource is UdonSharpProgramAsset program)
            {
                if (program.behaviourSyncMode == BehaviourSyncMode.Manual) backing.SyncMethod = VRC.SDKBase.Networking.SyncType.Manual;
                else if (program.behaviourSyncMode == BehaviourSyncMode.Continuous) backing.SyncMethod = VRC.SDKBase.Networking.SyncType.Continuous;
                else if (program.behaviourSyncMode == BehaviourSyncMode.None) backing.SyncMethod = VRC.SDKBase.Networking.SyncType.None;
            }
            EditorUtility.SetDirty(behaviour);
        }
    }
}
