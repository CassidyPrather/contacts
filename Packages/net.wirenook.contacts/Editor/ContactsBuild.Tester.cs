using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;
using Wirenook.Assets;
using Wirenook.Assets.Editor;

namespace Wirenook.Contacts.Editor
{
    public static partial class ContactsBuild
    {
        public const string TesterPrefab = Prefabs + "/Wirenook Contact Tester.prefab";

        private const string TesterOut = "WN/Tester";
        private const string TesterHead = "WN/Tester/Head";
        private const string TesterShot = "WN/Tester/Shot";
        private const string TesterFire = "WN/Tester/Fire";
        private const string TesterAmmo = "WN/Tester/Ammo";
        private const string TesterPull = "WN/Tester/Pull";
        private const string TesterLoad = "WN/Tester/Load";
        private const string TesterRay = "WN/Tester/Ray";
        private const string TesterNear = "WN/Tester/Near";

        /// <summary>What a shot's end point carries, for the floater to notice it has arrived. Nobody else's business.</summary>
        private const string ImpactTag = "WirenookImpact";

        private const int AmmoMost = 6;

        /// <summary>How far the dart's ray looks, the floater drifts and the lob carries, in metres.</summary>
        private const float DartRange = 30f;
        private const float FloatRange = 12f;
        private const float LobReach = 7f;

        /// <summary>Seconds a dart takes to arrive, the floater to cross its range, and the lob to come down.</summary>
        private const float DartSeconds = 0.12f;
        private const float FloatSeconds = 6f;
        private const float LobSeconds = 1.4f;

        /// <summary>
        /// Seconds before a shot in the air may be cut short by the next.
        /// Longer than the synced pulse that fired it stays up, or a shot
        /// would fire itself again.
        /// </summary>
        private const float Committed = 0.6f;

        /// <summary>One head for the tester's muzzle: what it is, what it emits and how it idles.</summary>
        private sealed class Head
        {
            public string Name;
            public string Bone;
            public string Icon;
            public string Sound;
            public string[] Tags;

            /// <summary>Adds the head's idle motion to a clip, on the bone at the given path, and returns its period.</summary>
            public Func<ClipBuilder, string, float> Idle;
        }

        /// <summary>
        /// In dial order. Between them, the pouch, the shots and the shield,
        /// every one of VRChat's object-trait tags is emitted by something
        /// in this package.
        /// </summary>
        private static readonly Head[] Heads =
        {
            new Head { Name = "Fire", Bone = "Tester.HeadFire", Icon = "trait-fire", Sound = "sizzle", Tags = new[] { Tags.Fire, Tags.Hot }, Idle = (clip, bone) => Throb(clip, bone, 0.28f, 1.14f) },
            new Head { Name = "Ice", Bone = "Tester.HeadIce", Icon = "trait-ice", Sound = "frost", Tags = new[] { Tags.Freezer, Tags.Cold }, Idle = (clip, bone) => Throb(clip, bone, 1.3f, 1.06f) },
            new Head { Name = "Water", Bone = "Tester.HeadWater", Icon = "trait-water", Sound = "splash", Tags = new[] { Tags.Water, Tags.Wet, Tags.ConsumableDrink }, Idle = (clip, bone) => Throb(clip, bone, 0.8f, 1.1f) },
            new Head { Name = "Wind", Bone = "Tester.HeadWind", Icon = "trait-wind", Sound = "whoosh", Tags = new[] { Tags.Wind }, Idle = (clip, bone) => Turn(clip, bone, "z", 0.45f) },
            new Head { Name = "Bonk", Bone = "Tester.HeadBonk", Icon = "trait-bonk", Sound = "boing", Tags = new[] { Tags.DamageBlunt, Tags.Damage, Tags.Weapon }, Idle = (clip, bone) => Spring(clip, bone, 0.7f) },
            new Head { Name = "Poke", Bone = "Tester.HeadPoke", Icon = "trait-poke", Sound = "boing", Tags = new[] { Tags.DamageSharp, Tags.Damage, Tags.Weapon }, Idle = (clip, bone) => Rock(clip, bone, "x", 1.1f, 9f) },
            new Head { Name = "Snack", Bone = "Tester.HeadSnack", Icon = "trait-snack", Sound = "collect", Tags = new[] { Tags.ConsumableFood, Tags.Consumable }, Idle = (clip, bone) => Rock(clip, bone, "x", 1.6f, 7f) },
            new Head { Name = "Brush", Bone = "Tester.HeadBrush", Icon = "trait-brush", Sound = "chime", Tags = new[] { Tags.Brush }, Idle = (clip, bone) => Rock(clip, bone, "y", 0.9f, 10f) },
            new Head { Name = "Dye", Bone = "Tester.HeadDye", Icon = "trait-dye", Sound = "splash", Tags = new[] { Tags.Dye }, Idle = (clip, bone) => Rock(clip, bone, "x", 0.9f, 12f) },
        };

        /// <summary>
        /// The shots, as the values of their parameter from 1. Zero is none
        /// chosen: the tester then only touches.
        /// </summary>
        private static readonly (string label, string icon)[] Shots =
        {
            ("Dart", "shot-dart"), ("Floater", "shot-floater"), ("Lob", "shot-lob"),
        };

