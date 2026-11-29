using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using Wirenook.Assets;
using Wirenook.Assets.Editor;
using Wirenook.WorldSync.Editor;

namespace Wirenook.SkillChecks.Avatar.Editor
{
    /// <summary>
    /// Generates the package's avatar demo, a drop-in feature made of four
    /// skill checks: a campfire to set down in the world, a match to light
    /// it with, and a marshmallow on a stick.
    ///
    /// - The fire catches from anything tagged Fire or Hot held in it for
    ///   two and a half seconds, dies back if it is left half lit, and is
    ///   put out by Water or Wet. Lit, it is Fire and Hot itself.
    /// - The marshmallow toasts in five seconds at the heart of a fire and
    ///   four times as slowly at its edge. Once it is toasted the same
    ///   heat starts to burn it: the second check waits on the first.
    /// - Burnt, it is alight, and is Fire and Hot itself: held in the
    ///   logs it lights the fire as the match does.
    /// - A head eats it, the wearer's or anyone's, and there is a fresh
    ///   one on the stick.
    /// - The match's flame and the marshmallow's stand straight up
    ///   whichever way the hand holding them is turned.
    ///
    /// Everything the checks touch is VRChat's standard contact tags, so
    /// another avatar's lighter lights this fire and this fire toasts
    /// whatever else listens for heat.
    /// </summary>
    public static class SkillChecksBuild
    {
        public const string Package = "Packages/net.wirenook.contacts";
        private const string Models = Package + "/Models";
        private const string Generated = Package + "/Generated";
        private const string Prefabs = Package + "/Prefabs";

        public const string CampfirePrefab = Prefabs + "/Wirenook Campfire.prefab";

        private const string FireOut = "WN/Campfire";
        private const string MatchOut = "WN/Campfire/Match";
        private const string SkewerOut = "WN/Campfire/Skewer";

        /// <summary>How done the marshmallow is: 0 fresh, a half toasted, 1 burnt.</summary>
        private const string Doneness = "WN/Campfire/Doneness";

        private const string Toasted = "@toasted";
        private const string Eaten = "@eaten";

        [MenuItem("Tools/Wirenook/Skill Checks/Rebuild")]
        public static void Rebuild()
        {
            AssetFolders.Ensure(Generated);
            AssetFolders.Ensure(Prefabs);
            Campfire();
            AssetDatabase.SaveAssets();
            Debug.Log("[skill-checks] Rebuilt the campfire.");
        }

        /// <summary>A curve that holds each value until the next key.</summary>
        private static AnimationCurve Steps(params (float time, float value)[] keys)
        {
            return new AnimationCurve(keys.Select(key => new Keyframe(key.time, key.value, float.PositiveInfinity, float.PositiveInfinity)).ToArray());
        }

        private static AnimationCurve Flat(float seconds, float value) => AnimationCurve.Constant(0f, seconds, value);

