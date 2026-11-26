using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;
using Wirenook.Assets.Editor;

namespace Wirenook.SkillChecks.Avatar.Editor
{
    /// <summary>
    /// A check carried by an avatar: the same <see cref="CheckSpec"/> a world
    /// behaviour takes, and what an animator needs to know besides.
    /// </summary>
    public sealed class AvatarCheck
    {
        /// <summary>Short and unique on the avatar; its parameters are named after it.</summary>
        public readonly string Name;

        public readonly CheckSpec Spec;

        /// <summary>
        /// What progress looks like, drawn over exactly one second: the
        /// clip's time is the check's progress, 0 at empty and 1 at full.
        /// Curves that are not there to be seen (a sender that is only
        /// switched on at full) belong here too. The check holds the first
        /// frame while empty and the last while full.
        /// </summary>
        public Action<ClipBuilder> Look;

        /// <summary>
        /// Spends one synced bit on whether the check is full, as the wearer
        /// sees it. Everyone works a check out for themselves from the
        /// contacts they see, which agrees well enough while people stand
        /// together; the bit is for whoever arrives later, or was too far
        /// away to be shown the contacts, and for a latch, which should not
        /// depend on who was watching.
        /// </summary>
        public bool Sync;

        /// <summary>
        /// Another check, at the same place and listening for at least the
        /// same contact tags, whose receiver this one hears through. A
        /// second stage of the same thing needs no second receiver.
        /// </summary>
        public AvatarCheck Hears;

        /// <summary>
        /// The avatar's own reasons for the check to be empty, as conditions
        /// on its parameters: the thing it belongs to is put away. While
        /// they hold the check is empty, whatever it was.
        /// </summary>
        public Action<TransitionBuilder> EmptyWhile;

        /// <summary>The checks this one's signals read, by the signal's name in <see cref="Spec"/>.</summary>
        public readonly Dictionary<string, AvatarCheck> Signals = new Dictionary<string, AvatarCheck>();

        public AvatarCheck(string name, CheckSpec spec)
        {
            Name = name;
            Spec = spec;
        }

        public string Prefix => "WN/Check/" + Name;

        /// <summary>The contact receiver's parameter: how near the nearest contact is, where proximity matters.</summary>
        public string Contact => (Hears ?? this).Prefix;

        /// <summary>0 to 1, written by the animator itself. Other layers may read it; nothing else may write it.</summary>
        public string Progress => Prefix + "/Progress";

        /// <summary>Progress per second as things stand, below zero when it is being undone.</summary>
        public string Rate => Prefix + "/Rate";

        /// <summary>What the contacts ask for: 0 nothing, 1 advancing, 2 regressing, 3 nothing and the check was full.</summary>
        public string Drive => Prefix + "/Drive";

        /// <summary>The synced bit, when <see cref="Sync"/> is set.</summary>
        public string Done => Prefix + "/Done";

        /// <summary>The value VRChat keeps for one tag of this check's receiver: 1 while something with that tag touches it.</summary>
        public string Touching(string tag) => Contact + "_CollisionTag_" + tag;

        internal string Group(int index) => Prefix + "/Group" + index;
        internal string Signal(int index) => Prefix + "/Signal" + index;
        internal string Cancel => Prefix + "/Cancel";
        internal string Completes => Prefix + "/Completes";
        internal string Resets => Prefix + "/Resets";
        internal string Toggles => Prefix + "/Toggles";
        internal string Strike => Prefix + "/Strike";
    }

