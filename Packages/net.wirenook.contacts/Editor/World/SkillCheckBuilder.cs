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
    /// A check with <see cref="CheckSpec.WorldOnlyTags"/> has a second receiver on the same object
    /// (see <see cref="Receivers"/>), and both want the same shape.
    /// </summary>
    public static class SkillCheckBuilder
    {
        public const string Root = "Packages/net.wirenook.contacts";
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

            // One receiver for the tags heard from anything and, if the check has any, a second
            // for the tags heard only from the world's own senders (a receiver filters by where a
            // contact comes from, not by tag). Both sit on the check's object, so the check hears
            // both; the same shape is given to each. No tags at all: moved by signals alone, and
            // nothing for a contact to do here.
            var wanted = new List<(string[] tags, DynamicsUsageFlags from)>();
            if (compiled.SharedContactTags.Length > 0) wanted.Add((compiled.SharedContactTags, DynamicsUsageFlags.Everything));
            if (compiled.WorldContactTags.Length > 0) wanted.Add((compiled.WorldContactTags, DynamicsUsageFlags.World));

            var receivers = new List<VRCContactReceiver>(target.GetComponents<VRCContactReceiver>());
            while (receivers.Count > wanted.Count)
            {
                UnityEngine.Object.DestroyImmediate(receivers[receivers.Count - 1]);
                receivers.RemoveAt(receivers.Count - 1);
            }

            VRCContactReceiver receiver = null;
            for (int i = 0; i < wanted.Count; i++)
            {
                bool made = i >= receivers.Count;
                VRCContactReceiver one = made ? target.AddComponent<VRCContactReceiver>() : receivers[i];
                if (made)
                {
                    VRCContactReceiver first = i > 0 ? receivers[0] : null;
                    one.shapeType = first != null ? first.shapeType : ContactBase.ShapeType.Sphere;
                    one.radius = first != null ? first.radius : 0.5f;
                    if (first != null) one.position = first.position;
                    receivers.Add(one);
                }
                one.collisionTags = new List<string>(wanted[i].tags);
                one.contentTypes = wanted[i].from;
                one.allowSelf = true;
                one.allowOthers = true;
                one.localOnly = false;
                one.receiverType = ContactReceiver.ReceiverType.Constant;
                EditorUtility.SetDirty(one);
                // Proximity is measured on the world's receiver where there is one: the tools a
                // check measures nearness to are the world's.
                if (receiver == null || wanted[i].from == DynamicsUsageFlags.World) receiver = one;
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

        /// <summary>Every contact receiver of a check: one, or two when some of its tags are heard from the world only.</summary>
        public static VRCContactReceiver[] Receivers(SkillCheck check)
        {
            return check.GetComponents<VRCContactReceiver>();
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
