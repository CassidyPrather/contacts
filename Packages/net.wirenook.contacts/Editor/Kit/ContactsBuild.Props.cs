using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using Wirenook.Assets;
using Wirenook.Assets.Editor;
using Wirenook.WorldSync.Editor;

namespace Wirenook.Contacts.Editor
{
    public static partial class ContactsBuild
    {
        public const string ShieldPrefab = Prefabs + "/Wirenook Burning Shield.prefab";
        public const string RangePrefab = Prefabs + "/Wirenook Target Range.prefab";
        public const string BundlePrefab = Prefabs + "/Wirenook Contacts.prefab";

        private const string ShieldOut = "WN/Shield";
        private const string ShieldTouch = "WN/ShieldTouch";
        private const string RangeOut = "WN/Range";
        private const string RangeStill = "WN/RangeStill";
        private const string RangeMover = "WN/RangeMover";

        /// <summary>Seconds of fire or heat that char the shield one stage further.</summary>
        private const float CharSeconds = 1.2f;

        /// <summary>Seconds a struck target lies flat before it stands up again.</summary>
        private const float DownSeconds = 2f;

        /// <summary>
        /// Degrees about the left-right axis that tip a target over
        /// backwards, away from whoever stands in front of the stand.
        /// </summary>
        private const float TipDegrees = -84f;

        private static readonly string[] HitTags = { Tags.Projectile, Tags.Damage, Tags.DamageBlunt, Tags.DamageSharp, Tags.Weapon };

