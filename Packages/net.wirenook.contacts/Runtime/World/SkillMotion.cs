using UdonSharp;
using UnityEngine;

namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Moves, turns or sizes a transform with a check's progress: a bar that grows, a dial that
    /// turns, a door that slides. Local positions, angles and scales, "from" at empty and "to" at
    /// full. Nothing is synced: every client reads the same progress.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class SkillMotion : UdonSharpBehaviour
    {
        public SkillCheck check;
        public Transform target;

        public bool move;
        public Vector3 fromPosition;
        public Vector3 toPosition;

        public bool turn;
        public Vector3 fromAngles;
        public Vector3 toAngles;

        public bool size;
        public Vector3 fromScale = Vector3.one;
        public Vector3 toScale = Vector3.one;

        /// <summary>The most the shown value moves per second; 0 follows progress exactly. Softens jumps such as a reset.</summary>
        public float speed;

        private float _shown = -1f;

        private void Update()
        {
            if (check == null || target == null) return;

            float wanted = check.progress;
            float next = _shown < 0f || speed <= 0f ? wanted : Mathf.MoveTowards(_shown, wanted, speed * Time.deltaTime);
            if (next == _shown) return;
            _shown = next;

            if (move) target.localPosition = Vector3.LerpUnclamped(fromPosition, toPosition, next);
            if (turn) target.localRotation = Quaternion.Euler(Vector3.LerpUnclamped(fromAngles, toAngles, next));
            if (size) target.localScale = Vector3.LerpUnclamped(fromScale, toScale, next);
        }
    }
}
