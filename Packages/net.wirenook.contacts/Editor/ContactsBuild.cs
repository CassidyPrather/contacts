using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using Wirenook.Assets.Editor;

namespace Wirenook.Contacts.Editor
{
    /// <summary>
    /// Generates the package's prefabs and animators. Everything under
    /// Generated/ and Prefabs/ is rebuilt in place by <see cref="Rebuild"/>;
    /// the sources are the models and these files.
    ///
    /// The package is about VRChat's built-in contact tags: the ones the SDK
    /// gives no meaning of its own (Fire, Cold, Damage, Ammunition and the
    /// rest) but which are a standard, so that one person's avatar or world
    /// can act on another's. <see cref="Tags"/> has them as written.
    /// </summary>
    public static partial class ContactsBuild
    {
        public const string Package = "Packages/net.wirenook.contacts";
        private const string Models = Package + "/Models";
        private const string Generated = Package + "/Generated";
        private const string Prefabs = Package + "/Prefabs";

        [MenuItem("Tools/Wirenook/Contacts/Rebuild")]
        public static void Rebuild()
        {
            Reactions();
            Tester();
            Shield();
            Range();
            Bundle();
            AssetDatabase.SaveAssets();
            Debug.Log("[contacts] Rebuilt prefabs and animators.");
        }

        /// <summary>
        /// VRChat's built-in object-trait tags, spelled as its documentation
        /// spells them. Tags are case-sensitive, and a tag that differs by a
        /// letter matches nothing.
        /// </summary>
        public static class Tags
        {
            public const string Hot = "Hot";
            public const string Cold = "Cold";
            public const string Fire = "Fire";
            public const string Freezer = "Freezer";
            public const string Wet = "Wet";
            public const string Water = "Water";
            public const string Wind = "Wind";

            public const string Weapon = "Weapon";
            public const string Shield = "Shield";
            public const string Damage = "Damage";
            public const string DamageBlunt = "DamageBlunt";
            public const string DamageSharp = "DamageSharp";
            public const string Ammunition = "Ammunition";
            public const string Projectile = "Projectile";

            public const string Consumable = "Consumable";
            public const string ConsumableFood = "ConsumableFood";
            public const string ConsumableDrink = "ConsumableDrink";
            public const string Brush = "Brush";
            public const string Dye = "Dye";
        }

        /// <summary>
        /// A receiver that every viewer's client evaluates for itself, so
        /// what it sets off needs no synced parameter, and that says which
        /// of its tags it is touching: VRChat writes a bool per tag,
        /// <c>{parameter}_CollisionTag_{tag}</c>, beside the parameter
        /// itself (see <see cref="Touching"/>).
        /// </summary>
        private static VRCContactReceiver Receiver(GameObject holder, string parameter, params string[] tags)
        {
            var receiver = FeaturePrefab.Ensure<VRCContactReceiver>(holder);
            receiver.localOnly = false;
            receiver.allowSelf = true;
            receiver.allowOthers = true;
            receiver.collisionTags = tags.ToList();
            receiver.receiverType = ContactReceiver.ReceiverType.Constant;
            receiver.parameter = parameter;
            // Not public as a typed field in every SDK build; set as data.
            var serialized = new SerializedObject(receiver);
            var advanced = serialized.FindProperty("advancedParameters");
            advanced.enumValueIndex = System.Array.IndexOf(advanced.enumNames, "CollisionTags");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return receiver;
        }

        /// <summary>The bool VRChat keeps for one tag of a receiver made by <see cref="Receiver"/>.</summary>
        private static string Touching(string parameter, string tag) => parameter + "_CollisionTag_" + tag;

        /// <summary>A sender anyone's receivers can meet: other avatars' and the world's.</summary>
        private static VRCContactSender Sender(GameObject holder, float radius, params string[] tags)
        {
            var sender = FeaturePrefab.Ensure<VRCContactSender>(holder);
            sender.shapeType = ContactBase.ShapeType.Sphere;
            sender.radius = radius;
            sender.localOnly = false;
            sender.collisionTags = tags.ToList();
            return sender;
        }

        private static ParameterConfig Unsynced(string name, ParameterSyncType type = ParameterSyncType.NotSynced)
        {
            return new ParameterConfig { nameOrPrefix = name, syncType = ParameterSyncType.NotSynced, localOnly = true };
        }

        /// <summary>
        /// Moves an object onto a bone at build time but leaves it upright,
        /// so offsets below it are in the avatar's own directions whichever
        /// way the rig's bone axes happen to point.
        /// </summary>
        private static void AttachUpright(GameObject target, HumanBodyBones bone)
        {
            FeaturePrefab.AttachToBone(target, bone);
            target.GetComponent<ModularAvatarBoneProxy>().attachmentMode = BoneProxyAttachmentMode.AsChildKeepRotation;
        }

        /// <summary>True in a transition while any of the parameters is on.</summary>
        private static TransitionBuilder Any(TransitionBuilder transition, IEnumerable<string> parameters)
        {
            var first = true;
            foreach (var parameter in parameters)
            {
                if (!first) transition.Or();
                first = false;
                transition.IfTrue(parameter);
            }

            return transition;
        }

        /// <summary>True in a transition while none of the parameters is on.</summary>
        private static TransitionBuilder None(TransitionBuilder transition, IEnumerable<string> parameters)
        {
            foreach (var parameter in parameters) transition.IfFalse(parameter);
            return transition;
        }

        private static AnimationCurve Flat(float seconds, float value) => AnimationCurve.Constant(0f, seconds, value);
    }
}