    /// <summary>
    /// Builds a <see cref="CheckSpec"/> into an avatar's animator: a contact
    /// receiver that says which of the check's tags touch it, and layers
    /// that turn that into progress at the spec's rates.
    ///
    /// The rules are the ones <c>SkillRules</c> and <c>SkillClock</c> state
    /// and a world's behaviour runs; <see cref="AvatarCheckTrial"/> plays
    /// both through the same contacts and compares them. Three layers:
    ///
    /// - Senses adds up, for each group, how many of its tags are present,
    ///   and likewise the cancelling tags and the master keys. It is one
    ///   blend tree.
    /// - Drive decides from those sums what the contacts ask for, and holds
    ///   the rate that goes with it in a parameter.
    /// - The third, named after the check, plays the one-second
    ///   <see cref="AvatarCheck.Look"/> at that rate: forwards, backwards
    ///   or not at all, and rests at either end.
    ///
    /// What an avatar cannot do that a world can:
    ///
    /// - Count who brought a tag. A group that counts sources works only
    ///   when it needs one.
    /// - Start anywhere but empty.
    /// - Notice a second master key while a first is still touching.
    /// - Round proximity to steps. It does not need to: nothing is sent.
    /// </summary>
    public static class AvatarSkillCheck
    {
        /// <summary>A float that is always 1: the weight of blend trees that are there to do sums.</summary>
        public const string One = "WN/One";

        private const string IsLocal = "IsLocal";

        /// <summary>How near an end counts as being there.</summary>
        private const float Edge = 0.001f;

        /// <summary>A rate smaller than this is no rate.</summary>
        private const float Still = 0.0001f;

        /// <summary>VRChat's limit on the tags of one contact.</summary>
        private const int MostTags = 16;

        /// <summary>
        /// The check's receiver, on an object the caller has put where the
        /// check is to be touched. Every viewer's client evaluates it for
        /// itself.
        /// </summary>
        public static VRCContactReceiver Receiver(GameObject holder, AvatarCheck check, float radius)
        {
            if (check.Hears != null)
                throw new InvalidOperationException(check.Name + " hears through " + check.Hears.Name + "'s receiver and needs none of its own.");
            var tags = check.Spec.Compile().ContactTags;
            if (tags.Length == 0) throw new InvalidOperationException(check.Name + " names no contact tag, so it needs no receiver.");
            if (tags.Length > MostTags)
                throw new InvalidOperationException(check.Name + " names " + tags.Length + " contact tags; a contact holds " + MostTags + ".");

            var receiver = FeaturePrefab.Ensure<VRCContactReceiver>(holder);
            receiver.shapeType = ContactBase.ShapeType.Sphere;
            receiver.radius = radius;
            receiver.localOnly = false;
            receiver.allowSelf = true;
            receiver.allowOthers = true;
            receiver.collisionTags = tags.ToList();
            receiver.receiverType = check.Spec.ProximityWeight > 0f
                ? ContactReceiver.ReceiverType.Proximity
                : ContactReceiver.ReceiverType.Constant;
            receiver.parameter = check.Contact;
            // One value per tag beside the receiver's own, which is what
            // lets a check tell its tags apart. Not public as a typed field
            // in every SDK build; set as data.
            var serialized = new SerializedObject(receiver);
            var advanced = serialized.FindProperty("advancedParameters");
            advanced.enumValueIndex = Array.IndexOf(advanced.enumNames, "CollisionTags");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return receiver;
        }

        /// <summary>What a feature that carries the check has to declare to Modular Avatar.</summary>
        public static IEnumerable<ParameterConfig> Parameters(AvatarCheck check)
        {
            ParameterConfig Unsynced(string name) => new ParameterConfig { nameOrPrefix = name, syncType = ParameterSyncType.NotSynced, localOnly = true };
            var tags = check.Hears != null ? new string[0] : check.Spec.Compile().ContactTags;
            if (tags.Length > 0) yield return Unsynced(check.Contact);
            foreach (var tag in tags) yield return Unsynced(check.Touching(tag));
            if (check.Sync) yield return FeaturePrefab.SyncedBool(check.Done);
        }