        private static AnimationCurve Eased(params (float time, float value)[] keys)
        {
            var curve = new AnimationCurve(keys.Select(key => new Keyframe(key.time, key.value)).ToArray());
            for (var key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
            return curve;
        }

        private static VRCContactSender Sender(GameObject holder, float radius, params string[] tags)
        {
            var sender = FeaturePrefab.Ensure<VRCContactSender>(holder);
            sender.shapeType = ContactBase.ShapeType.Sphere;
            sender.radius = radius;
            sender.localOnly = false;
            sender.collisionTags = tags.ToList();
            return sender;
        }

        /// <summary>
        /// Keeps a flame standing straight up whichever way the hand that
        /// holds it is turned. The flame is a part of a held model and was
        /// modelled standing on it, so it leaned with the hand: a match held
        /// in a fist burnt sideways. Its bone now takes its rotation from an
        /// object that stands with the avatar, which turns but never tips,
        /// through a constraint; every viewer's client works that out, so
        /// nothing is synced, and it costs nothing while the flame is
        /// scaled away.
        /// </summary>
        private static void Upright(GameObject root, GameObject model, Transform flame)
        {
            // Which way the flame was modelled to stand, as its own bone sees it.
            var stands = flame.InverseTransformDirection(model.transform.up);
            // The source carries the whole of the turn, so the constraint needs no
            // offset: the flame's bone takes the source's rotation as it is, which
            // is the avatar's heading turned so that the flame's up is the world's.
            var level = FeaturePrefab.Child(root, "Level " + flame.name);
            level.transform.localPosition = Vector3.zero;
            level.transform.localRotation = Quaternion.FromToRotation(stands, Vector3.up);
            var stand = FeaturePrefab.Ensure<VRCRotationConstraint>(flame.gameObject);
            stand.ClearSources();
            stand.AddSource(new VRCConstraintSource { SourceTransform = level.transform, Weight = 1f });
            stand.RotationAtRest = flame.localEulerAngles;
            stand.RotationOffset = Vector3.zero;
            stand.IsActive = true;
            // Unlocked constraints re-measure their offset instead of moving the object.
            stand.Locked = true;
        }

        private static void Campfire()
        {
            SyncedAnchor.Prepare();
            FeaturePrefab.Edit(CampfirePrefab, root =>
            {
                // ---------------------------------------------------------------- the checks
                var fire = new AvatarCheck("fire", new CheckSpec
                {
                    AdvanceRate = 1f / 2.5f,
                    CancelRate = 1f / 1.2f,
                    // Half lit and left alone, it dies back.
                    IdleRate = -1f / 6f,
                    CancelTags = new[] { SkillTags.Water, SkillTags.Wet },
                }.Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot)))
                {
                    Sync = true,
                    // Picked up again, it is out.
                    EmptyWhile = stowed => stowed.IfFalse(FireOut),
                };

                // Held to a mouth for a third of a second. It stays eaten
                // while the head is there, and for a moment after.
                var eaten = new AvatarCheck("eaten", new CheckSpec
                {
                    AdvanceRate = 1f / 0.35f,
                    IdleRate = -1f / 0.3f,
                    CompleteRate = -1f / 0.8f,
                }.Need(TagGroup.AnyOf(SkillTags.Head)))
                {
                    EmptyWhile = stowed => stowed.IfFalse(SkewerOut),
                };

                var toasted = new AvatarCheck("toasted", new CheckSpec
                {
                    AdvanceRate = 1f / 5f,
                    ProximityWeight = 0.75f,
                    ProximitySteps = 0,
                    // Eaten undoes it, at once: there is a fresh one on the stick.
                    CancelRate = 1f / 0.2f,
                    CancelTags = new[] { Eaten },
                }.Signal(SignalSpec.WhenComplete(Eaten))
                    .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot)))
                {
                    Sync = true,
                    EmptyWhile = stowed => stowed.IfFalse(SkewerOut),
                };
                toasted.Signals[Eaten] = eaten;

