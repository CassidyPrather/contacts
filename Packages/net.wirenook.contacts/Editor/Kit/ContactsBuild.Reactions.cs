using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEngine;
using VRC.Dynamics;
using Wirenook.Assets.Editor;

namespace Wirenook.Contacts.Editor
{
    public static partial class ContactsBuild
    {
        public const string ReactionsPrefab = Prefabs + "/Wirenook Contact Reactions.prefab";

        /// <summary>The body's receiver, and the head's: each keeps a bool per tag (see <see cref="Touching"/>).</summary>
        private const string Touch = "WN/Touch";
        private const string Treat = "WN/Treat";

        /// <summary>Seconds a burst stays up, and seconds of touching before something sticks.</summary>
        private const float BurstSeconds = 1.3f;
        private const float SoakSeconds = 1.5f;

        /// <summary>
        /// The avatar's colour, as two amounts for each of red, green and
        /// blue that the animator keeps: one for what is happening to it
        /// this moment and one for what has stuck. Both rest at 1, and the
        /// colour every material is drawn in is their sum less 1, so a
        /// flash shows over a lasting tint and neither has to know of the
        /// other.
        /// </summary>
        private static readonly string[] MomentTint = { "WN/React/R", "WN/React/G", "WN/React/B" };
        private static readonly string[] LastingTint = { "WN/React/StayR", "WN/React/StayG", "WN/React/StayB" };

        /// <summary>A parameter that is always 1, for the parts of a sum that are always there.</summary>
        private const string Always = "WN/One";

        /// <summary>One moment of a change of colour: when, and the red, green and blue the avatar's own are multiplied by.</summary>
        private readonly struct Hue
        {
            public readonly float Time, R, G, B;

            public Hue(float time, float r, float g, float b)
            {
                Time = time;
                R = r;
                G = g;
                B = b;
            }
        }

        /// <summary>
        /// One thing the avatar does about being touched: the tags that set
        /// it off, the sound, and either what it does to the avatar's colour
        /// or, where nothing that happens to a body would say it, a word
        /// that pops up beside the head on a burst of a colour.
        /// </summary>
        private sealed class Reaction
        {
            public string Name;
            public string[] Tags;
            public bool Head;
            public string Sound;

            /// <summary>What the avatar's colour does, from the moment of the touch. Its last time is how long the reaction lasts.</summary>
            public Hue[] Turns;

            public string Word;
            public string Colour;

            /// <summary>The sign's number; one sign shows at a time in each of the shader's three places.</summary>
            public int Sign;

            public float Seconds => Turns != null ? Turns[Turns.Length - 1].Time : BurstSeconds;
        }

