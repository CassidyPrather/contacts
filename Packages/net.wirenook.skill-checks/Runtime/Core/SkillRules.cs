namespace Wirenook.SkillChecks
{
    /// <summary>
    /// What is touching a check, and whether that is enough. Everything here is a static function
    /// of numbers and arrays, because the same code has to run in three places: plain dotnet (the
    /// tests), the Unity editor (generators), and Udon, where UdonSharp compiles these methods into
    /// the behaviour that calls them. Udon has no user-defined types, hence the flat arrays.
    ///
    /// A check has a table of tag names, at most <see cref="MaxTags"/>. Every set of tags is then a
    /// bit mask over that table: bit i stands for table[i]. A contact inside the check is one mask
    /// (the tags it shares with the check) and one source number (who brought it).
    /// </summary>
    public static class SkillRules
    {
        public const int MaxTags = 30;

        /// <summary>A group counts how many different tags of the group are present.</summary>
        public const int CountTags = 0;

        /// <summary>A group counts how many different sources bring any tag of the group.</summary>
        public const int CountSources = 1;

        public const int MasterNone = 0;
        public const int MasterComplete = 1;
        public const int MasterReset = 2;

        /// <summary>The bit of one tag in a table, or 0 if the table does not have it.</summary>
        public static int Bit(string[] table, string tag)
        {
            if (table == null || tag == null) return 0;
            for (int i = 0; i < table.Length && i < MaxTags; i++)
            {
                if (table[i] == tag) return 1 << i;
            }
            return 0;
        }

        /// <summary>The mask of those tags that are in the table.</summary>
        public static int Mask(string[] table, string[] tags)
        {
            if (tags == null) return 0;
            int mask = 0;
            for (int i = 0; i < tags.Length; i++) mask |= Bit(table, tags[i]);
            return mask;
        }

        public static int PopCount(int mask)
        {
            int count = 0;
            for (int i = 0; i < MaxTags + 2; i++)
            {
                if ((mask & (1 << i)) != 0) count++;
            }
            return count;
        }

        /// <summary>Every tag any contact brings.</summary>
        public static int Present(int[] masks, int count)
        {
            int present = 0;
            for (int i = 0; i < count; i++) present |= masks[i];
            return present;
        }

        /// <summary>How far one group has got towards its need, counted the way the group counts.</summary>
        public static int GroupCount(int groupMask, int mode, int[] masks, int[] sources, int count)
        {
            if (mode == CountTags) return PopCount(Present(masks, count) & groupMask);

            int found = 0;
            for (int i = 0; i < count; i++)
            {
                if ((masks[i] & groupMask) == 0) continue;

                bool seen = false;
                for (int j = 0; j < i; j++)
                {
                    if ((masks[j] & groupMask) != 0 && sources[j] == sources[i])
                    {
                        seen = true;
                        break;
                    }
                }
                if (!seen) found++;
            }
            return found;
        }

        /// <summary>
        /// Every group has what it needs. A check with no groups is never satisfied: only its own
        /// drift moves it.
        /// </summary>
        public static bool Satisfied(int[] groupMasks, int[] groupNeeds, int[] groupModes, int[] masks, int[] sources, int count)
        {
            if (groupMasks == null || groupMasks.Length == 0) return false;
            for (int g = 0; g < groupMasks.Length; g++)
            {
                if (GroupCount(groupMasks[g], groupModes[g], masks, sources, count) < groupNeeds[g]) return false;
            }
            return true;
        }

        /// <summary>The tags that count towards any group.</summary>
        public static int Wanted(int[] groupMasks)
        {
            int wanted = 0;
            if (groupMasks == null) return 0;
            for (int g = 0; g < groupMasks.Length; g++) wanted |= groupMasks[g];
            return wanted;
        }

        /// <summary>Some contact brings a tag that undoes the check.</summary>
        public static bool Cancelled(int cancelMask, int[] masks, int count)
        {
            return (Present(masks, count) & cancelMask) != 0;
        }

        /// <summary>
        /// What a contact that has just entered does outright, whatever else is touching. A tag
        /// listed both as completing and as resetting is a toggle: it completes a check that is not
        /// complete and resets one that is.
        /// </summary>
        public static int MasterAction(int enteringMask, int completeMask, int resetMask, bool complete)
        {
            bool completes = (enteringMask & completeMask) != 0;
            bool resets = (enteringMask & resetMask) != 0;
            if (completes && resets) return complete ? MasterReset : MasterComplete;
            if (completes) return MasterComplete;
            if (resets) return MasterReset;
            return MasterNone;
        }

        /// <summary>Whether a value another check reports lies in a range, both ends included.</summary>
        public static bool InRange(float value, float min, float max)
        {
            return value >= min && value <= max;
        }
    }
}
