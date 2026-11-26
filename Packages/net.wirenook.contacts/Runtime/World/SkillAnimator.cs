using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Hands a check to an Animator: progress as a float parameter (drive a state's motion time
    /// with it and the animation scrubs with the check) and the state as an integer parameter
    /// (0 idle, 1 advancing, 2 regressing, 3 complete).
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillAnimator : UdonSharpBehaviour
    {
        public SkillCheck check;
        public Animator animator;
        public string progressParameter = "Progress";
        public string stateParameter = "State";

        private float _shownProgress = -1f;
        private int _shownState = -1;

        private void Update()
        {
            if (check == null || animator == null) return;

            if (check.progress != _shownProgress && progressParameter != "")
            {
                _shownProgress = check.progress;
                animator.SetFloat(progressParameter, _shownProgress);
            }

            if (check.state != _shownState && stateParameter != "")
            {
                _shownState = check.state;
                animator.SetInteger(stateParameter, _shownState);
            }
        }
    }
}
