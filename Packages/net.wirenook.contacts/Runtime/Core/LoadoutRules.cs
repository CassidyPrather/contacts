namespace Wirenook.SkillChecks
{
    /// <summary>
    /// Which tags a player may carry at once. A loadout offers a list of tags; a selection is a bit
    /// mask over that list. Limits: a total ("up to N of M"), and per group a most ("one from this
    /// group, two from that"). A tag may sit in several groups or in none.
    ///
    /// Static functions of numbers only, for the reason given in <see cref="SkillRules"/>.
    /// </summary>
    public static class LoadoutRules
    {
        /// <summary>Whether a selection respects every limit. A limit below zero is no limit.</summary>
        public static bool Valid(int selection, int[] groupMasks, int[] groupMost, int totalMost)
        {
            if (totalMost >= 0 && SkillRules.PopCount(selection) > totalMost) return false;
            if (groupMasks == null) return true;
            for (int g = 0; g < groupMasks.Length; g++)
            {
                if (groupMost[g] >= 0 && SkillRules.PopCount(selection & groupMasks[g]) > groupMost[g]) return false;
            }
            return true;
        }

        /// <summary>Whether the tag at that index can be added to a selection that does not have it.</summary>
        public static bool CanAdd(int selection, int index, int[] groupMasks, int[] groupMost, int totalMost)
        {
            if (index < 0 || index >= SkillRules.MaxTags) return false;
            int bit = 1 << index;
            if ((selection & bit) != 0) return false;
            return Valid(selection | bit, groupMasks, groupMost, totalMost);
        }

        /// <summary>
        /// The selection after the player presses the tag at that index: removed if it was chosen,
        /// added if the limits allow, otherwise unchanged.
        /// </summary>
        public static int Toggle(int selection, int index, int[] groupMasks, int[] groupMost, int totalMost)
        {
            if (index < 0 || index >= SkillRules.MaxTags) return selection;
            int bit = 1 << index;
            if ((selection & bit) != 0) return selection & ~bit;
            if (CanAdd(selection, index, groupMasks, groupMost, totalMost)) return selection | bit;
            return selection;
        }

        /// <summary>
        /// As <see cref="Toggle"/>, but a full group gives way: adding to a group that allows one
        /// and has one replaces it. Groups that allow more than one, and the total, still refuse.
        /// </summary>
        public static int ToggleReplacing(int selection, int index, int[] groupMasks, int[] groupMost, int totalMost)
        {
            if (index < 0 || index >= SkillRules.MaxTags) return selection;
            int bit = 1 << index;
            if ((selection & bit) != 0) return selection & ~bit;

            int cleared = selection;
            if (groupMasks != null)
            {
                for (int g = 0; g < groupMasks.Length; g++)
                {
                    if (groupMost[g] == 1 && (groupMasks[g] & bit) != 0) cleared &= ~groupMasks[g];
                }
            }

            if (Valid(cleared | bit, groupMasks, groupMost, totalMost)) return cleared | bit;
            return selection;
        }

        /// <summary>Whether a selection has at least what each group asks for at least.</summary>
        public static bool Enough(int selection, int[] groupMasks, int[] groupLeast)
        {
            if (groupMasks == null) return true;
            for (int g = 0; g < groupMasks.Length; g++)
            {
                if (SkillRules.PopCount(selection & groupMasks[g]) < groupLeast[g]) return false;
            }
            return true;
        }

        /// <summary>How many of the offered tags a selection holds.</summary>
        public static int Count(int selection)
        {
            return SkillRules.PopCount(selection);
        }
    }
}
