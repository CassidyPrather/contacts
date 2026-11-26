using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;

namespace Wirenook.SkillChecks.Editor
{
    /// <summary>
    /// Turns the description of a check into components: the contact receiver with the right tags
    /// and the <see cref="SkillCheck"/> with the compiled rules. A generator writes
    ///
    ///     var spec = new CheckSpec { AdvanceRate = 0.25f, IdleRate = -0.1f }
    ///         .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot));
    ///     spec.CancelTags = new[] { SkillTags.Cold, SkillTags.Water };
    ///     SkillCheck fire = SkillCheckBuilder.Check(campfire, spec);
    ///
    /// and shapes the receiver that comes back on <c>fire.receiver</c> (a sphere of radius 0.5 until told otherwise).
    /// </summary>
    public static class SkillCheckBuilder
    {
        public const string Root = "Packages/net.wirenook.skill-checks";
        public const string WorldFolder = Root + "/Runtime/World";

        /// <summary>Every UdonSharp behaviour of the package. Each has a program asset beside its script.</summary>
        public static readonly Type[] Behaviours =
        {
            typeof(SkillCheck), typeof(SkillMotion), typeof(SkillGlow), typeof(SkillToggle), typeof(SkillSound),
            typeof(SkillAnimator), typeof(SkillRelay), typeof(SkillButton),
            typeof(SkillLoadoutBadge), typeof(SkillLoadoutKiosk), typeof(SkillLoadoutButton),
        };

        /// <summary>
        /// Makes sure UdonSharp will compile this package: both assemblies registered with it (the
        /// engine-free one too, since the behaviours call its static methods) and a program asset
        /// for every behaviour. Changes nothing when everything is in place.
        /// </summary>
        public static void EnsurePrograms(List<string> report)
        {
            UdonPrograms.EnsureAssembly(Root + "/Runtime/Core/Wirenook.SkillChecks.Core.asmdef",
                WorldFolder + "/Wirenook.SkillChecks.Core.asset", report);
            UdonPrograms.EnsureAssembly(WorldFolder + "/Wirenook.SkillChecks.World.asmdef",
                WorldFolder + "/Wirenook.SkillChecks.World.asset", report);
            foreach (Type behaviour in Behaviours) UdonPrograms.EnsureProgram(behaviour, WorldFolder, report);
        }

        /// <summary>
        /// A check on that object, as described. <paramref name="signalSources"/> are the checks the
        /// description's signals stand for, in the order it lists them.
        /// </summary>
        public static SkillCheck Check(GameObject target, CheckSpec spec, params SkillCheck[] signalSources)
        {
            CompiledCheck compiled = spec.Compile();
            if (signalSources.Length != spec.Signals.Count)
                throw new ArgumentException($"{target.name}: the check has {spec.Signals.Count} signals and was given {signalSources.Length} checks for them");
            if (compiled.ContactTags.Length > ContactBase.MAX_COLLISION_TAGS)
                throw new ArgumentException($"{target.name}: a contact receiver carries at most {ContactBase.MAX_COLLISION_TAGS} tags");

            VRCContactReceiver receiver = target.GetComponent<VRCContactReceiver>();
            if (compiled.ContactTags.Length > 0)
            {
                bool made = receiver == null;
                if (made) receiver = target.AddComponent<VRCContactReceiver>();
                if (made)
                {
                    receiver.shapeType = ContactBase.ShapeType.Sphere;
                    receiver.radius = 0.5f;
                }
                receiver.collisionTags = new List<string>(compiled.ContactTags);
                receiver.contentTypes = DynamicsUsageFlags.Everything;
                receiver.allowSelf = true;
                receiver.allowOthers = true;
                receiver.localOnly = false;
                receiver.receiverType = ContactReceiver.ReceiverType.Constant;
                EditorUtility.SetDirty(receiver);
            }
            else if (receiver != null)
            {
                // Moved by signals alone: nothing for a contact to do here.
                UnityEngine.Object.DestroyImmediate(receiver);
                receiver = null;
            }

            SkillCheck check = UdonPrograms.Behaviour<SkillCheck>(target);
            check.tags = compiled.Tags;
            check.groupMasks = compiled.GroupMasks;
            check.groupNeeds = compiled.GroupNeeds;
            check.groupModes = compiled.GroupModes;
            check.cancelMask = compiled.CancelMask;
            check.completeMask = compiled.CompleteMask;
            check.resetMask = compiled.ResetMask;
            check.signalSources = signalSources;
            check.signalMasks = compiled.SignalMasks;
            check.signalMin = compiled.SignalMin;
            check.signalMax = compiled.SignalMax;
            check.advanceRate = spec.AdvanceRate;
            check.cancelRate = spec.CancelRate;
            check.idleRate = spec.IdleRate;
            check.completeRate = spec.CompleteRate;
            check.proximityWeight = spec.ProximityWeight;
            check.proximitySteps = spec.ProximitySteps;
            check.latch = spec.Latch;
            check.resetAfter = spec.ResetAfter;
            check.startProgress = spec.StartProgress;
            check.receiver = receiver;
            if (check.listeners == null) check.listeners = new UdonSharp.UdonSharpBehaviour[0];
            UdonPrograms.Apply(check);
            return check;
        }

        /// <summary>The limits and the offer of a loadout, written into the badge every player gets a copy of.</summary>
        public static void Loadout(SkillLoadoutBadge badge, LoadoutSpec spec)
        {
            badge.tags = spec.Tags.ToArray();
            badge.groupMasks = spec.GroupMasks();
            badge.groupMost = spec.GroupMost();
            badge.totalMost = spec.Most;
            UdonPrograms.Apply(badge);
        }
    }
}