        /// <summary>Adds the check's layers to a controller.</summary>
        public static void Layers(ControllerBuilder fx, AvatarCheck check)
        {
            var spec = check.Spec;
            var compiled = spec.Compile();
            if (spec.StartProgress != 0f)
                throw new NotSupportedException(check.Name + " starts at " + spec.StartProgress + "; a check on an avatar starts empty.");
            foreach (var group in spec.Groups)
            {
                if (group.Mode == SkillRules.CountSources && group.Need > 1)
                    throw new NotSupportedException(check.Name + " needs " + group.Need + " different people in one group; " +
                                                    "an avatar's contacts say which tags touch it, not who brought them.");
            }

            foreach (var signal in spec.Signals)
            {
                if (!check.Signals.ContainsKey(signal.Name))
                    throw new InvalidOperationException(check.Name + " reads the signal " + signal.Name + " and has not been told which check that is (Signals).");
            }

            if (check.Hears != null)
            {
                var unheard = compiled.ContactTags.Except(check.Hears.Spec.Compile().ContactTags).ToList();
                if (unheard.Count > 0)
                    throw new InvalidOperationException(check.Name + " hears through " + check.Hears.Name + "'s receiver, which does not listen for " + string.Join(", ", unheard) + ".");
            }

            var advance = Math.Abs(spec.AdvanceRate);
            var regress = -Math.Abs(spec.CancelRate);
            var keys = spec.CompleteTags.Concat(spec.ResetTags).Any();
            var title = "Check " + check.Name;

            fx.Float(One, 1f);
            fx.Float(check.Contact);
            // Floats, whatever VRChat thinks they are: it converts on the way
            // in, and only a float can weight a blend tree.
            foreach (var tag in compiled.ContactTags) fx.Float(check.Touching(tag));
            fx.Float(check.Progress).Float(check.Rate).Float(check.Drive).Float(check.Cancel);
            for (var index = 0; index < spec.Groups.Count; index++) fx.Float(check.Group(index));
            for (var index = 0; index < spec.Signals.Count; index++)
            {
                fx.Float(check.Signal(index));
                fx.Float(check.Signals[spec.Signals[index].Name].Progress);
            }

            if (keys) fx.Float(check.Completes).Float(check.Resets).Float(check.Toggles).Float(check.Strike);
            if (check.Sync) fx.Bool(check.Done).Bool(IsLocal);

            AnimationClip Says(string parameter, float value) =>
                fx.Clip(parameter + " = " + value.ToString(System.Globalization.CultureInfo.InvariantCulture), clip => clip.Parameter(parameter, value));

            // ---------------------------------------------------------------- senses
            // The parameter that is 1 while a tag is present: VRChat's for a
            // contact tag, this layer's own for a signal.
            string Presence(string tag)
            {
                if (!tag.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal)) return check.Touching(tag);
                return check.Signal(spec.Signals.FindIndex(signal => signal.Name == tag));
            }

            var sums = new List<(Motion motion, string weight)>();
            void Count(string into, IEnumerable<string> tags)
            {
                foreach (var tag in tags.Distinct()) sums.Add((Says(into, 1f), Presence(tag)));
            }

            for (var index = 0; index < spec.Groups.Count; index++) Count(check.Group(index), spec.Groups[index].Tags);
            Count(check.Cancel, spec.CancelTags);
            Count(check.Completes, spec.CompleteTags.Except(spec.ResetTags));
            Count(check.Resets, spec.ResetTags.Except(spec.CompleteTags));
            Count(check.Toggles, spec.CompleteTags.Intersect(spec.ResetTags));

            for (var index = 0; index < spec.Signals.Count; index++)
            {
                // 1 while the other check's progress is in the signal's range.
                var signal = spec.Signals[index];
                var present = Says(check.Signal(index), 1f);
                var absent = Says(check.Signal(index), 0f);
                var steps = new List<(float, Motion)>();
                if (signal.Min > 0f) steps.Add((signal.Min - 2f * Edge, absent));
                steps.Add((Math.Max(signal.Min, 0f), present));
                if (signal.Max > signal.Min) steps.Add((Math.Min(signal.Max, 1f), present));
                if (signal.Max < 1f) steps.Add((signal.Max + 2f * Edge, absent));
                Motion reading = steps.Count == 1
                    ? present
                    : fx.Tree(check.Signal(index), check.Signals[signal.Name].Progress, steps.ToArray());
                sums.Add((reading, One));
            }