        /// <summary>
        /// A round wooden shield on the back of the left hand, tagged
        /// Shield for anything that cares, which burns. Fire or heat held
        /// against it chars it a stage at a time, with flames along its
        /// edge while it is being heated; a fourth stage burns it to a
        /// scatter of ash, and a few seconds later a fresh one grows back.
        /// Water washes the char off at any stage short of that. Anything
        /// tagged as damage, a weapon or a projectile clonks off it.
        ///
        /// The burning is a progress bar an avatar keeps without a number:
        /// each stage is a state, heating is a state with a clock in it,
        /// and taking the heat away drops back to the stage reached. Every
        /// viewer's client works it out from its own contacts, so nothing
        /// is synced beyond the shield being out, and someone who arrives
        /// halfway sees a clean shield until it is next heated.
        /// </summary>
        public static void Shield()
        {
            FeaturePrefab.Edit(ShieldPrefab, root =>
            {
                var mount = FeaturePrefab.Child(root, "Mount");
                FeaturePrefab.AttachToBone(mount, HumanBodyBones.LeftHand);
                var grip = FeaturePrefab.Child(mount, "Grip");
                var fit = FeaturePrefab.Ensure<WirenookHandGrip>(grip);
                fit.hand = HumanBodyBones.LeftHand;
                // The strap lies across the palm; the shield rides on the back of the hand.
                fit.alongFingers = 0.05f;
                fit.intoPalm = 0f;
                fit.held = new List<WirenookHeldWhen> { WirenookHeldWhen.On(ShieldOut) };
                fit.curl = 0.75f;
                fit.indexCurl = 0.75f;

                var model = FeaturePrefab.Model(grip, Models + "/shield.fbx");
                var body = FeaturePrefab.Bone(model, "Shield");
                var disc = FeaturePrefab.Bone(model, "Shield.Disc");
                var scorches = Enumerable.Range(1, 3).Select(stage => FeaturePrefab.PathTo(root, FeaturePrefab.Bone(model, "Shield.Scorch" + stage))).ToList();
                var bodyPath = FeaturePrefab.PathTo(root, body);
                var discPath = FeaturePrefab.PathTo(root, disc);
                var flamePath = FeaturePrefab.PathTo(root, FeaturePrefab.Bone(model, "Shield.Flame"));
                var ashPath = FeaturePrefab.PathTo(root, FeaturePrefab.Bone(model, "Shield.Ash"));
                var clonkPath = FeaturePrefab.PathTo(root, FeaturePrefab.Bone(model, "Shield.Clonk"));

                // On the handle's bone at the middle of the face: there while
                // the shield is out, even when its disc has burnt away, and
                // switched off while it is put away.
                var face = FeaturePrefab.Child(body.gameObject, "Face");
                face.transform.position = disc.position;
                Sender(face, 0.27f, Tags.Shield);
                var feel = Receiver(FeaturePrefab.Child(face, "Receiver"), ShieldTouch,
                    new[] { Tags.Fire, Tags.Hot, Tags.Water, Tags.Wet }.Concat(HitTags).ToArray());
                feel.shapeType = ContactBase.ShapeType.Sphere;
                feel.radius = 0.3f;
                // A hand that holds a hot head to its own shield is the test.
                feel.allowSelf = true;

                WirenookSounds.Source(root);

                var hot = new[] { Touching(ShieldTouch, Tags.Fire), Touching(ShieldTouch, Tags.Hot) };
                var wet = new[] { Touching(ShieldTouch, Tags.Water), Touching(ShieldTouch, Tags.Wet) };
                var struck = HitTags.Select(tag => Touching(ShieldTouch, tag)).ToArray();

                var fx = ControllerBuilder.Rebuild(Generated + "/shield-fx.controller");
                fx.Bool(ShieldOut);
                foreach (var flag in hot.Concat(wet).Concat(struck)) fx.Bool(flag);

                var zero = AnimationCurve.Constant(0f, 1f / 60f, 0f);
                PopToggle.Layer(fx, "Shield", ShieldOut, bodyPath, (clip, phase) =>
                {
                    // Folded away here, and unfolded by the layers below.
                    foreach (var scorch in scorches) PopToggle.Scale(clip, scorch, zero);
                    PopToggle.Scale(clip, flamePath, zero);
                    PopToggle.Scale(clip, ashPath, zero);
                    PopToggle.Scale(clip, clonkPath, zero);
                    PopToggle.Scale(clip, discPath, AnimationCurve.Constant(0f, 1f / 60f, 1f));
                });

                AnimationClip Clip(string name, float seconds, int stage, bool burning, AnimationCurve discScale = null, AnimationCurve ashScale = null) =>
                    fx.Clip("shield " + name, clip =>
                    {
                        for (var i = 0; i < scorches.Count; i++) PopToggle.Scale(clip, scorches[i], Flat(seconds, i < stage ? 1f : 0f));
                        var flame = Flat(seconds, 0f);
                        if (burning)
                        {
                            // Flames that never hold still.
                            flame = new AnimationCurve();
                            for (var time = 0f; time < seconds + 0.01f; time += 0.12f)
                                flame.AddKey(time, Mathf.RoundToInt(time / 0.12f) % 2 == 0 ? 1f : 1.22f);
                        }

                        PopToggle.Scale(clip, flamePath, flame);
                        PopToggle.Scale(clip, discPath, discScale ?? Flat(seconds, 1f));
                        PopToggle.Scale(clip, ashPath, ashScale ?? Flat(seconds, 0f));
                    });

                ContactsWhile(fx, root, "Shield Contacts", ShieldOut, face);

                var layer = fx.Layer("Shield Burn");
                var stages = new List<StateBuilder>();
                var heating = new List<StateBuilder>();
                for (var stage = 0; stage <= 3; stage++)
                {
                    // The first state made is the layer's default: a clean shield.
                    stages.Add(layer.State("Charred " + stage, Clip("charred " + stage, 1f / 60f, stage, false)));
                    heating.Add(layer.State("Heating " + stage, Clip("heating " + stage, CharSeconds, stage, true)));
                }

                var washed = layer.State("Washed", Clip("washed", 0.3f, 0, false));
                WirenookSounds.PlayOnEnter(washed, WirenookSounds.SourceName, "splash");
                var burnt = layer.State("Burnt", Clip("burnt", 4f, 0, false,
                    new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.08f, 1.1f), new Keyframe(0.22f, 0f), new Keyframe(4f, 0f)),
                    new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 0f), new Keyframe(0.3f, 1.1f), new Keyframe(0.4f, 1f), new Keyframe(3.6f, 1f), new Keyframe(4f, 0f))));
                var regrow = layer.State("Regrow", Clip("regrow", PopToggle.AppearSeconds, 0, false, PopToggle.Overshoot(0f, 1f, PopToggle.AppearSeconds)));
                WirenookSounds.PlayOnEnter(burnt, WirenookSounds.SourceName, "poof");
                WirenookSounds.PlayOnEnter(regrow, WirenookSounds.SourceName, "pop-in");

                for (var stage = 0; stage <= 3; stage++)
                {
                    WirenookSounds.PlayOnEnter(heating[stage], WirenookSounds.SourceName, "sizzle");
                    // Water first: it beats fire held to the same spot.
                    Any(heating[stage].To(washed), wet);
                    if (stage > 0) Any(stages[stage].To(washed), wet);
                    Any(stages[stage].To(heating[stage]).IfTrue(ShieldOut), hot);
                    None(heating[stage].To(stages[stage]), hot);
                    heating[stage].To(stage < 3 ? stages[stage + 1] : burnt).AfterTime(1f);
                }

                washed.To(stages[0]).AfterTime(1f);
                burnt.To(regrow).AfterTime(1f);
                regrow.To(stages[0]).AfterTime(1f);