        /// <summary>
        /// In the order they are looked for: a blunt or a sharp hit before
        /// the plain "damage" that usually comes with it.
        ///
        /// Heat, cold, water, dye and blows happen to the body, and show on
        /// it. Wind, food and a brush would move it or please it, which an
        /// avatar of unknown shape cannot be made to show; those keep a word.
        /// </summary>
        private static readonly Reaction[] Reactions_ =
        {
            // Scorched: it flares orange twice, like something catching and going out.
            new Reaction
            {
                Name = "Hot", Tags = new[] { Tags.Fire, Tags.Hot }, Sound = "sizzle",
                Turns = new[] { new Hue(0f, 1f, 1f, 1f), new Hue(0.08f, 1.75f, 0.8f, 0.4f), new Hue(0.3f, 1.2f, 0.88f, 0.72f), new Hue(0.48f, 1.6f, 0.78f, 0.42f), new Hue(1f, 1f, 1f, 1f) },
            },
            // Chilled: the colour goes out of it towards ice, and comes back slowly.
            new Reaction
            {
                Name = "Cold", Tags = new[] { Tags.Freezer, Tags.Cold }, Sound = "frost",
                Turns = new[] { new Hue(0f, 1f, 1f, 1f), new Hue(0.15f, 0.76f, 0.92f, 1.3f), new Hue(0.7f, 0.8f, 0.94f, 1.22f), new Hue(1.1f, 1f, 1f, 1f) },
            },
            // Splashed: dark, as wet things are.
            new Reaction
            {
                Name = "Wet", Tags = new[] { Tags.Water, Tags.Wet }, Sound = "splash",
                Turns = new[] { new Hue(0f, 1f, 1f, 1f), new Hue(0.1f, 0.75f, 0.8f, 0.92f), new Hue(0.6f, 0.8f, 0.84f, 0.94f), new Hue(0.9f, 1f, 1f, 1f) },
            },
            new Reaction { Name = "Wind", Tags = new[] { Tags.Wind }, Word = "WHOOSH", Colour = "ice", Sound = "whoosh", Sign = 13 },
            // Struck by something blunt: it flashes, bright and at once, and is itself again in a third of a second.
            new Reaction
            {
                Name = "Bonk", Tags = new[] { Tags.DamageBlunt }, Sound = "bonk",
                Turns = new[] { new Hue(0f, 2.4f, 2.3f, 1.8f), new Hue(0.07f, 2.4f, 2.3f, 1.8f), new Hue(0.4f, 1f, 1f, 1f) },
            },
            // Something sharp: red, and sharper.
            new Reaction
            {
                Name = "Poke", Tags = new[] { Tags.DamageSharp }, Sound = "boing",
                Turns = new[] { new Hue(0f, 2f, 0.55f, 0.55f), new Hue(0.09f, 2f, 0.55f, 0.55f), new Hue(0.4f, 1f, 1f, 1f) },
            },
            // Any other blow: it blinks red twice.
            new Reaction
            {
                Name = "Hit", Tags = new[] { Tags.Projectile, Tags.Damage, Tags.Weapon }, Sound = "bonk",
                Turns = new[]
                {
                    new Hue(0f, 1.9f, 0.7f, 0.7f), new Hue(0.08f, 1.9f, 0.7f, 0.7f), new Hue(0.16f, 1f, 1f, 1f),
                    new Hue(0.24f, 1.9f, 0.7f, 0.7f), new Hue(0.32f, 1.9f, 0.7f, 0.7f), new Hue(0.5f, 1f, 1f, 1f),
                },
            },
            // Dyed: the splash of it. The colour that stays is one of the things that stick.
            new Reaction
            {
                Name = "Dye", Tags = new[] { Tags.Dye }, Sound = "splash",
                Turns = new[] { new Hue(0f, 1f, 1f, 1f), new Hue(0.08f, 1.5f, 0.6f, 1.3f), new Hue(0.5f, 1f, 1f, 1f) },
            },
            new Reaction { Name = "Yum", Head = true, Tags = new[] { Tags.ConsumableFood, Tags.ConsumableDrink, Tags.Consumable }, Word = "YUM", Colour = "pink", Sound = "collect", Sign = 18 },
            new Reaction { Name = "Soft", Head = true, Tags = new[] { Tags.Brush }, Word = "SOFT", Colour = "lavender", Sound = "chime", Sign = 19 },
        };

        /// <summary>The badges for what has stuck: numbers of their own, shown in the shader's third place.</summary>
        private const int ToastySign = 20, FrostySign = 21, SoakedSign = 22;