        /// <summary>
        /// A hand tool for trying contacts: a chunky toy with a pistol grip
        /// that emits whichever of VRChat's standard traits its head is, by
        /// touch, and launches three kinds of thing.
        ///
        /// Heads. A dial picks one of nine heads for the muzzle, each a
        /// sender with that trait's tags: fire, ice, water, wind, a boxing
        /// glove (blunt damage), something pointy (sharp damage), a snack, a
        /// brush and a paint roller. Hold it against a receiver to test it.
        ///
        /// Shots. A fist (a trigger pull, on most controllers) fires, at
        /// one piece of ammunition a shot. The dart goes where a ray from
        /// the muzzle lands and sticks there, which is how to see what the
        /// world's surfaces are; the floater drifts ahead at two metres a
        /// second and pops against the first surface in its way; the lob
        /// arcs up along the aim and comes down at floor level seven metres
        /// out. Each carries a sender, tagged Projectile and, by kind,
        /// sharp damage, water or blunt damage.
        ///
        /// Ammunition. The hopper holds six. It fills one at a time when
        /// anything tagged Ammunition enters it: the pouch this adds to the
        /// wearer's hip, someone else's, or a crate in a world.
        ///
        /// Nothing in flight is simulated. A shot is an object whose
        /// position is a weighted mix of points that were frozen in the
        /// world when it was fired: muzzle and end for a straight line,
        /// muzzle, a point ahead and a point on the floor for an arc, which
        /// is a quadratic curve and so exactly the path of something
        /// thrown. One synced bit says "fire"; each viewer's client freezes
        /// those points where it sees the hand at that moment and plays the
        /// flight itself.
        /// </summary>
        public static void Tester()
        {
            FeaturePrefab.Edit(TesterPrefab, root =>
            {
                // ---- In the hand.
                var mount = FeaturePrefab.Child(root, "Mount");
                FeaturePrefab.AttachToBone(mount, HumanBodyBones.RightHand);
                var grip = FeaturePrefab.Child(mount, "Grip");
                var fit = FeaturePrefab.Ensure<WirenookHandGrip>(grip);
                fit.hand = HumanBodyBones.RightHand;
                fit.held = new List<WirenookHeldWhen> { WirenookHeldWhen.On(TesterOut) };
                // Round a pistol grip, the index finger a little straighter.
                fit.curl = 0.7f;
                fit.indexCurl = 0.45f;
                var model = FeaturePrefab.Model(grip, Models + "/tester.fbx");
                var body = FeaturePrefab.Bone(model, "Tester");
                var flash = FeaturePrefab.Bone(model, "Tester.Flash");
                var dial = FeaturePrefab.Bone(model, "Tester.Dial");
                var pips = Enumerable.Range(1, AmmoMost).Select(pip => FeaturePrefab.Bone(model, "Tester.Pip" + pip)).ToList();
                var bodyPath = FeaturePrefab.PathTo(root, body);
                var flashPath = FeaturePrefab.PathTo(root, flash);
                var dialPath = FeaturePrefab.PathTo(root, dial);

                // The muzzle, facing the way the model faces whatever the
                // bones' own axes are. On the body, not the flash: the flash
                // is scaled to nothing most of the time, and what hangs off
                // the muzzle has to keep its distance.
                var muzzle = FeaturePrefab.Child(body.gameObject, "Muzzle");
                muzzle.transform.position = flash.position;
                muzzle.transform.rotation = model.transform.rotation;
                var reach = FeaturePrefab.Child(muzzle, "Reach");
                reach.transform.localPosition = new Vector3(0f, 0f, LobReach);

                var heads = Heads.Select(head => FeaturePrefab.Bone(model, head.Bone)).ToList();
                var senders = new List<string>();
                for (var i = 0; i < Heads.Length; i++)
                {
                    var holder = FeaturePrefab.Child(heads[i].gameObject, "Sender");
                    // A hand's breadth ahead of the muzzle, where the head is.
                    holder.transform.position = muzzle.transform.TransformPoint(new Vector3(0f, 0f, 0.07f));
                    Sender(holder, 0.07f, Heads[i].Tags);
                    holder.SetActive(false);
                    senders.Add(FeaturePrefab.PathTo(root, holder.transform));
                }

                // The hopper takes ammunition from anything tagged for it.
                // Only the wearer's client counts; the count is synced.
                var hopper = FeaturePrefab.Child(body.gameObject, "Hopper");
                hopper.transform.position = pips.Aggregate(Vector3.zero, (sum, pip) => sum + pip.position) / pips.Count;
                var load = FeaturePrefab.Ensure<VRCContactReceiver>(hopper);
                load.shapeType = ContactBase.ShapeType.Sphere;
                load.radius = 0.07f;
                load.localOnly = true;
                load.allowSelf = true;
                load.allowOthers = true;
                load.collisionTags = new List<string> { Tags.Ammunition };
                load.receiverType = ContactReceiver.ReceiverType.OnEnter;
                load.minVelocity = 0f;
                load.parameter = TesterLoad;

                var ray = FeaturePrefab.Child(muzzle, "Ray");
                var hit = FeaturePrefab.Child(root, "Hit");
                var raycast = FeaturePrefab.Ensure<VRCRaycast>(ray);
                var serialized = new SerializedObject(raycast);
                serialized.FindProperty("version").enumValueIndex = 1; // 1.1: may hit players
                serialized.FindProperty("raycastDirection").vector3Value = Vector3.forward;
                serialized.FindProperty("distance").floatValue = DartRange;
                serialized.FindProperty("collisionMode").enumValueIndex = 2; // worlds and players
                serialized.FindProperty("resultTransform").objectReferenceValue = hit.transform;
                serialized.FindProperty("applyRotation").boolValue = false;
                serialized.FindProperty("behaviorOnMiss").enumValueIndex = 2; // snap to the far end
                serialized.FindProperty("parameter").stringValue = TesterRay;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                raycast.enabled = false;
                var rayPath = FeaturePrefab.PathTo(root, ray.transform);

                // ---- At the hip: ammunition to dip the hopper into.
                var hip = FeaturePrefab.Child(root, "Hip");
                AttachUpright(hip, HumanBodyBones.Hips);
                var place = FeaturePrefab.Child(hip, "Place");
                // The right hip of a figure about 1.7 m tall; it scales with the avatar.
                place.transform.localPosition = new Vector3(0.17f, 0.02f, 0.02f);
                var pouch = FeaturePrefab.Model(place, Models + "/pouch.fbx");
                var pouchBone = FeaturePrefab.Bone(pouch, "Pouch");
                var pouchPath = FeaturePrefab.PathTo(root, pouchBone);
                var rounds = FeaturePrefab.Child(pouchBone.gameObject, "Ammunition");
                rounds.transform.position = pouch.transform.TransformPoint(PouchOpening);
                Sender(rounds, 0.08f, Tags.Ammunition);

                // ---- In the world: the points a shot flies between.
                var launch = Frozen<VRCParentConstraint>(FeaturePrefab.Child(root, "Launch"), muzzle.transform);
                var far = FeaturePrefab.Child(launch, "Far");
                far.transform.localPosition = new Vector3(0f, 0f, FloatRange);
                var arc = FeaturePrefab.Child(launch, "Arc");
                arc.transform.localPosition = new Vector3(0f, 0f, LobReach * 0.55f);
                var impact = Frozen<VRCPositionConstraint>(FeaturePrefab.Child(root, "Impact"), hit.transform);
                Sender(FeaturePrefab.Child(impact, "Sender"), 0.15f, ImpactTag);
                // The floor under the wearer, the lob's reach ahead of the
                // muzzle: it follows the muzzle sideways and never up or down.
                var landing = Frozen<VRCPositionConstraint>(FeaturePrefab.Child(root, "Landing"), reach.transform);
                landing.GetComponent<VRCPositionConstraint>().AffectsPositionY = false;

                var shots = RigidProp.Build(launch, Models + "/shots.fbx", Generated);
                var dart = Flies(FeaturePrefab.Find(shots, "Shot.Dart"), launch.transform, impact.transform);
                var floater = Flies(FeaturePrefab.Find(shots, "Shot.Floater"), launch.transform, far.transform);
                var lob = Flies(FeaturePrefab.Find(shots, "Shot.Lob"), launch.transform, arc.transform, landing.transform);
                var burst = Flies(FeaturePrefab.Find(shots, "Shot.Impact"), impact.transform, landing.transform);
                Sender(FeaturePrefab.Child(dart.gameObject, "Sender"), 0.05f, Tags.Projectile, Tags.Damage, Tags.DamageSharp);
                Sender(FeaturePrefab.Child(floater.gameObject, "Sender"), 0.1f, Tags.Projectile, Tags.Water, Tags.Wet);
                Sender(FeaturePrefab.Child(lob.gameObject, "Sender"), 0.17f, Tags.Projectile, Tags.Damage, Tags.DamageBlunt);
                var near = FeaturePrefab.Ensure<VRCContactReceiver>(FeaturePrefab.Child(floater.gameObject, "Arrived"));
                near.shapeType = ContactBase.ShapeType.Sphere;
                near.radius = 0.12f;
                near.localOnly = false;
                near.allowSelf = true;
                near.allowOthers = false;
                near.collisionTags = new List<string> { ImpactTag };
                near.receiverType = ContactReceiver.ReceiverType.Constant;
                near.parameter = TesterNear;

                WirenookSounds.Source(root);

                // ---- The animator.
                var fx = ControllerBuilder.Rebuild(Generated + "/tester-fx.controller");
                fx.Bool(TesterOut).Int(TesterHead).Int(TesterShot).Bool(TesterFire).Int(TesterAmmo).Bool(TesterPull)
                    .Bool(TesterLoad).Bool(TesterRay + "_Hit").Bool(TesterNear).Bool("IsLocal").Int("GestureRight");

                var zero = AnimationCurve.Constant(0f, 1f / 60f, 0f);
                PopToggle.Layer(fx, "Tester", TesterOut, bodyPath, (clip, phase) =>
                {
                    // The layers below unfold these; this one keeps them folded
                    // whatever the tool is doing, and is what an optimiser
                    // sees scaling their bones.
                    foreach (var head in heads) PopToggle.Scale(clip, FeaturePrefab.PathTo(root, head), zero);
                    foreach (var pip in pips) PopToggle.Scale(clip, FeaturePrefab.PathTo(root, pip), zero);
                    PopToggle.Scale(clip, flashPath, zero);
                    PopToggle.Scale(clip, pouchPath, phase == "off" ? zero
                        : phase == "on" ? AnimationCurve.Constant(0f, 1f / 60f, 1f)
                        : phase == "appear" ? PopToggle.Overshoot(0f, 1f, PopToggle.AppearSeconds)
                        : PopToggle.Overshoot(1f, 0f, PopToggle.DisappearSeconds));
                    // The ray is only cast while there is a tool to cast it from.
                    clip.Constant(rayPath, typeof(VRCRaycast), "m_Enabled", phase == "on" ? 1f : 0f);
                });

                HeadLayer(fx, root, heads, senders, dialPath);
                AmmoLayers(fx, root, pips);
                TriggerLayer(fx);
                ShotLayer(fx, root, launch, impact, landing, dart, floater, lob, burst, flashPath);
                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
                FeaturePrefab.Parameters(root,
                    FeaturePrefab.SyncedBool(TesterOut), FeaturePrefab.SyncedInt(TesterHead), FeaturePrefab.SyncedInt(TesterShot),
                    FeaturePrefab.SyncedBool(TesterFire), FeaturePrefab.SyncedInt(TesterAmmo),
                    // A menu button the wearer alone needs.
                    new ParameterConfig { nameOrPrefix = TesterPull, syncType = ParameterSyncType.Bool, localOnly = true },
                    Unsynced(TesterLoad), Unsynced(TesterNear),
                    Unsynced(TesterRay + "_Hit"), Unsynced(TesterRay + "_Ratio"), Unsynced(TesterRay + "_Distance"));

                // The fist that fires is a button while the tool is out, not an expression.
                var claim = FeaturePrefab.Ensure<WirenookHandClaim>(root);
                claim.hand = WirenookHand.Right;
                claim.parameter = TesterOut;

                FeaturePrefab.InstallMenu(root);
                FeaturePrefab.MenuFolder(root, "Tester", "tester");
                FeaturePrefab.MenuToggle(FeaturePrefab.Child(root, "Menu Hold"), "Tester", "tester", TesterOut);
                var headMenu = FeaturePrefab.Child(root, "Menu Head");
                FeaturePrefab.MenuFolder(headMenu, "Head", "tester-head");
                // A menu toggle sets its value and, switched off, zero. So the
                // heads are 1 to 9 with zero meaning the first, and the shots 1
                // to 3 with zero meaning none.
                for (var i = 0; i < Heads.Length; i++)
                    FeaturePrefab.MenuToggle(FeaturePrefab.Child(headMenu, "Menu " + Heads[i].Name), Heads[i].Name, Heads[i].Icon, TesterHead, i + 1);
                var shotMenu = FeaturePrefab.Child(root, "Menu Shot");
                FeaturePrefab.MenuFolder(shotMenu, "Shot", "tester-shot");
                for (var i = 0; i < Shots.Length; i++)
                    FeaturePrefab.MenuToggle(FeaturePrefab.Child(shotMenu, "Menu " + Shots[i].label), Shots[i].label, Shots[i].icon, TesterShot, i + 1);
                // For hands whose controller never makes a fist on its own.
                FeaturePrefab.MenuButton(FeaturePrefab.Child(root, "Menu Fire"), "Fire", "tester-fire", TesterPull);

                FeaturePrefab.Describe(root, "contact-tester", "Contact tester", "tester", "contact tester", 24, joinAvatarMesh: true, pcOnly: true);
            });
        }

