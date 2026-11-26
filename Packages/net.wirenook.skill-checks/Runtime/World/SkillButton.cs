using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Something to press (it needs a collider): resets, or completes, a list of checks. The reset
    /// lever of a puzzle, an organiser's switch. Each check's owner does the work, so it does not
    /// matter who presses.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillButton : UdonSharpBehaviour
    {
        public SkillCheck[] checks;

        /// <summary>False resets the checks; true completes them.</summary>
        public bool completes;

        public override void Interact()
        {
            Press();
        }

        public void Press()
        {
            if (checks == null) return;
            for (int i = 0; i < checks.Length; i++)
            {
                if (checks[i] == null) continue;
                if (completes) checks[i].Complete();
                else checks[i].ResetCheck();
            }
        }
    }
}
