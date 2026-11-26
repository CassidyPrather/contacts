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
        /// One thing the avatar does about being touched: the tags that set
        /// it off, the word that pops up beside the head, the colour of the
        /// burst behind the word, and the sound.
        /// </summary>
        private sealed class Reaction
        {
            public string Name;
            public string[] Tags;
            public bool Head;
            public string Word;
            public string Colour;
            public string Sound;

            /// <summary>The sign's number; one sign shows at a time in each of the shader's three places.</summary>
            public int Sign;
        }

        /// <summary>
        /// In the order they are looked for: a blunt or a sharp hit before
        /// the plain "damage" that usually comes with it.
        /// </summary>
        private static readonly Reaction[] Reactions_ =
        {
            new Reaction { Name = "Hot", Tags = new[] { Tags.Fire, Tags.Hot }, Word = "HOT!", Colour = "glow-orange", Sound = "sizzle", Sign = 10 },
            new Reaction { Name = "Cold", Tags = new[] { Tags.Freezer, Tags.Cold }, Word = "BRR", Colour = "glow-cyan", Sound = "frost", Sign = 11 },
            new Reaction { Name = "Wet", Tags = new[] { Tags.Water, Tags.Wet }, Word = "SPLASH", Colour = "sky", Sound = "splash", Sign = 12 },
            new Reaction { Name = "Wind", Tags = new[] { Tags.Wind }, Word = "WHOOSH", Colour = "ice", Sound = "whoosh", Sign = 13 },
            new Reaction { Name = "Bonk", Tags = new[] { Tags.DamageBlunt }, Word = "BONK", Colour = "banana", Sound = "bonk", Sign = 14 },
            new Reaction { Name = "Poke", Tags = new[] { Tags.DamageSharp }, Word = "POKE!", Colour = "pink", Sound = "boing", Sign = 15 },
            new Reaction { Name = "Hit", Tags = new[] { Tags.Projectile, Tags.Damage, Tags.Weapon }, Word = "OUCH", Colour = "paper", Sound = "bonk", Sign = 16 },
            new Reaction { Name = "Dye", Tags = new[] { Tags.Dye }, Word = "SPLAT", Colour = "glow-magenta", Sound = "splash", Sign = 17 },
            new Reaction { Name = "Yum", Head = true, Tags = new[] { Tags.ConsumableFood, Tags.ConsumableDrink, Tags.Consumable }, Word = "YUM", Colour = "pink", Sound = "collect", Sign = 18 },
            new Reaction { Name = "Soft", Head = true, Tags = new[] { Tags.Brush }, Word = "SOFT", Colour = "lavender", Sound = "chime", Sign = 19 },
        };

        /// <summary>The badges for what has stuck: numbers of their own, shown in the shader's third place.</summary>
        private const int ToastySign = 20, FrostySign = 21, SoakedSign = 22;

        /// <summary>
        /// What the avatar does when something with one of VRChat's standard
        /// traits touches it. A comic burst with a word pops up beside the
        /// head and a sound plays: HOT! for fire or heat, BRR for cold,
        /// SPLASH, WHOOSH, BONK, POKE!, OUCH, SPLAT, and at the head YUM for
        /// food and drink and SOFT for a brush. Scuffs and noises, nothing
        /// worse.
        ///
        /// Three of the traits also stick. A second and a half of fire or
        /// heat leaves the avatar toasty, with a small flame badge on the
        /// other side of the head for twelve seconds; the same of cold
        /// leaves it frosty; water leaves it soaked at once. Each undoes
        /// another: water or cold puts out toasty, heat thaws frosty and
        /// dries soaked.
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
                var bursts = new SignMesh(Reactions_[0].Sign, reach: 0.06f);
                foreach (var reaction in Reactions_) Burst(bursts.Next(reaction.Sign, 0.06f), reaction);
                bursts.Place(head, "Bursts", Generated + "/reaction-bursts.asset").transform.localPosition = new Vector3(0.32f, 0.2f, 0f);
                Badges().Place(head, "Badges", Generated + "/reaction-badges.asset").transform.localPosition = new Vector3(-0.28f, 0.24f, 0f);

                WirenookSounds.Source(root);

                var fx = ControllerBuilder.Rebuild(Generated + "/reactions-fx.controller");
                string Flag(Reaction reaction, string tag) => Touching(reaction.Head ? Treat : Touch, tag);
                foreach (var reaction in Reactions_)
                {
                    foreach (var tag in reaction.Tags) fx.Bool(Flag(reaction, tag));
                }

                // The burst: up with a swell, held, and away.
                var pop = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1.18f), new Keyframe(0.2f, 1f),
                    new Keyframe(BurstSeconds - 0.25f, 1f), new Keyframe(BurstSeconds - 0.08f, 0f), new Keyframe(BurstSeconds, 0f));
                var layer = fx.Layer("Reactions");
                var idle = layer.State("Idle", fx.Clip("reaction idle", clip => clip
                    .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignB, 0f)
                    .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignBShow, 0f)));
                foreach (var reaction in Reactions_)
                {
                    var state = layer.State(reaction.Name, fx.Clip("reaction " + reaction.Name.ToLowerInvariant(), clip => clip
                        .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignB, Flat(BurstSeconds, reaction.Sign))
                        .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignBShow, pop)));
                    WirenookSounds.PlayOnEnter(state, WirenookSounds.SourceName, reaction.Sound);
                    Any(idle.To(state), reaction.Tags.Select(tag => Flag(reaction, tag)));
                    state.To(idle).AfterTime(1f);
                }

                Status(fx, materials);
                fx.Save();

                FeaturePrefab.Merge(root, fx.Controller);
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
        /// What sticks. One layer, so that the three states cannot be on at
        /// once and each can end another.
        /// </summary>
        private static void Status(ControllerBuilder fx, string materials)
        {
            var hot = new[] { Touching(Touch, Tags.Fire), Touching(Touch, Tags.Hot) };
            var cold = new[] { Touching(Touch, Tags.Freezer), Touching(Touch, Tags.Cold) };
            var wet = new[] { Touching(Touch, Tags.Water), Touching(Touch, Tags.Wet) };

            AnimationClip Clip(string name, int sign, float seconds) => fx.Clip("status " + name, clip =>
            {
                // A badge bobs a little, so that it reads as hanging in the air.
                var bob = sign == 0
                    ? Flat(seconds, 0f)
                    : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.15f, 1.15f), new Keyframe(0.25f, 1f),
                        new Keyframe(seconds - 0.6f, 1f), new Keyframe(seconds - 0.3f, 1f), new Keyframe(seconds, 0f));
                clip.Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignC, Flat(seconds, sign))
                    .Material<SkinnedMeshRenderer>(materials, ToonMaterial.SignCShow, bob);
            });

            var layer = fx.Layer("Reaction Status");
            var none = layer.State("None", Clip("none", 0, 1f / 60f));
            var warming = layer.State("Warming", Clip("warming", 0, SoakSeconds));
            var toasty = layer.State("Toasty", Clip("toasty", ToastySign, 12f));
            var chilling = layer.State("Chilling", Clip("chilling", 0, SoakSeconds));
            var frosty = layer.State("Frosty", Clip("frosty", FrostySign, 12f));
            var soaked = layer.State("Soaked", Clip("soaked", SoakedSign, 8f));

            Any(none.To(soaked), wet);
            Any(none.To(warming), hot);
            Any(none.To(chilling), cold);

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
