using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Where a player chooses what to carry. The kiosk itself holds nothing: each press goes to
    /// the pressing player's own <see cref="SkillLoadoutBadge"/>, which knows the limits and is
    /// what is synced. The kiosk only shows that player what they have, with one lamp per tag.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillLoadoutKiosk : UdonSharpBehaviour
    {
        /// <summary>The badge inside the VRC Player Object in the scene; VRChat finds each player's copy from it.</summary>
        public SkillLoadoutBadge badge;

        /// <summary>Lamp i is shown while the local player carries tag i.</summary>
        public GameObject[] lamps;

        private int _shown = -1;
        private float _nextLook;

        /// <summary>The local player's own badge, or null before VRChat has made it.</summary>
        public SkillLoadoutBadge Mine()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local) || badge == null) return null;
            return (SkillLoadoutBadge)Networking.FindComponentInPlayerObjects(local, badge);
        }

        public void Press(int index)
        {
            SkillLoadoutBadge mine = Mine();
            if (mine == null) return;
            if (index < 0) mine.Clear();
            else mine.Press(index);
            Refresh();
        }

        private void Update()
        {
            if (Time.time < _nextLook) return;
            _nextLook = Time.time + 0.5f;
            Refresh();
        }

        private void Refresh()
        {
            SkillLoadoutBadge mine = Mine();
            int selection = mine == null ? 0 : mine.GetSelection();
            if (selection == _shown) return;
            _shown = selection;
            if (lamps == null) return;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] != null) lamps[i].SetActive((selection & (1 << i)) != 0);
            }
        }
    }
}
