using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>One button of a kiosk (it needs a collider): the tag at <see cref="index"/>, or -1 to put everything down.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillLoadoutButton : UdonSharpBehaviour
    {
        public SkillLoadoutKiosk kiosk;
        public int index;

        public override void Interact()
        {
            if (kiosk != null) kiosk.Press(index);
        }
    }
}