        /// <summary>
        /// Where the pouch's opening is, in its model's own space: what the
        /// hopper is dipped into. Set from the model's report.
        /// </summary>
        private static readonly Vector3 PouchOpening = new Vector3(0.038f, 0.07f, 0f);

        /// <summary>
        /// Makes an object follow a source until it is frozen where it is,
        /// by animating the constraint's <c>FreezeToWorld</c>.
        /// </summary>
        private static GameObject Frozen<T>(GameObject holder, Transform source) where T : VRCConstraintBase
        {
            var follow = FeaturePrefab.Ensure<T>(holder);
            follow.ClearSources();
            follow.AddSource(new VRCConstraintSource { SourceTransform = source, Weight = 1f });
            follow.IsActive = true;
            // Unlocked constraints re-measure their offset instead of moving the object.
            follow.Locked = true;
            follow.FreezeToWorld = false;
            follow.RebakeOffsetsWhenUnfrozen = false;
            return holder;
        }

        /// <summary>
        /// Puts a shot at a weighted mix of points, all weight on the first
        /// to begin with. The animator moves the weight along.
        /// </summary>
        private static Transform Flies(Transform shot, params Transform[] points)
        {
            var mix = FeaturePrefab.Ensure<VRCPositionConstraint>(shot.gameObject);
            mix.ClearSources();
            for (var i = 0; i < points.Length; i++)
                mix.AddSource(new VRCConstraintSource { SourceTransform = points[i], Weight = i == 0 ? 1f : 0f });
            mix.PositionOffset = Vector3.zero;
            mix.IsActive = true;
            mix.Locked = true;
            return shot;
        }