            if (sums.Count > 0)
            {
                var tree = fx.Direct(check.Prefix + " senses", One, sums.Select(sum => sum.motion).ToArray());
                var children = tree.children;
                for (var index = 0; index < children.Length; index++) children[index].directBlendParameter = sums[index].weight;
                tree.children = children;
                fx.Layer(title + " Senses").State("Sensing", tree);
            }

            // ---------------------------------------------------------------- drive
            TransitionBuilder Satisfied(TransitionBuilder transition)
            {
                for (var index = 0; index < spec.Groups.Count; index++)
                    transition.Greater(check.Group(index), spec.Groups[index].Need - 0.5f);
                return transition.Less(check.Cancel, 0.5f);
            }

            // Some group lacks what it needs: one alternative for each.
            void Unsatisfied(TransitionBuilder transition, Action<TransitionBuilder> also = null)
            {
                for (var index = 0; index < Math.Max(spec.Groups.Count, 1); index++)
                {
                    if (index > 0) transition.Or();
                    if (spec.Groups.Count > 0) transition.Less(check.Group(index), spec.Groups[index].Need - 0.5f);
                    transition.Less(check.Cancel, 0.5f);
                    also?.Invoke(transition);
                }
            }

            AnimationClip Pace(string label, float rate, int drive) => fx.Clip(check.Prefix + " " + label,
                clip => clip.Parameter(check.Rate, rate).Parameter(check.Drive, drive));

            var driving = fx.Layer(title + " Drive");
            var idle = driving.State("Idle", Pace("idle", spec.IdleRate, 0));
            var regressing = driving.State("Regressing", Pace("regressing", regress, 2));
            // Nothing drives it and it was full: it drifts at its other rate, all the way down.
            var resting = driving.State("Resting", Pace("resting", spec.CompleteRate, 3));
            idle.To(regressing).Greater(check.Cancel, 0.5f);
            resting.To(regressing).Greater(check.Cancel, 0.5f);
            Unsatisfied(regressing.To(idle));
            Unsatisfied(idle.To(resting), transition => transition.Greater(check.Progress, 1f - Edge));
            resting.To(idle).Less(check.Progress, Edge);

            // A check with no groups is never satisfied: only drift and master keys move it.
            if (spec.Groups.Count > 0)
            {
                Motion pace = Pace("advancing", advance, 1);
                if (spec.ProximityWeight > 0f)
                {
                    // The nearest contact sets the pace: from the edge of the receiver to its centre.
                    pace = fx.Tree(check.Prefix + " advancing by nearness", check.Contact,
                        (0f, Pace("advancing at the edge", advance * (1f - Mathf.Clamp01(spec.ProximityWeight)), 1)),
                        (1f, pace));
                }

                var advancing = driving.State("Advancing", pace);
                Satisfied(idle.To(advancing));
                Satisfied(regressing.To(advancing));
                Satisfied(resting.To(advancing));
                advancing.To(regressing).Greater(check.Cancel, 0.5f);
                Unsatisfied(advancing.To(resting), transition => transition.Greater(check.Progress, 1f - Edge));
                Unsatisfied(advancing.To(idle), transition => transition.Less(check.Progress, 1f - Edge));
            }