                // A knock: a burst of light on the face, and the sound of wood.
                var knock = fx.Layer("Shield Clonk");
                var quiet = knock.State("Quiet", fx.Clip("shield quiet", clip => PopToggle.Scale(clip, clonkPath, zero)));
                var clonk = knock.State("Clonk", fx.Clip("shield clonk", clip => PopToggle.Scale(clip, clonkPath,
                    new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.05f, 1.25f), new Keyframe(0.3f, 0f)))));
                var settled = knock.State("Settled", fx.Clip("shield settled", clip => PopToggle.Scale(clip, clonkPath, zero)));
                WirenookSounds.PlayOnEnter(clonk, WirenookSounds.SourceName, "bonk");
                Any(quiet.To(clonk).IfTrue(ShieldOut), struck);
                clonk.To(settled).AfterTime(1f);
                // One knock for each time something arrives, not one a frame while it rests there.
                None(settled.To(quiet), struck);
                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
                var parameters = new List<ParameterConfig> { FeaturePrefab.SyncedBool(ShieldOut), Unsynced(ShieldTouch) };
                parameters.AddRange(hot.Concat(wet).Concat(struck).Select(flag => Unsynced(flag)));
                FeaturePrefab.Parameters(root, parameters.ToArray());
                FeaturePrefab.InstallMenu(root);
                FeaturePrefab.MenuToggle(root, "Shield", "shield", ShieldOut);
                FeaturePrefab.Describe(root, "burning-shield", "Shield that burns", "shield", "burning shield", 18, joinAvatarMesh: true, pcOnly: true);
            });
        }

        /// <summary>
        /// Targets to set down and shoot at: a stand with a bullseye that
        /// has rabbit ears and a smaller target that rides a rail from side
        /// to side. Either one tips over backwards when anything tagged as a
        /// projectile, damage or a weapon touches it, with a burst and a
        /// ping, lies there two seconds and stands up again.
        ///
        /// The stand is a synced anchor (net.wirenook.world-sync): it is
        /// left in the world two and a half metres in front of the wearer,
        /// facing them, and stays there for everyone, late arrivals
        /// included. The tipping is each viewer's own, from their own
        /// contacts.
        /// </summary>
        public static void Range()
        {
            SyncedAnchor.Prepare();
            FeaturePrefab.Edit(RangePrefab, root =>
            {
                var carry = FeaturePrefab.Child(root, "Carry");
                carry.transform.localPosition = new Vector3(0f, 0f, 2.5f);
                // Turned to face the wearer.
                carry.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                var anchor = FeaturePrefab.Child(root, "Anchor");
                var rig = SyncedAnchor.Configure(root, anchor, carry.transform, RangeOut);
                var model = RigidProp.Build(anchor, Models + "/range.fbx", Generated);
                var stand = FeaturePrefab.Find(model, "Range");
                var still = FeaturePrefab.Find(model, "Range.Still");
                var mover = FeaturePrefab.Find(model, "Range.Mover");
                var stillPop = FeaturePrefab.Find(model, "Range.StillPop");
                var moverPop = FeaturePrefab.Find(model, "Range.MoverPop");

                // Each target's receiver sits at the middle of its face, which is where the model has its burst.
                var stillEye = FeaturePrefab.Child(still.gameObject, "Bullseye");
                var moverEye = FeaturePrefab.Child(mover.gameObject, "Bullseye");
                Target(stillEye, stillPop.position, 0.2f, RangeStill);
                Target(moverEye, moverPop.position, 0.15f, RangeMover);
                // The mover does without its burst: a mesh of its own is a
                // material slot of its own, and with it an avatar that carries
                // everything else in this package is one slot past Medium. It
                // still tips and pings.
                Object.DestroyImmediate(moverPop.gameObject);

                var anchorPath = FeaturePrefab.PathTo(root, anchor.transform);
                WirenookSounds.Source(anchor, shared: false);
                var sound = anchorPath + "/" + WirenookSounds.SourceName;

                var fx = ControllerBuilder.Rebuild(Generated + "/range-fx.controller");
                fx.Bool(RangeStill).Bool(RangeMover);
                rig.DropLayers(fx, "Target Range", RangeOut, FeaturePrefab.PathTo(root, stand));
                // Put away, the targets neither tip nor ping.
                ContactsWhile(fx, root, "Range Contacts", RangeOut, stillEye, moverEye);

                Tips(fx, "Range Still", RangeStill, FeaturePrefab.PathTo(root, still), FeaturePrefab.PathTo(root, stillPop), sound);
                Tips(fx, "Range Mover", RangeMover, FeaturePrefab.PathTo(root, mover), null, sound);

                // The mover rides its rail.
                // As far each way as the blocks at the rail's ends let the trolley go.
                const float middle = 0f, travel = 0.62f, period = 5f;
                var slide = fx.Layer("Range Rail");
                slide.State("Riding", fx.Clip("range riding", clip =>
                {
                    var path = FeaturePrefab.PathTo(root, mover);
                    var rest = mover.localPosition;
                    var along = new AnimationCurve(new Keyframe(0f, rest.x + middle - travel), new Keyframe(period / 2f, rest.x + middle + travel), new Keyframe(period, rest.x + middle - travel));
                    for (var key = 0; key < along.length; key++) along.SmoothTangents(key, 0f);
                    clip.Curve(path, typeof(Transform), "m_LocalPosition.x", along)
                        .Curve(path, typeof(Transform), "m_LocalPosition.y", Flat(period, rest.y))
                        .Curve(path, typeof(Transform), "m_LocalPosition.z", Flat(period, rest.z))
                        .Loop();
                }));
                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
                FeaturePrefab.Parameters(root, rig.Parameters()
                    .Prepend(FeaturePrefab.SyncedBool(RangeOut))
                    .Concat(new[] { Unsynced(RangeStill), Unsynced(RangeMover) }).ToArray());
                FeaturePrefab.InstallMenu(root);
                FeaturePrefab.MenuToggle(root, "Targets", "target", RangeOut);
                FeaturePrefab.Describe(root, "target-range", "Target range", "target", "target range", 16, pcOnly: true);
            });
        }

        private static void Target(GameObject holder, Vector3 centre, float radius, string parameter)
        {
            holder.transform.position = centre;
            var receiver = Receiver(holder, parameter, HitTags);
            receiver.shapeType = ContactBase.ShapeType.Sphere;
            receiver.radius = radius;
        }

        /// <summary>A target that goes over backwards when its receiver is touched, and gets up again.</summary>
        /// <param name="popPath">The burst that goes with it, or null for none.</param>
        private static void Tips(ControllerBuilder fx, string name, string parameter, string targetPath, string popPath, string sound)
        {
            AnimationClip Clip(string phase, AnimationCurve angle, AnimationCurve pop = null) => fx.Clip(name.ToLowerInvariant() + " " + phase, clip =>
            {
                var seconds = angle[angle.length - 1].time;
                clip.Curve(targetPath, typeof(Transform), "localEulerAnglesRaw.x", angle);
                if (popPath != null) PopToggle.Scale(clip, popPath, pop ?? Flat(seconds, 0f));
            });

            var layer = fx.Layer(name);
            var up = layer.State("Up", Clip("up", Flat(1f / 60f, 0f)));
            var fall = layer.State("Fall", Clip("fall",
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, TipDegrees), new Keyframe(0.2f, TipDegrees * 0.9f), new Keyframe(0.3f, TipDegrees)),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.04f, 1.3f), new Keyframe(0.3f, 0f))));
            var down = layer.State("Down", Clip("down", Flat(DownSeconds, TipDegrees)));
            var rise = layer.State("Rise", Clip("rise",
                new AnimationCurve(new Keyframe(0f, TipDegrees), new Keyframe(0.22f, 6f), new Keyframe(0.34f, -3f), new Keyframe(0.45f, 0f))));
            WirenookSounds.PlayOnEnter(fall, sound, "ping");
            up.To(fall).IfTrue(parameter);
            fall.To(down).AfterTime(1f);
            down.To(rise).AfterTime(1f);
            // Not straight back down under whatever is still resting on it.
            rise.To(up).AfterTime(1f).IfFalse(parameter);
        }

        /// <summary>Everything in the package behind one "Contacts" menu entry.</summary>
        private static void Bundle()
        {
            FeaturePrefab.Edit(BundlePrefab, root =>
            {
                FeaturePrefab.InstallMenu(root);
                FeaturePrefab.MenuFolder(root, "Contacts", "contacts");
                var wanted = new[] { TesterPrefab, ShieldPrefab, RangePrefab, ReactionsPrefab }
                    .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path)).ToList();
                foreach (var child in root.transform.Cast<Transform>().ToList())
                {
                    if (!wanted.Contains(PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject)))
                        Object.DestroyImmediate(child.gameObject);
                }

                for (var i = 0; i < wanted.Count; i++)
                {
                    var prefab = wanted[i];
                    var instance = root.transform.Cast<Transform>()
                                       .Select(child => child.gameObject)
                                       .FirstOrDefault(child => PrefabUtility.GetCorrespondingObjectFromSource(child) == prefab)
                                   ?? (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    // The menu lists them in the order they sit in.
                    instance.transform.SetSiblingIndex(i);
                    // Each installs itself at the top of the menu when used
                    // alone; inside the set the folder above does it.
                    var installer = instance.GetComponent<ModularAvatarMenuInstaller>();
                    if (installer != null) Object.DestroyImmediate(installer);
                }
            });
        }
    }
}