        /// <summary>
        /// One head out at a time, with its sender live, its idle motion
        /// playing and the dial turned to it. Entering a head plays its
        /// sound, so the dial is heard as well as seen.
        /// </summary>
        private static void HeadLayer(ControllerBuilder fx, GameObject root, List<Transform> heads, List<string> senders, string dialPath)
        {
            var layer = fx.Layer("Tester Head");
            AnimationClip Clip(int chosen) => fx.Clip("tester head " + (chosen < 0 ? "none" : Heads[chosen].Name.ToLowerInvariant()), clip =>
            {
                var period = 1f / 60f;
                for (var i = 0; i < Heads.Length; i++)
                {
                    var bone = FeaturePrefab.PathTo(root, heads[i]);
                    if (i == chosen) period = Heads[i].Idle(clip, bone);
                    else PopToggle.Scale(clip, bone, AnimationCurve.Constant(0f, 1f / 60f, 0f));
                }

                for (var i = 0; i < Heads.Length; i++)
                    clip.Curve(senders[i], typeof(GameObject), "m_IsActive", AnimationCurve.Constant(0f, period, i == chosen ? 1f : 0f));
                // Nine places, forty degrees apart, about the axis that runs from one side of the tool to the other.
                clip.Curve(dialPath, typeof(Transform), "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, period, 40f * Mathf.Max(chosen, 0)));
                if (chosen >= 0) clip.Loop();
            });

            var none = layer.State("None", Clip(-1));
            layer.Any(none).IfFalse(TesterOut);
            for (var i = 0; i < Heads.Length; i++)
            {
                var state = layer.State(Heads[i].Name, Clip(i));
                WirenookSounds.PlayOnEnter(state, WirenookSounds.SourceName, Heads[i].Sound);
                var chosen = layer.Any(state).IfTrue(TesterOut).Equal(TesterHead, i + 1);
                // With nothing chosen the dial is on its first place.
                if (i == 0) chosen.Or().IfTrue(TesterOut).Equal(TesterHead, 0);
            }
        }

        /// <summary>
        /// The pips show the count to everyone, and the wearer's client
        /// keeps it: one more for each thing tagged Ammunition that enters
        /// the hopper, up to what it holds.
        /// </summary>
        private static void AmmoLayers(ControllerBuilder fx, GameObject root, List<Transform> pips)
        {
            var layer = fx.Layer("Tester Ammo");
            AnimationClip Clip(int count) => fx.Clip("tester ammo " + count, clip =>
            {
                for (var pip = 0; pip < pips.Count; pip++)
                    PopToggle.Scale(clip, FeaturePrefab.PathTo(root, pips[pip]), AnimationCurve.Constant(0f, 1f / 60f, pip < count ? 1f : 0f));
            });

            var hidden = layer.State("Hidden", fx.Clip("tester ammo hidden", clip =>
            {
                foreach (var pip in pips) PopToggle.Scale(clip, FeaturePrefab.PathTo(root, pip), AnimationCurve.Constant(0f, 1f / 60f, 0f));
            }));
            layer.Any(hidden).IfFalse(TesterOut);
            for (var count = 0; count <= AmmoMost; count++)
            {
                var state = layer.State("Holds " + count, Clip(count));
                layer.Any(state).IfTrue(TesterOut).Equal(TesterAmmo, count);
                // A click as each one goes in. (One coming out is heard as the shot.)
                if (count > 0) WirenookSounds.PlayOnEnter(state, WirenookSounds.SourceName, "click");
            }

            var loading = fx.Layer("Tester Load");
            var ready = loading.State("Ready");
            var add = loading.State("Add", fx.Clip("tester load", clip => clip.Hold(0.25f)));
            add.Behaviour<VRCAvatarParameterDriver>(driver =>
            {
                driver.localOnly = true;
                driver.parameters = new List<VRC_AvatarParameterDriver.Parameter>
                {
                    new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Add, name = TesterAmmo, value = 1f },
                };
            });
            ready.To(add).IfTrue("IsLocal").IfTrue(TesterOut).IfTrue(TesterLoad).Less(TesterAmmo, AmmoMost);
            add.To(ready).AfterTime(1f);
        }

