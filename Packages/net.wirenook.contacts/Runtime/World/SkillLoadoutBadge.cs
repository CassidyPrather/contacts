using UdonSharp;
using UnityEngine;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// The tags one player has chosen to carry, as a contact sender that follows them. It lives
    /// under a VRC Player Object, so VRChat makes one for every player in the instance, owned by
    /// that player, and gives late joiners its synced state. The selection is one synced integer,
    /// a bit per offered tag; each client turns it into the sender's collision tags.
    ///
    /// A player whose avatar already carries contact senders with these tags does not need one of
    /// these at all: a check cannot tell the difference.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class SkillLoadoutBadge : UdonSharpBehaviour
    {
        /// <summary>Every tag on offer, in the order of the kiosk's buttons.</summary>
        public string[] tags;

        // The limits. See LoadoutRules.
        public int[] groupMasks;
        public int[] groupMost;
        public int totalMost = -1;

        /// <summary>Choosing into a group that allows one and has one swaps, instead of refusing.</summary>
        public bool replaces = true;

        public VRCContactSender sender;

        /// <summary>Shown while the matching tag is carried: something to see on the player's hand.</summary>
        public GameObject[] marks;

        /// <summary>0 right hand, 1 left hand, 2 chest, 3 head.</summary>
        public int follows;

        [UdonSynced] private int _selection;

        private int _applied = -1;

        private void Start()
        {
            Apply();
        }

        public int GetSelection()
        {
            return _selection;
        }

        /// <summary>The wearer presses the tag at that index. Does nothing on anyone else's badge.</summary>
        public void Press(int index)
        {
            if (!Networking.IsOwner(gameObject)) return;
            int next = replaces
                ? LoadoutRules.ToggleReplacing(_selection, index, groupMasks, groupMost, totalMost)
                : LoadoutRules.Toggle(_selection, index, groupMasks, groupMost, totalMost);
            Choose(next);
        }

        /// <summary>The wearer puts everything down.</summary>
        public void Clear()
        {
            if (!Networking.IsOwner(gameObject)) return;
            Choose(0);
        }

        private void Choose(int selection)
        {
            if (selection == _selection) return;
            _selection = selection;
            RequestSerialization();
            Apply();
        }

        public override void OnDeserialization()
        {
            Apply();
        }

        private void Apply()
        {
            if (_selection == _applied) return;
            _applied = _selection;

            int count = LoadoutRules.Count(_selection);
            string[] carried = new string[count];
            int next = 0;
            for (int i = 0; i < tags.Length; i++)
            {
                bool chosen = (_selection & (1 << i)) != 0;
                if (chosen)
                {
                    carried[next] = tags[i];
                    next++;
                }
                if (marks != null && i < marks.Length && marks[i] != null) marks[i].SetActive(chosen);
            }

            if (sender == null) return;
            // Off first: a sender whose tags change while it is inside a receiver has to leave and come back.
            sender.enabled = false;
            if (count == 0) return;
            sender.UpdateCollisionTags(carried);
            sender.enabled = true;
        }

        public override void PostLateUpdate()
        {
            VRCPlayerApi owner = Networking.GetOwner(gameObject);
            if (!Utilities.IsValid(owner)) return;

            HumanBodyBones bone = follows == 1 ? HumanBodyBones.LeftHand
                : follows == 2 ? HumanBodyBones.Chest
                : follows == 3 ? HumanBodyBones.Head
                : HumanBodyBones.RightHand;
            Vector3 position = owner.GetBonePosition(bone);
            // An avatar without that bone reports the origin; stay with the player all the same.
            if (position == Vector3.zero) position = owner.GetPosition() + Vector3.up;
            transform.position = position;
        }
    }
}