                // The same heat, once it is toasted.
                var burnt = new AvatarCheck("burnt", new CheckSpec
                {
                    AdvanceRate = 1f / 4f,
                    ProximityWeight = 0.75f,
                    ProximitySteps = 0,
                    CancelRate = 1f / 0.2f,
                    CancelTags = new[] { Eaten },
                }.Signal(SignalSpec.WhenComplete(Eaten))
                    .Signal(SignalSpec.WhenComplete(Toasted))
                    .Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot))
                    .Need(TagGroup.AnyOf(Toasted)))
                {
                    Sync = true,
                    Hears = toasted,
                    EmptyWhile = stowed => stowed.IfFalse(SkewerOut),
                };
                burnt.Signals[Eaten] = eaten;
                burnt.Signals[Toasted] = toasted;

                // ---------------------------------------------------------------- the fire, set down in the world
                var carry = FeaturePrefab.Child(root, "Carry");
                carry.transform.localPosition = new Vector3(0f, 0f, 1.1f);
                var anchor = FeaturePrefab.Child(root, "Anchor");
                var rig = SyncedAnchor.Configure(root, anchor, carry.transform, FireOut);
                // One mesh, so one material slot: the flame, the spark and
                // the smoke are parts the material grows out of the logs.
                const int flame = 0, spark = 1, smoke = 2;
                var hearth = OnePieceProp.Build(anchor, Models + "/campfire.fbx", Generated,
                    "Campfire.Flame+Campfire.Embers", "Campfire.Spark", "Campfire.Smoke").transform;
                var hearthPath = FeaturePrefab.PathTo(root, hearth);

                // Where a match is held to it: among the logs.
                var kindling = FeaturePrefab.Child(hearth.gameObject, "Kindling");
                kindling.transform.position = hearth.position + hearth.up * 0.18f;
                AvatarSkillCheck.Receiver(kindling, fire, 0.26f);

                // What it gives off once it burns: a small hot heart, so that
                // how near the middle a marshmallow is held is what counts.
                var heat = FeaturePrefab.Child(hearth.gameObject, "Heat");
                heat.transform.position = hearth.position + hearth.up * 0.26f;
                Sender(heat, 0.12f, SkillTags.Fire, SkillTags.Hot);
                heat.SetActive(false);
                var heatPath = FeaturePrefab.PathTo(root, heat.transform);

                fire.Look = clip =>
                {
                    OnePieceProp.Show(clip, hearthPath, flame, Eased((0f, 0f), (0.2f, 0.3f), (0.85f, 0.8f), (1f, 1f)));
                    // The flame never stands still.
                    OnePieceProp.Sway(clip, hearthPath, Flat(1f, 0.1f));
                    // Hot only once it is alight.
                    clip.Active(heatPath, Steps((0f, 0f), (1f, 1f)));
                };

                WirenookSounds.Source(anchor, shared: false);
                var hearthSound = FeaturePrefab.PathTo(root, anchor.transform) + "/" + WirenookSounds.SourceName;

                // ---------------------------------------------------------------- the match
                var matchMount = FeaturePrefab.Child(root, "Match Mount");
                FeaturePrefab.AttachToBone(matchMount, HumanBodyBones.RightHand);
                var matchGrip = FeaturePrefab.Child(matchMount, "Grip");
                var matchFit = FeaturePrefab.Ensure<WirenookHandGrip>(matchGrip);
                matchFit.hand = HumanBodyBones.RightHand;
                matchFit.held = new List<WirenookHeldWhen> { WirenookHeldWhen.On(MatchOut) };
                matchFit.curl = 0.9f;
                matchFit.indexCurl = 0.85f;
                var matchModel = FeaturePrefab.Model(matchGrip, Models + "/match.fbx");
                var match = FeaturePrefab.Bone(matchModel, "Match");
                var matchFlame = FeaturePrefab.Bone(matchModel, "Match.Flame");
                var matchFlameUp = matchFlame.InverseTransformDirection(matchModel.transform.up);
                Upright(root, matchModel, matchFlame);
                var strike = FeaturePrefab.Child(match.gameObject, "Light");
                strike.transform.position = matchFlame.position;
                Sender(strike, 0.035f, SkillTags.Fire, SkillTags.Hot);

                // ---------------------------------------------------------------- the marshmallow
                var skewerMount = FeaturePrefab.Child(root, "Skewer Mount");
                FeaturePrefab.AttachToBone(skewerMount, HumanBodyBones.LeftHand);
                var skewerGrip = FeaturePrefab.Child(skewerMount, "Grip");
                var skewerFit = FeaturePrefab.Ensure<WirenookHandGrip>(skewerGrip);
                skewerFit.hand = HumanBodyBones.LeftHand;
                skewerFit.held = new List<WirenookHeldWhen> { WirenookHeldWhen.On(SkewerOut) };
                skewerFit.curl = 0.9f;
                skewerFit.indexCurl = 0.85f;
                var skewerModel = FeaturePrefab.Model(skewerGrip, Models + "/skewer.fbx");
                var skewer = FeaturePrefab.Bone(skewerModel, "Skewer");
                var stages = new[] { "White", "Tan", "Golden", "Dark", "Burnt" }
                    .Select(stage => FeaturePrefab.PathTo(root, FeaturePrefab.Bone(skewerModel, "Skewer." + stage))).ToList();
                var alight = FeaturePrefab.Bone(skewerModel, "Skewer.Flame");
                var alightUp = alight.InverseTransformDirection(skewerModel.transform.up);
                Upright(root, skewerModel, alight);
                var alightPath = FeaturePrefab.PathTo(root, alight);
                var sweet = FeaturePrefab.Child(skewer.gameObject, "Marshmallow");
                sweet.transform.position = FeaturePrefab.Bone(skewerModel, "Skewer.White").position;
                Sender(sweet, 0.03f, SkillTags.ConsumableFood);
                // Wide, and read by nearness: it starts to warm a hand's
                // breadth from the fire's heart and toasts fastest in it.
                AvatarSkillCheck.Receiver(FeaturePrefab.Child(sweet, "Warmth"), toasted, 0.25f);
                AvatarSkillCheck.Receiver(FeaturePrefab.Child(sweet, "Bite"), eaten, 0.07f);
                // Burnt, it is on fire, and what is on fire lights things: the
                // logs it is held in, a shield, whatever listens for heat.
                var aflame = FeaturePrefab.Child(sweet, "Alight");
                Sender(aflame, 0.05f, SkillTags.Fire, SkillTags.Hot);
                aflame.SetActive(false);
                var aflamePath = FeaturePrefab.PathTo(root, aflame.transform);

                WirenookSounds.Source(root);

                // ---------------------------------------------------------------- the animator
                var fx = ControllerBuilder.Rebuild(Generated + "/campfire-fx.controller");
                fx.Bool(FireOut).Bool(MatchOut).Bool(SkewerOut).Float(Doneness);

                rig.DropLayers(fx, "Campfire", FireOut, hearthPath);
                PopToggle.Layer(fx, "Campfire Match", MatchOut, FeaturePrefab.PathTo(root, match));
                PopToggle.Layer(fx, "Campfire Skewer", SkewerOut, FeaturePrefab.PathTo(root, skewer));

                // The match's flame never holds still; it is out of sight with the match.
                fx.Layer("Campfire Match Flame").State("Flickering",
                    fx.Clip("match flame flickering", clip => Flicker.Add(clip, FeaturePrefab.PathTo(root, matchFlame), seed: 1, up: matchFlameUp)));

                foreach (var check in new[] { fire, eaten, toasted, burnt }) AvatarSkillCheck.Layers(fx, check);

                // What the fire does besides growing: a spark as it catches,
                // its crackle, a hiss under water and smoke as it goes out.
                AnimationClip Moment(string name, float seconds, AnimationCurve sparkSize = null, AnimationCurve smokeSize = null) =>
                    fx.Clip("campfire " + name, clip =>
                    {
                        OnePieceProp.Show(clip, hearthPath, spark, sparkSize ?? Flat(seconds, 0f));
                        OnePieceProp.Show(clip, hearthPath, smoke, smokeSize ?? Flat(seconds, 0f));
                    });

                var moments = fx.Layer("Campfire Moments");
                var cold = moments.State("Cold", Moment("cold", 1f / 60f));
                // A flame held to it is heard before the fire is seen to have
                // caught: a quiet crackle that comes and goes with the flame.
                var taking = moments.State("Taking", Moment("taking", 1f / 60f));
                var catching = moments.State("Catching", Moment("catching", 0.45f,
                    // Larger than modelled: it sits in the crook of the logs, and only what clears them is seen.
                    sparkSize: Eased((0f, 0f), (0.12f, 1.7f), (0.3f, 1.3f), (0.45f, 0f))));
                var burning = moments.State("Burning", Moment("burning", 1f / 60f));
                var doused = moments.State("Doused", Moment("doused", 1f / 60f));
                var fading = moments.State("Fading", Moment("fading", 1f / 60f));
                var smoking = moments.State("Smoking", Moment("smoking", 1.8f,
                    smokeSize: Eased((0f, 0f), (0.4f, 1f), (1.2f, 1.1f), (1.8f, 0f))));
                WirenookSounds.PlayOnEnter(taking, hearthSound, "crackle", volume: 0.35f, loop: true);
                WirenookSounds.PlayOnEnter(catching, hearthSound, "whoosh");
                WirenookSounds.PlayOnEnter(burning, hearthSound, "crackle", loop: true);
                WirenookSounds.PlayOnEnter(doused, hearthSound, "sizzle");
                WirenookSounds.StopOnEnter(fading, hearthSound);
                WirenookSounds.PlayOnEnter(smoking, hearthSound, "poof");
                WirenookSounds.StopOnEnter(cold, hearthSound);
                cold.To(catching).Greater(fire.Progress, 0.999f).IfTrue(FireOut);
                cold.To(taking).Greater(fire.Progress, 0.04f).IfTrue(FireOut);
                taking.To(catching).Greater(fire.Progress, 0.999f).IfTrue(FireOut);
                taking.To(cold).Less(fire.Progress, 0.02f);
                taking.To(cold).IfFalse(FireOut);
                catching.To(burning).AfterTime(1f);
                // Being put out is the contacts asking for it; anything else is dying down.
                burning.To(doused).Less(fire.Progress, 0.999f).Greater(fire.Drive, 1.5f).Less(fire.Drive, 2.5f);
                burning.To(fading).Less(fire.Progress, 0.999f).Less(fire.Drive, 1.5f)
                    .Or().Less(fire.Progress, 0.999f).Greater(fire.Drive, 2.5f);
                foreach (var dying in new[] { doused, fading })
                {
                    dying.To(burning).Greater(fire.Progress, 0.999f);
                    dying.To(smoking).Less(fire.Progress, 0.02f).IfTrue(FireOut);
                    dying.To(cold).IfFalse(FireOut);
                }

                smoking.To(cold).AfterTime(1f);

                // How done the marshmallow is: half for toasted, half for burnt.
                var half = fx.Clip("marshmallow half done", clip => clip.Parameter(Doneness, 0.5f));
                var doneness = fx.Direct("marshmallow doneness", AvatarSkillCheck.One, half, half);
                var parts = doneness.children;
                parts[0].directBlendParameter = toasted.Progress;
                parts[1].directBlendParameter = burnt.Progress;
                doneness.children = parts;
                fx.Layer("Marshmallow Doneness").State("Adding", doneness);

                // One of five marshmallows shows, by how done it is.
                var showing = fx.Clip("marshmallow by doneness", clip =>
                {
                    var turns = new[] { 0f, 0.2f, 0.5f, 0.75f, 0.995f };
                    for (var stage = 0; stage < stages.Count; stage++)
                    {
                        var keys = new List<(float, float)> { (0f, stage == 0 ? 1f : 0f) };
                        if (stage > 0) keys.Add((turns[stage], 1f));
                        if (stage + 1 < stages.Count) keys.Add((turns[stage + 1], 0f));
                        keys.Add((1f, stage + 1 == stages.Count ? 1f : 0f));
                        PopToggle.Scale(clip, stages[stage], Steps(keys.ToArray()));
                    }

                    // Burnt, it is alight (its flame is the next layer's).
                    clip.Active(aflamePath, Steps((0f, 0f), (0.995f, 1f), (1f, 1f)));
                });
                var marshmallow = fx.Layer("Marshmallow");
                var there = marshmallow.State("There", showing).MotionTime(Doneness);
                var gone = marshmallow.State("Gone", fx.Clip("marshmallow eaten", clip =>
                {
                    foreach (var stage in stages) PopToggle.Scale(clip, stage, Flat(1f / 60f, 0f));
                    clip.Active(aflamePath, false);
                }));
                WirenookSounds.PlayOnEnter(gone, WirenookSounds.SourceName, "nom");
                there.To(gone).Greater(eaten.Progress, 0.999f);
                gone.To(there).Less(eaten.Progress, 0.05f);

                // Burnt, it burns, and the flame never holds still. Its own
                // layer, because the layer above plays by how done it is
                // and cannot loop.
                var flameLayer = fx.Layer("Marshmallow Flame");
                var outFlame = flameLayer.State("Out", fx.Clip("marshmallow flame out", clip => PopToggle.Scale(clip, alightPath, Flat(1f / 60f, 0f))));
                var inFlame = flameLayer.State("Burning", fx.Clip("marshmallow flame burning", clip => Flicker.Add(clip, alightPath, seed: 2, up: alightUp)));
                outFlame.To(inFlame).Greater(Doneness, 0.994f).Less(eaten.Progress, 0.999f);
                inFlame.To(outFlame).Less(Doneness, 0.994f);
                inFlame.To(outFlame).Greater(eaten.Progress, 0.999f);

                // Heard at each turn it takes: a tick as it first colours, a
                // note when it is just right, a hiss when it has gone too far
                // and a rush of flame as it catches. They fall where the
                // marshmallow changes to the eye, so the ear says when to look.
                var cues = fx.Layer("Marshmallow Cues");
                var raw = cues.State("Raw");
                var colouring = cues.State("Colouring");
                var ready = cues.State("Ready");
                var dark = cues.State("Dark");
                var spoilt = cues.State("Spoilt");
                WirenookSounds.PlayOnEnter(colouring, WirenookSounds.SourceName, "pop-in", volume: 0.6f);
                WirenookSounds.PlayOnEnter(ready, WirenookSounds.SourceName, "chime");
                WirenookSounds.PlayOnEnter(dark, WirenookSounds.SourceName, "sizzle");
                WirenookSounds.PlayOnEnter(spoilt, WirenookSounds.SourceName, "whoosh");
                raw.To(colouring).Greater(Doneness, 0.199f);
                colouring.To(ready).Greater(Doneness, 0.499f);
                ready.To(dark).Greater(Doneness, 0.749f);
                dark.To(spoilt).Greater(Doneness, 0.994f);
                foreach (var turned in new[] { colouring, ready, dark, spoilt }) turned.To(raw).Less(Doneness, 0.1f);

                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
                FeaturePrefab.Parameters(root, rig.Parameters()
                    .Prepend(FeaturePrefab.SyncedBool(FireOut))
                    .Append(FeaturePrefab.SyncedBool(MatchOut))
                    .Append(FeaturePrefab.SyncedBool(SkewerOut))
                    .Concat(new[] { fire, eaten, toasted, burnt }.SelectMany(AvatarSkillCheck.Parameters))
                    .ToArray());

                FeaturePrefab.InstallMenu(root);
                FeaturePrefab.MenuFolder(root, "Campfire", "campfire");
                FeaturePrefab.MenuToggle(FeaturePrefab.Child(root, "Menu Fire"), "Campfire", "campfire", FireOut);
                FeaturePrefab.MenuToggle(FeaturePrefab.Child(root, "Menu Match"), "Match", "match", MatchOut);
                FeaturePrefab.MenuToggle(FeaturePrefab.Child(root, "Menu Skewer"), "Marshmallow", "marshmallow", SkewerOut);
                FeaturePrefab.Describe(root, "campfire", "Campfire", "campfire", "campfire", 12, joinAvatarMesh: true, pcOnly: true);
            });
        }
    }
}