        /// <summary>
        /// The trigger, on the wearer's client alone: a fist, or the menu's
        /// button, with a shot chosen and ammunition in the hopper, spends
        /// one and raises the synced bit everyone fires from for a quarter
        /// of a second. One fist is one shot.
        /// </summary>
        private static void TriggerLayer(ControllerBuilder fx)
        {
            VRC_AvatarParameterDriver.Parameter Set(string name, float value) =>
                new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Set, name = name, value = value };

            var layer = fx.Layer("Tester Trigger");
            var ready = layer.State("Ready");
            var raise = layer.State("Raise", fx.Clip("tester fire raise", clip => clip.Hold(0.25f)));
            var lower = layer.State("Lower", fx.Clip("tester fire lower", clip => clip.Hold(0.2f)));
            var held = layer.State("Held");
            raise.Behaviour<VRCAvatarParameterDriver>(driver =>
            {
                driver.localOnly = true;
                driver.parameters = new List<VRC_AvatarParameterDriver.Parameter>
                {
                    Set(TesterFire, 1f),
                    new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Add, name = TesterAmmo, value = -1f },
                };
            });
            lower.Behaviour<VRCAvatarParameterDriver>(driver =>
            {
                driver.localOnly = true;
                driver.parameters = new List<VRC_AvatarParameterDriver.Parameter> { Set(TesterFire, 0f) };
            });

            foreach (var pulled in new Action<TransitionBuilder>[] { t => t.Equal("GestureRight", 1), t => t.IfTrue(TesterPull) })
            {
                var fire = ready.To(raise).IfTrue("IsLocal").IfTrue(TesterOut).NotEqual(TesterShot, 0).Greater(TesterAmmo, 0);
                pulled(fire);
            }