        /// <summary>
        /// What the avatar does when something with one of VRChat's standard
        /// traits touches it, with a sound for each. Most of it happens to
        /// the avatar itself: fire or heat flares it orange, cold turns it
        /// towards ice, water darkens it, a blow flashes it (bright for
        /// something blunt, red for something sharp, a red blink twice for
        /// anything else) and dye splashes it. Three have no honest way to
        /// show on a body of unknown shape and keep a comic burst with a
        /// word beside the head: WHOOSH for wind, and at the head YUM for
        /// food and drink and SOFT for a brush. Scuffs and noises, nothing
        /// worse.
        ///
        /// Four of the traits also stick, as a colour the avatar keeps and a
        /// small badge beside the head. A second and a half of fire or heat
        /// leaves it toasty, warm in colour and flickering, for twelve
        /// seconds; the same of cold leaves it frosty and pale blue; water
        /// leaves it soaked and dark at once; dye leaves it dyed for eight
        /// seconds. Each undoes another: water or cold puts out toasty, heat
        /// thaws frosty and dries soaked, and water washes dye off.
        ///
        /// The colour is the avatar's own materials' main colour, on every
        /// renderer alike, so it needs no shape key and no part of any
        /// particular model, and works the same on any avatar drawn by the
        /// shared toon material.
        ///
        /// Two receivers do all of it, one round the body and one at the
        /// head, each listing its tags and asking VRChat for a bool per tag.
        /// Every viewer's client evaluates them itself, so nothing here is
        /// synced; two people can disagree for a moment about a touch that
        /// only just reached. The bursts and badges are signs
        /// (net.wirenook.assets): geometry in the avatar's own mesh, drawn
        /// by its own material, costing no mesh or material slot.
        /// </summary>
        public static void Reactions()
        {
            FeaturePrefab.Edit(ReactionsPrefab, root =>
            {
                var materials = FeaturePrefab.AvatarMaterials(root);

                var body = FeaturePrefab.Child(root, "Body");
                AttachUpright(body, HumanBodyBones.Hips);
                var torso = FeaturePrefab.Child(body, "Receiver");
                // Hips to crown on a figure about 1.7 m tall; it scales with the avatar.
                torso.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                var bodyReceiver = Receiver(torso, Touch, Reactions_.Where(reaction => !reaction.Head).SelectMany(reaction => reaction.Tags).ToArray());
                bodyReceiver.shapeType = ContactBase.ShapeType.Capsule;
                bodyReceiver.radius = 0.27f;
                bodyReceiver.height = 1.3f;

                var head = FeaturePrefab.Child(root, "Head");
                AttachUpright(head, HumanBodyBones.Head);
                var mouth = FeaturePrefab.Child(head, "Receiver");
                mouth.transform.localPosition = new Vector3(0f, 0.08f, 0.04f);
                var headReceiver = Receiver(mouth, Treat, Reactions_.Where(reaction => reaction.Head).SelectMany(reaction => reaction.Tags).ToArray());
                headReceiver.shapeType = ContactBase.ShapeType.Sphere;
                headReceiver.radius = 0.17f;

                // Bursts to the avatar's right of the head, badges to its
                // left, both clear of ears and hats.
                var worded = Reactions_.Where(reaction => reaction.Word != null).ToList();
                var bursts = new SignMesh(worded[0].Sign, reach: 0.06f);
                foreach (var reaction in worded) Burst(bursts.Next(reaction.Sign, 0.06f), reaction);
                bursts.Place(head, "Bursts", Generated + "/reaction-bursts.asset").transform.localPosition = new Vector3(0.32f, 0.2f, 0f);
                Badges().Place(head, "Badges", Generated + "/reaction-badges.asset").transform.localPosition = new Vector3(-0.28f, 0.24f, 0f);

                WirenookSounds.Source(root);

                var fx = ControllerBuilder.Rebuild(Generated + "/reactions-fx.controller");
                string Flag(Reaction reaction, string tag) => Touching(reaction.Head ? Treat : Touch, tag);
                foreach (var reaction in Reactions_)
                {
                    foreach (var tag in reaction.Tags) fx.Bool(Flag(reaction, tag));
                }

                foreach (var amount in MomentTint.Concat(LastingTint)) fx.Float(amount, 1f);
                fx.Float(Always, 1f);

                // The burst: up with a swell, held, and away.
                var pop = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1.18f), new Keyframe(0.2f, 1f),
                    new Keyframe(BurstSeconds - 0.25f, 1f), new Keyframe(BurstSeconds - 0.08f, 0f), new Keyframe(BurstSeconds, 0f));
                var layer = fx.Layer("Reactions");
                var idle = layer.State("Idle", fx.Clip("reaction idle", clip =>
                {
                    clip.Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignB, 0f)
                        .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignBShow, 0f);
                    Tint(clip, MomentTint, new Hue(0f, 1f, 1f, 1f), new Hue(1f / 60f, 1f, 1f, 1f));
                }));
                foreach (var reaction in Reactions_)
                {
                    var seconds = reaction.Seconds;
                    var state = layer.State(reaction.Name, fx.Clip("reaction " + reaction.Name.ToLowerInvariant(), clip =>
                    {
                        clip.Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignB, Flat(seconds, reaction.Word != null ? reaction.Sign : 0f))
                            .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignBShow, reaction.Word != null ? pop : Flat(seconds, 0f));
                        Tint(clip, MomentTint, reaction.Turns ?? new[] { new Hue(0f, 1f, 1f, 1f), new Hue(seconds, 1f, 1f, 1f) });
                    }));
                    WirenookSounds.PlayOnEnter(state, WirenookSounds.SourceName, reaction.Sound);
                    Any(idle.To(state), reaction.Tags.Select(tag => Flag(reaction, tag)));
                    state.To(idle).AfterTime(1f);
                }

                Status(fx, materials);

                // The one place the colour is written: red, green and blue each
                // the sum of the two amounts less 1. Each part of the sum is a
                // clip that holds one channel at 1 and the others at nothing,
                // weighted by an amount; the last takes the 1 off again.
                AnimationClip Channel(string name, float r, float g, float b) => fx.Clip("reaction colour " + name, clip => clip
                    .Material<SkinnedMeshRenderer>(materials, "_Color.r", r)
                    .Material<SkinnedMeshRenderer>(materials, "_Color.g", g)
                    .Material<SkinnedMeshRenderer>(materials, "_Color.b", b));
                var channels = new[] { Channel("red", 1f, 0f, 0f), Channel("green", 0f, 1f, 0f), Channel("blue", 0f, 0f, 1f) };
                var sum = fx.Direct("reaction colour", Always,
                    channels.Concat(channels).Append(Channel("less one", -1f, -1f, -1f)).Cast<Motion>().ToArray());
                var parts = sum.children;
                for (var channel = 0; channel < 3; channel++)
                {
                    parts[channel].directBlendParameter = MomentTint[channel];
                    parts[3 + channel].directBlendParameter = LastingTint[channel];
                }

                sum.children = parts;
                fx.Layer("Reaction Colour").State("Summed", sum);
                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
                // The amounts of colour are the animator's own and are not declared: nothing outside it sets them.
                var parameters = new List<ParameterConfig> { Unsynced(Touch), Unsynced(Treat) };
                parameters.AddRange(Reactions_.SelectMany(reaction => reaction.Tags.Select(tag => Unsynced(Flag(reaction, tag)))));
                FeaturePrefab.Parameters(root, parameters.ToArray());
                // Drawn by the toon shader, which Android and iOS do not have; with
                // nothing to show there the receivers would only cost.
                FeaturePrefab.Describe(root, "contact-reactions", "Reactions to contact traits", "contacts", "contact reactions", 22,
                    joinAvatarMesh: true, pcOnly: true);
            });
        }

        /// <summary>
        /// Sets a colour's three amounts over a clip, eased from each moment
        /// to the next. Every key is flat, so each change eases in and out and
        /// never overshoots: smoothed tangents between moments that fall
        /// unevenly (a third of a second, then six) swing far past both.
        /// </summary>
        private static void Tint(ClipBuilder clip, string[] amounts, params Hue[] turns)
        {
            var curves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            foreach (var turn in turns)
            {
                curves[0].AddKey(new Keyframe(turn.Time, turn.R, 0f, 0f));
                curves[1].AddKey(new Keyframe(turn.Time, turn.G, 0f, 0f));
                curves[2].AddKey(new Keyframe(turn.Time, turn.B, 0f, 0f));
            }

            for (var channel = 0; channel < 3; channel++) clip.Parameter(amounts[channel], curves[channel]);
        }

        /// <summary>
        /// What sticks. One layer, so that the four states cannot be on at
        /// once and each can end another. Each is a colour the avatar keeps
        /// and, for all but the dye, which needs none, a badge.
        /// </summary>
        private static void Status(ControllerBuilder fx, string materials)
        {
            var hot = new[] { Touching(Touch, Tags.Fire), Touching(Touch, Tags.Hot) };
            var cold = new[] { Touching(Touch, Tags.Freezer), Touching(Touch, Tags.Cold) };
            var wet = new[] { Touching(Touch, Tags.Water), Touching(Touch, Tags.Wet) };
            var dye = new[] { Touching(Touch, Tags.Dye) };
            var plain = new Hue(0f, 1f, 1f, 1f);

            AnimationClip Clip(string name, int sign, float seconds, params Hue[] turns) => fx.Clip("status " + name, clip =>
            {
                // A badge bobs a little, so that it reads as hanging in the air.
                var bob = sign == 0
                    ? Flat(seconds, 0f)
                    : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1.15f), new Keyframe(0.25f, 1f),
                        new Keyframe(seconds - 0.6f, 1f), new Keyframe(seconds - 0.3f, 1f), new Keyframe(seconds, 0f));
                clip.Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignC, Flat(seconds, sign))
                    .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignCShow, bob);
                Tint(clip, LastingTint, turns.Length > 0 ? turns : new[] { plain, new Hue(seconds, 1f, 1f, 1f) });
            });

            // Toasty flickers, as embers do; the rest hold and let go.
            var embers = new List<Hue> { plain };
            for (var time = 0.4f; time < 11.2f; time += 0.55f)
                embers.Add(embers.Count % 2 == 1 ? new Hue(time, 1.2f, 0.86f, 0.72f) : new Hue(time, 1.08f, 0.93f, 0.84f));
            embers.Add(new Hue(12f, 1f, 1f, 1f));

            var layer = fx.Layer("Reaction Status");
            var none = layer.State("None", Clip("none", 0, 1f / 60f));
            var warming = layer.State("Warming", Clip("warming", 0, SoakSeconds, plain, new Hue(SoakSeconds, 1.15f, 0.9f, 0.8f)));
            var toasty = layer.State("Toasty", Clip("toasty", ToastySign, 12f, embers.ToArray()));
            var chilling = layer.State("Chilling", Clip("chilling", 0, SoakSeconds, plain, new Hue(SoakSeconds, 0.86f, 0.95f, 1.1f)));
            var frosty = layer.State("Frosty", Clip("frosty", FrostySign, 12f,
                new Hue(0f, 0.86f, 0.95f, 1.1f), new Hue(0.5f, 0.8f, 0.93f, 1.16f), new Hue(10.5f, 0.82f, 0.94f, 1.15f), new Hue(12f, 1f, 1f, 1f)));
            var soaked = layer.State("Soaked", Clip("soaked", SoakedSign, 8f,
                plain, new Hue(0.3f, 0.76f, 0.8f, 0.9f), new Hue(6.5f, 0.8f, 0.84f, 0.92f), new Hue(8f, 1f, 1f, 1f)));
            // No badge: something dyed magenta from head to foot says so itself.
            var dyed = layer.State("Dyed", Clip("dyed", 0, 8f,
                plain, new Hue(0.3f, 1.25f, 0.5f, 1.05f), new Hue(6f, 1.2f, 0.55f, 1f), new Hue(8f, 1f, 1f, 1f)));

            Any(none.To(soaked), wet);
            Any(none.To(warming), hot);
            Any(none.To(chilling), cold);
            Any(none.To(dyed), dye);
            // Dye goes over anything else that has stuck, and water washes it off
            // and leaves what water leaves: under both at once, water wins.
            foreach (var stuck in new[] { toasty, frosty }) Any(stuck.To(dyed), dye);
            None(soaked.To(dyed).IfTrue(dye[0]), wet);
            Any(dyed.To(soaked), wet);
            dyed.To(none).AfterTime(1f);

            None(warming.To(none), hot);
            warming.To(toasty).AfterTime(1f);
            None(chilling.To(none), cold);
            chilling.To(frosty).AfterTime(1f);

            // Water puts a toasty avatar out and leaves it wet; cold only puts it out.
            Any(toasty.To(soaked), wet);
            Any(toasty.To(none), cold);
            toasty.To(none).AfterTime(1f);
            Any(frosty.To(none), hot);
            frosty.To(none).AfterTime(1f);
            Any(soaked.To(none), hot);
            soaked.To(none).AfterTime(1f);
        }

        /// <summary>A jagged comic burst with a word on it, about 34 cm across.</summary>
        private static void Burst(SignMesh sign, Reaction reaction)
        {
            const int points = 9;
            sign.Star("ink", 0, 0f, 0f, 0.186f, 0.126f, points, 0.2f)
                .Star(reaction.Colour, 1, 0f, 0f, 0.17f, 0.114f, points, 0.2f);
            // The word fits the burst's middle whatever its length.
            var pixel = Mathf.Min(0.011f, 0.2f / (reaction.Word.Length * 6 - 1));
            sign.Text("ink", 2, reaction.Word, 0f, 0f, pixel);
        }

        /// <summary>The three badges, each a mark on an ink disc 12 cm across.</summary>
        private static SignMesh Badges()
        {
            var sign = new SignMesh(ToastySign, reach: 0.06f);
            // A flame: a kite with a rounder base, and its heart.
            sign.Disc("ink", 0, 0f, 0f, 0.06f, 10)
                .Shape("glow-orange", 1, new Vector2(0f, 0.046f), new Vector2(-0.03f, -0.004f), new Vector2(-0.018f, -0.036f),
                    new Vector2(0.018f, -0.036f), new Vector2(0.03f, -0.004f))
                .Shape("glow-warm", 2, new Vector2(0f, 0.014f), new Vector2(-0.014f, -0.012f), new Vector2(0f, -0.03f), new Vector2(0.014f, -0.012f));

            // A snowflake: three bars through one point.
            sign.Next(FrostySign, 0.06f).Disc("ink", 0, 0f, 0f, 0.06f, 10);
            for (var arm = 0; arm < 3; arm++)
            {
                var along = Quaternion.Euler(0f, 0f, 60f * arm) * Vector3.up * 0.042f;
                sign.Bar("glow-cyan", 1, -(Vector2)along, along, 0.012f);
            }

            // A drop, and the light on it.
            sign.Next(SoakedSign, 0.06f).Disc("ink", 0, 0f, 0f, 0.06f, 10)
                .Shape("sky", 1, new Vector2(0f, 0.044f), new Vector2(-0.026f, -0.006f), new Vector2(-0.02f, -0.028f), new Vector2(0f, -0.038f),
                    new Vector2(0.02f, -0.028f), new Vector2(0.026f, -0.006f))
                .Box("glow-white", 2, -0.008f, -0.006f, 0.008f, 0.016f);
            return sign;
        }
    }
}