            // ---------------------------------------------------------------- progress
            var moving = fx.Clip(check.Prefix + " moving", clip =>
            {
                clip.Parameter(check.Progress, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                check.Look?.Invoke(clip);
            });
            if (Mathf.Abs(moving.length - 1f) > 0.001f)
                throw new InvalidOperationException(check.Name + "'s look runs for " + moving.length + " s; it has to be one second, empty to full.");

            var latchedFor = spec.Latch && spec.ResetAfter > 0f ? spec.ResetAfter : 1f / 60f;
            var layer = fx.Layer(title);
            var empty = layer.State("Empty", Frozen(fx, moving, 0f, check.Prefix + " empty", 1f / 60f));
            var move = layer.State("Moving", moving).SpeedFrom(check.Rate);
            var full = layer.State("Full", Frozen(fx, moving, 1f, check.Prefix + " full", latchedFor));

            // With the bit synced, the wearer's copy decides when the check
            // is full and everyone else's follows it there and back.
            TransitionBuilder Mine(TransitionBuilder transition) => check.Sync ? transition.IfTrue(IsLocal) : transition;

            empty.To(move).Greater(check.Rate, Still);
            move.To(empty).Less(check.Progress, Edge).Less(check.Rate, Still);
            Mine(move.To(full).Greater(check.Progress, 1f - Edge).Greater(check.Rate, -Still));
            if (!spec.Latch)
            {
                // Only when the contacts ask for it, or it is left alone to
                // fade: a rate left over from before it was full is not a
                // reason to leave.
                Mine(full.To(move).StartAt(1f - Edge).Less(check.Rate, -Still).Greater(check.Drive, 1.5f));
            }
            else if (spec.ResetAfter > 0f)
            {
                Mine(full.To(empty).AfterTime(1f));
            }

            if (keys)
            {
                // A master key acts as it enters, once. Striking is the
                // moment; held is the key still being there.
                var keyring = fx.Layer(title + " Keys");
                var away = keyring.State("Away");
                var completes = keyring.State("Completes", fx.Clip(check.Prefix + " struck complete",
                    clip => clip.Parameter(check.Strike, AnimationCurve.Constant(0f, 0.1f, 1f))));
                var resets = keyring.State("Resets", fx.Clip(check.Prefix + " struck reset",
                    clip => clip.Parameter(check.Strike, AnimationCurve.Constant(0f, 0.1f, 2f))));
                var held = keyring.State("Held");
                away.To(completes).Greater(check.Completes, 0.5f)
                    .Or().Greater(check.Toggles, 0.5f).Less(check.Progress, 1f - Edge);
                away.To(resets).Greater(check.Resets, 0.5f)
                    .Or().Greater(check.Toggles, 0.5f).Greater(check.Progress, 1f - Edge);
                completes.To(held).AfterTime(1f);
                resets.To(held).AfterTime(1f);
                held.To(away).Less(check.Completes, 0.5f).Less(check.Resets, 0.5f).Less(check.Toggles, 0.5f);

                Mine(layer.Any(full).Greater(check.Strike, 0.5f).Less(check.Strike, 1.5f));
                layer.Any(empty).Greater(check.Strike, 1.5f);
            }

            check.EmptyWhile?.Invoke(layer.Any(empty));

            if (check.Sync)
            {
                layer.Any(full).IfFalse(IsLocal).IfTrue(check.Done);
                if (spec.Latch)
                {
                    full.To(empty).IfFalse(IsLocal).IfFalse(check.Done);
                }
                else
                {
                    // No longer full for the wearer: being undone, or put back to empty.
                    full.To(move).StartAt(1f - Edge).IfFalse(IsLocal).IfFalse(check.Done).Less(check.Rate, -Still);
                    full.To(empty).IfFalse(IsLocal).IfFalse(check.Done).Greater(check.Rate, -Still);
                }

                Announce(full, check.Done, true);
                Announce(move, check.Done, false);
                Announce(empty, check.Done, false);
            }
        }

        /// <summary>The wearer's client sets a synced bool on entering a state.</summary>
        private static void Announce(StateBuilder state, string parameter, bool value)
        {
            state.Behaviour<VRCAvatarParameterDriver>(driver =>
            {
                driver.localOnly = true;
                driver.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = parameter,
                    value = value ? 1f : 0f,
                });
            });
        }

        /// <summary>One moment of a clip, held: every curve at the value it has then.</summary>
        private static AnimationClip Frozen(ControllerBuilder fx, AnimationClip source, float time, string name, float seconds)
        {
            return fx.Clip(name, clip =>
            {
                foreach (var binding in AnimationUtility.GetCurveBindings(source))
                {
                    var value = AnimationUtility.GetEditorCurve(source, binding).Evaluate(time);
                    clip.Curve(binding.path, binding.type, binding.propertyName, AnimationCurve.Constant(0f, seconds, value));
                }
            });
        }
    }
}