            raise.To(lower).AfterTime(1f);
            lower.To(held).AfterTime(1f);
            held.To(ready).NotEqual("GestureRight", 1).IfFalse(TesterPull);
        }

        /// <summary>
        /// The flight of each kind of shot, played by every viewer from the
        /// synced bit. See <see cref="Tester"/> for how a flight is made of
        /// weights.
        /// </summary>
        private static void ShotLayer(ControllerBuilder fx, GameObject root, GameObject launch, GameObject impact, GameObject landing,
            Transform dart, Transform floater, Transform lob, Transform burst, string flashPath)
        {
            var launchPath = FeaturePrefab.PathTo(root, launch.transform);
            var impactPath = FeaturePrefab.PathTo(root, impact.transform);
            var landingPath = FeaturePrefab.PathTo(root, landing.transform);
            var dartPath = FeaturePrefab.PathTo(root, dart);
            var floaterPath = FeaturePrefab.PathTo(root, floater);
            var lobPath = FeaturePrefab.PathTo(root, lob);
            var burstPath = FeaturePrefab.PathTo(root, burst);

            // Every clip says where everything is, so that no state inherits another's leftovers.
            AnimationClip Clip(string name, float seconds, bool frozen, Action<Flight> fly = null, bool loop = false) => fx.Clip("tester shot " + name, clip =>
            {
                var flight = new Flight(seconds);
                fly?.Invoke(flight);
                clip.Constant(launchPath, typeof(VRCParentConstraint), "FreezeToWorld", frozen ? 1f : 0f, seconds)
                    .Constant(impactPath, typeof(VRCPositionConstraint), "FreezeToWorld", frozen ? 1f : 0f, seconds)
                    .Constant(landingPath, typeof(VRCPositionConstraint), "FreezeToWorld", frozen ? 1f : 0f, seconds);
                PopToggle.Scale(clip, dartPath, flight.Dart ?? Flat(seconds, 0f));
                PopToggle.Scale(clip, floaterPath, flight.Floater ?? Flat(seconds, 0f));
                PopToggle.Scale(clip, lobPath, flight.Lob ?? Flat(seconds, 0f));
                PopToggle.Scale(clip, burstPath, flight.Burst ?? Flat(seconds, 0f));
                PopToggle.Scale(clip, flashPath, flight.Flash ?? Flat(seconds, 0f));
                Weights(clip, dartPath, flight.DartAlong ?? Flat(seconds, 0f));
                Weights(clip, floaterPath, flight.FloaterAlong ?? Flat(seconds, 0f));
                Bezier(clip, lobPath, flight.LobAlong ?? Flat(seconds, 0f), seconds);
                Weights(clip, burstPath, Flat(seconds, flight.BurstOnFloor ? 1f : 0f));
                if (flight.DartWobble != null) clip.Curve(dartPath, typeof(Transform), "localEulerAnglesRaw.x", flight.DartWobble);
                if (flight.LobSpin != null) clip.Curve(lobPath, typeof(Transform), "localEulerAnglesRaw.x", flight.LobSpin);
                if (loop) clip.Loop();
            });

            var muzzleFlash = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.03f, 1.3f), new Keyframe(0.14f, 0f));
            var pop = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.05f, 1.25f), new Keyframe(0.3f, 0f));
            var leave = PopToggle.Overshoot(1f, 0f, PopToggle.DisappearSeconds);

            var layer = fx.Layer("Tester Shot");
            var idle = layer.State("Idle", Clip("idle", 1f / 60f, false));
            // Lets go of the frozen points for a moment, so that the next shot freezes them afresh.
            var recock = layer.State("Recock", Clip("recock", 0.06f, false));
            var spent = layer.State("Spent", Clip("spent", 1f / 60f, false));
            spent.To(idle).IfFalse(TesterFire);

            // ---- Dart: there in an eighth of a second, and stuck.
            var dartFly = layer.State("Dart Fly", Clip("dart fly", DartSeconds, true, flight =>
            {
                flight.Dart = Flat(DartSeconds, 1f);
                flight.DartAlong = AnimationCurve.Linear(0f, 0f, DartSeconds, 1f);
                flight.Flash = muzzleFlash;
            }));
            var dartStick = layer.State("Dart Stick", Clip("dart stick", Committed, true, flight =>
            {
                flight.Dart = Flat(Committed, 1f);
                flight.DartAlong = Flat(Committed, 1f);
                flight.Burst = Padded(pop, Committed);
                // It quivers where it struck.
                flight.DartWobble = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.05f, 14f), new Keyframe(0.14f, -9f),
                    new Keyframe(0.24f, 5f), new Keyframe(0.36f, -2f), new Keyframe(0.5f, 0f), new Keyframe(Committed, 0f));
            }));
            var dartStuck = layer.State("Dart Stuck", Clip("dart stuck", 5f, true, flight =>
            {
                flight.Dart = Flat(5f, 1f);
                flight.DartAlong = Flat(5f, 1f);
            }));
            var dartLeave = layer.State("Dart Leave", Clip("dart leave", PopToggle.DisappearSeconds, true, flight =>
            {
                flight.Dart = leave;
                flight.DartAlong = Flat(PopToggle.DisappearSeconds, 1f);
            }));
            // Nothing in reach: it flies out of sight.
            var dartMiss = layer.State("Dart Miss", Clip("dart miss", Committed, true, flight =>
            {
                flight.Dart = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 1f), new Keyframe(0.45f, 0f), new Keyframe(Committed, 0f));
                flight.DartAlong = new AnimationCurve(new Keyframe(0f, 0f, 0f, 1f / 0.45f), new Keyframe(0.45f, 1f, 1f / 0.45f, 0f), new Keyframe(Committed, 1f));
                flight.Flash = Padded(muzzleFlash, Committed);
            }));
            WirenookSounds.PlayOnEnter(dartFly, WirenookSounds.SourceName, "pop-out");
            WirenookSounds.PlayOnEnter(dartMiss, WirenookSounds.SourceName, "pop-out");
            WirenookSounds.PlayOnEnter(dartStick, WirenookSounds.SourceName, "pop-in");
            dartFly.To(dartStick).AfterTime(1f);
            dartStick.To(dartStuck).AfterTime(1f);
            dartStuck.To(dartLeave).AfterTime(1f);
            dartLeave.To(idle).AfterTime(1f);
            dartMiss.To(spent).AfterTime(1f);

            // ---- Floater: two metres a second, straight ahead, until something is in its way.
            AnimationCurve Drift(float from, float to) => AnimationCurve.Linear(0f, from / FloatSeconds, to - from, to / FloatSeconds);
            AnimationCurve Bobbing(float seconds)
            {
                var curve = new AnimationCurve();
                for (var time = 0f; time < seconds + 0.01f; time += 0.4f) curve.AddKey(time, Mathf.RoundToInt(time / 0.4f) % 2 == 0 ? 1f : 1.07f);
                for (var key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
                return curve;
            }

            var floatStart = layer.State("Floater Start", Clip("floater start", Committed, true, flight =>
            {
                flight.Floater = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.18f, 1.12f), new Keyframe(0.3f, 1f), new Keyframe(Committed, 1f));
                flight.FloaterAlong = Drift(0f, Committed);
                flight.Flash = Padded(muzzleFlash, Committed);
            }));
            var floatFly = layer.State("Floater Fly", Clip("floater fly", FloatSeconds - Committed, true, flight =>
            {
                // At the end of its range it thins away to nothing.
                var bobbing = Bobbing(FloatSeconds - Committed - 0.5f);
                bobbing.AddKey(new Keyframe(FloatSeconds - Committed, 0f));
                flight.Floater = bobbing;
                flight.FloaterAlong = Drift(Committed, FloatSeconds);
            }));
            // Against a surface it pops. A state cannot hold a shot where
            // another state left it (what it does not animate goes back to
            // rest), so the floater is simply gone and the burst is what is
            // seen, at the end of the ray, which is where the floater was.
            var floatPop = layer.State("Floater Pop", Clip("floater pop", 0.3f, true, flight => flight.Burst = pop));
            WirenookSounds.PlayOnEnter(floatStart, WirenookSounds.SourceName, "pop-in");
            WirenookSounds.PlayOnEnter(floatPop, WirenookSounds.SourceName, "splash");
            floatStart.To(floatFly).AfterTime(1f);
            floatFly.To(floatPop).AfterTime(1f).Or().IfTrue(TesterNear);
            floatPop.To(spent).AfterTime(1f);

            // ---- Lob: up along the aim and down to the floor.
            AnimationCurve Arc(float from, float to) => AnimationCurve.Linear(0f, from / LobSeconds, to - from, to / LobSeconds);
            AnimationCurve Tumble(float from, float to) => AnimationCurve.Linear(0f, 360f * from, to - from, 360f * to);
            var lobStart = layer.State("Lob Start", Clip("lob start", Committed, true, flight =>
            {
                flight.Lob = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1.1f), new Keyframe(0.25f, 1f), new Keyframe(Committed, 1f));
                flight.LobAlong = Arc(0f, Committed);
                flight.LobSpin = Tumble(0f, Committed);
                flight.Flash = Padded(muzzleFlash, Committed);
            }));
            var lobFly = layer.State("Lob Fly", Clip("lob fly", LobSeconds - Committed, true, flight =>
            {
                flight.Lob = Flat(LobSeconds - Committed, 1f);
                flight.LobAlong = Arc(Committed, LobSeconds);
                flight.LobSpin = Tumble(Committed, LobSeconds);
            }));
            var lobLand = layer.State("Lob Land", Clip("lob land", 0.4f, true, flight =>
            {
                // It lands heavily: flat for a moment, then itself again.
                flight.Lob = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.06f, 1.2f), new Keyframe(0.2f, 0.92f), new Keyframe(0.4f, 1f));
                flight.LobAlong = Flat(0.4f, 1f);
                flight.Burst = Padded(pop, 0.4f);
                flight.BurstOnFloor = true;
            }));
            var lobRest = layer.State("Lob Rest", Clip("lob rest", 2.5f, true, flight =>
            {
                flight.Lob = Flat(2.5f, 1f);
                flight.LobAlong = Flat(2.5f, 1f);
            }));
            var lobLeave = layer.State("Lob Leave", Clip("lob leave", PopToggle.DisappearSeconds, true, flight =>
            {
                flight.Lob = leave;
                flight.LobAlong = Flat(PopToggle.DisappearSeconds, 1f);
            }));
            WirenookSounds.PlayOnEnter(lobStart, WirenookSounds.SourceName, "whoosh");
            WirenookSounds.PlayOnEnter(lobLand, WirenookSounds.SourceName, "bonk");
            lobStart.To(lobFly).AfterTime(1f);
            lobFly.To(lobLand).AfterTime(1f);
            lobLand.To(lobRest).AfterTime(1f);
            lobRest.To(lobLeave).AfterTime(1f);
            lobLeave.To(idle).AfterTime(1f);

            // ---- What starts a shot, from rest and from one that has had its moment.
            void Starts(StateBuilder from, bool needsFire)
            {
                TransitionBuilder When(StateBuilder to, int shot)
                {
                    var transition = from.To(to).Equal(TesterShot, shot);
                    if (needsFire) transition.IfTrue(TesterFire);
                    return transition;
                }

                // By the shots' numbers in the menu.
                When(dartFly, 1).IfTrue(TesterRay + "_Hit");
                When(dartMiss, 1).IfFalse(TesterRay + "_Hit");
                When(floatStart, 2);
                When(lobStart, 3);
            }

            Starts(idle, needsFire: true);
            Starts(recock, needsFire: false);
            foreach (var interruptible in new[] { dartStuck, floatFly, lobFly, lobRest })
                interruptible.To(recock).IfTrue(TesterFire).NotEqual(TesterShot, 0);
            // Put away mid-flight, everything goes with it.
            layer.Any(spent).IfFalse(TesterOut);
        }

        /// <summary>What one state of a flight animates; anything left out is folded away or at its start.</summary>
        private sealed class Flight
        {
            public readonly float Seconds;
            public AnimationCurve Dart, Floater, Lob, Burst, Flash;
            public AnimationCurve DartAlong, FloaterAlong, LobAlong;
            public AnimationCurve DartWobble, LobSpin;
            public bool BurstOnFloor;

            public Flight(float seconds)
            {
                Seconds = seconds;
            }
        }

        /// <summary>Moves a two-point mix from its first point to its second as <paramref name="along"/> goes from 0 to 1.</summary>
        private static void Weights(ClipBuilder clip, string path, AnimationCurve along)
        {
            clip.Curve(path, typeof(VRCPositionConstraint), "Sources.source0.Weight", Remap(along, value => 1f - value))
                .Curve(path, typeof(VRCPositionConstraint), "Sources.source1.Weight", along);
        }

        /// <summary>
        /// Moves a three-point mix along the quadratic curve from its first
        /// point to its third, bent towards its second, as
        /// <paramref name="along"/> goes from 0 to 1. The weights are the
        /// curve's own, (1-t)², 2t(1-t) and t², sampled finely enough to
        /// follow them.
        /// </summary>
        private static void Bezier(ClipBuilder clip, string path, AnimationCurve along, float seconds)
        {
            const int steps = 16;
            var weights = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            for (var step = 0; step <= steps; step++)
            {
                var time = seconds * step / steps;
                var t = Mathf.Clamp01(along.Evaluate(time));
                weights[0].AddKey(time, (1f - t) * (1f - t));
                weights[1].AddKey(time, 2f * t * (1f - t));
                weights[2].AddKey(time, t * t);
            }

            for (var source = 0; source < weights.Length; source++)
            {
                for (var key = 0; key < weights[source].length; key++) weights[source].SmoothTangents(key, 0f);
                clip.Curve(path, typeof(VRCPositionConstraint), "Sources.source" + source + ".Weight", weights[source]);
            }
        }

        private static AnimationCurve Remap(AnimationCurve curve, Func<float, float> change)
        {
            var keys = curve.keys.Select(key => new Keyframe(key.time, change(key.value), -key.inTangent, -key.outTangent)).ToArray();
            return new AnimationCurve(keys);
        }

        /// <summary>A curve held at its last value until <paramref name="seconds"/>.</summary>
        private static AnimationCurve Padded(AnimationCurve curve, float seconds)
        {
            var padded = new AnimationCurve(curve.keys);
            var last = curve.keys[curve.length - 1];
            if (last.time < seconds) padded.AddKey(new Keyframe(seconds, last.value));
            return padded;
        }

        // ---- Idle motions for the heads. Each returns its period, which the clip loops on.

        private static float Throb(ClipBuilder clip, string bone, float period, float peak)
        {
            var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(period / 2f, peak), new Keyframe(period, 1f));
            for (var key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
            PopToggle.Scale(clip, bone, curve);
            return period;
        }

        private static float Turn(ClipBuilder clip, string bone, string axis, float period)
        {
            PopToggle.Scale(clip, bone, AnimationCurve.Constant(0f, period, 1f));
            clip.Curve(bone, typeof(Transform), "localEulerAnglesRaw." + axis, AnimationCurve.Linear(0f, 0f, period, 360f));
            return period;
        }

        private static float Rock(ClipBuilder clip, string bone, string axis, float period, float degrees)
        {
            PopToggle.Scale(clip, bone, AnimationCurve.Constant(0f, period, 1f));
            var curve = new AnimationCurve(new Keyframe(0f, -degrees), new Keyframe(period / 2f, degrees), new Keyframe(period, -degrees));
            for (var key = 0; key < curve.length; key++) curve.SmoothTangents(key, 0f);
            clip.Curve(bone, typeof(Transform), "localEulerAnglesRaw." + axis, curve);
            return period;
        }

        /// <summary>Stretches out along the tool and back, like something on a spring.</summary>
        private static float Spring(ClipBuilder clip, string bone, float period)
        {
            var along = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(period * 0.3f, 1.28f), new Keyframe(period * 0.55f, 0.9f),
                new Keyframe(period * 0.8f, 1.05f), new Keyframe(period, 1f));
            for (var key = 0; key < along.length; key++) along.SmoothTangents(key, 0f);
            clip.Curve(bone, typeof(Transform), "m_LocalScale.x", AnimationCurve.Constant(0f, period, 1f))
                .Curve(bone, typeof(Transform), "m_LocalScale.y", AnimationCurve.Constant(0f, period, 1f))
                .Curve(bone, typeof(Transform), "m_LocalScale.z", along);
            return period;
        }
    }
}
