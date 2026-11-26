using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    public class SkillRulesTests
    {
        private static readonly string[] Table = { "Fire", "Cold", "Wet", "Torso" };

        private const int Fire = 1;
        private const int Cold = 2;
        private const int Wet = 4;
        private const int Torso = 8;

        // ---- Bit and Mask ----

        [Test]
        public void ATagsBitIsItsPlaceInTheTable()
        {
            Assert.AreEqual(Fire, SkillRules.Bit(Table, "Fire"));
            Assert.AreEqual(Cold, SkillRules.Bit(Table, "Cold"));
            Assert.AreEqual(Wet, SkillRules.Bit(Table, "Wet"));
            Assert.AreEqual(Torso, SkillRules.Bit(Table, "Torso"));
        }

        [Test]
        public void ATagTheTableDoesNotHaveHasNoBit()
        {
            Assert.AreEqual(0, SkillRules.Bit(Table, "Wind"));
        }

        [Test]
        public void TagsAreMatchedByTheirExactSpelling()
        {
            Assert.AreEqual(0, SkillRules.Bit(Table, "fire"));
            Assert.AreEqual(0, SkillRules.Bit(Table, "Fire "));
        }

        [Test]
        public void ANullTagOrANullTableHasNoBit()
        {
            Assert.AreEqual(0, SkillRules.Bit(Table, null));
            Assert.AreEqual(0, SkillRules.Bit(null, "Fire"));
            Assert.AreEqual(0, SkillRules.Bit(null, null));
        }

        [Test]
        public void ATagBeyondTheLastPlaceAMaskHoldsHasNoBit()
        {
            var table = new string[SkillRules.MaxTags + 2];
            for (int i = 0; i < table.Length; i++) table[i] = "t" + i;

            Assert.AreEqual(1 << (SkillRules.MaxTags - 1), SkillRules.Bit(table, "t" + (SkillRules.MaxTags - 1)));
            Assert.AreEqual(0, SkillRules.Bit(table, "t" + SkillRules.MaxTags));
            Assert.AreEqual(0, SkillRules.Bit(table, "t" + (SkillRules.MaxTags + 1)));
        }

        [Test]
        public void AMaskIsTheBitsOfThoseTagsTheTableHas()
        {
            Assert.AreEqual(Fire | Wet, SkillRules.Mask(Table, new[] { "Wet", "Wind", "Fire" }));
        }

        [Test]
        public void AMaskSkipsNullTags()
        {
            Assert.AreEqual(Cold, SkillRules.Mask(Table, new[] { null, "Cold", null }));
        }

        [Test]
        public void AMaskOfNoTagsIsEmpty()
        {
            Assert.AreEqual(0, SkillRules.Mask(Table, new string[0]));
            Assert.AreEqual(0, SkillRules.Mask(Table, null));
            Assert.AreEqual(0, SkillRules.Mask(null, new[] { "Fire" }));
        }

        [Test]
        public void ATagListedTwiceIsInTheMaskOnce()
        {
            Assert.AreEqual(Fire, SkillRules.Mask(Table, new[] { "Fire", "Fire" }));
        }

        // ---- PopCount and Present ----

        [Test]
        public void PopCountCountsTheTagsInAMask()
        {
            Assert.AreEqual(0, SkillRules.PopCount(0));
            Assert.AreEqual(1, SkillRules.PopCount(Wet));
            Assert.AreEqual(3, SkillRules.PopCount(Fire | Cold | Torso));
        }

        [Test]
        public void PopCountSeesEveryPlaceAMaskHas()
        {
            Assert.AreEqual(1, SkillRules.PopCount(1 << (SkillRules.MaxTags - 1)));
            Assert.AreEqual(SkillRules.MaxTags, SkillRules.PopCount((1 << SkillRules.MaxTags) - 1));
            Assert.AreEqual(32, SkillRules.PopCount(-1));
        }

        [Test]
        public void PresentIsEveryTagAnyContactBrings()
        {
            Assert.AreEqual(Fire | Cold | Wet, SkillRules.Present(new[] { Fire, Cold | Wet, Fire }, 3));
        }

        [Test]
        public void OnlyTheFirstCountContactsAreThere()
        {
            // The arrays are buffers: what lies beyond count is left over from earlier.
            Assert.AreEqual(Fire, SkillRules.Present(new[] { Fire, Cold, Wet }, 1));
            Assert.AreEqual(0, SkillRules.Present(new[] { Fire, Cold, Wet }, 0));
        }

        // ---- GroupCount, counting tags ----

        [Test]
        public void AGroupCountingTagsCountsTheDifferentTagsPresent()
        {
            int[] masks = { Fire, Cold, Wet };
            int[] sources = { 1, 1, 1 };

            Assert.AreEqual(3, SkillRules.GroupCount(Fire | Cold | Wet, SkillRules.CountTags, masks, sources, 3));
        }

        [Test]
        public void TheSameTagFromTwoContactsIsOneTag()
        {
            int[] masks = { Fire, Fire };
            int[] sources = { 1, 2 };

            Assert.AreEqual(1, SkillRules.GroupCount(Fire | Cold | Wet, SkillRules.CountTags, masks, sources, 2));
        }

        [Test]
        public void OneContactCanBringSeveralTagsOfAGroup()
        {
            int[] masks = { Fire | Cold };
            int[] sources = { 1 };

            Assert.AreEqual(2, SkillRules.GroupCount(Fire | Cold | Wet, SkillRules.CountTags, masks, sources, 1));
        }

        [Test]
        public void TagsOutsideTheGroupDoNotCountTowardsIt()
        {
            int[] masks = { Fire | Torso, Wet };
            int[] sources = { 1, 2 };

            Assert.AreEqual(1, SkillRules.GroupCount(Fire | Cold, SkillRules.CountTags, masks, sources, 2));
        }

        [Test]
        public void AGroupCountingTagsIgnoresContactsBeyondCount()
        {
            int[] masks = { Fire, Cold, Wet };
            int[] sources = { 1, 2, 3 };

            Assert.AreEqual(2, SkillRules.GroupCount(Fire | Cold | Wet, SkillRules.CountTags, masks, sources, 2));
        }

        // ---- GroupCount, counting sources ----

        [Test]
        public void AGroupCountingSourcesCountsWhoBringsATagOfTheGroup()
        {
            int[] masks = { Torso, Torso, Torso };
            int[] sources = { 10, 20, 30 };

            Assert.AreEqual(3, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 3));
        }

        [Test]
        public void TwoContactsFromOneSourceCountOnce()
        {
            int[] masks = { Torso, Torso };
            int[] sources = { 10, 10 };

            Assert.AreEqual(1, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 2));
        }

        [Test]
        public void OneSourceBringingTwoDifferentTagsOfAGroupIsStillOneSource()
        {
            int[] masks = { Fire, Cold };
            int[] sources = { 10, 10 };

            Assert.AreEqual(1, SkillRules.GroupCount(Fire | Cold, SkillRules.CountSources, masks, sources, 2));
        }

        [Test]
        public void AContactWithNoTagOfTheGroupIsNotASourceForIt()
        {
            int[] masks = { Wet, Torso };
            int[] sources = { 10, 20 };

            Assert.AreEqual(1, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 2));
        }

        [Test]
        public void ASourceIsCountedOnceEvenWhenItsOtherContactsDoNotMatch()
        {
            // Source 10 brings: something else, a torso, and the torso again. Source 20 one torso.
            int[] masks = { Wet, Torso, Torso, Torso };
            int[] sources = { 10, 10, 20, 10 };

            Assert.AreEqual(2, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 4));
        }

        [Test]
        public void AGroupCountingSourcesIgnoresContactsBeyondCount()
        {
            int[] masks = { Torso, Torso, Torso };
            int[] sources = { 10, 20, 30 };

            Assert.AreEqual(2, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 2));
            Assert.AreEqual(0, SkillRules.GroupCount(Torso, SkillRules.CountSources, masks, sources, 0));
        }

        // ---- Satisfied ----

        [Test]
        public void EveryGroupMustHaveWhatItNeeds()
        {
            int[] groupMasks = { Fire, Wet };
            int[] groupNeeds = { 1, 1 };
            int[] groupModes = { SkillRules.CountTags, SkillRules.CountTags };

            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire }, new[] { 1 }, 1));
            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Wet }, new[] { 1 }, 1));
            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire, Wet }, new[] { 1, 2 }, 2));
        }

        [Test]
        public void OneContactCanSatisfySeveralGroups()
        {
            int[] groupMasks = { Fire, Wet };
            int[] groupNeeds = { 1, 1 };
            int[] groupModes = { SkillRules.CountTags, SkillRules.CountTags };

            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire | Wet }, new[] { 1 }, 1));
        }

        [Test]
        public void TwoDifferentOfThreeNeedsTwoDifferentTags()
        {
            int[] groupMasks = { Fire | Cold | Wet };
            int[] groupNeeds = { 2 };
            int[] groupModes = { SkillRules.CountTags };

            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire }, new[] { 1 }, 1));
            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire, Fire }, new[] { 1, 2 }, 2));
            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire, Wet }, new[] { 1, 2 }, 2));
            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Cold | Wet }, new[] { 1 }, 1));
        }

        [Test]
        public void MoreThanAGroupNeedsIsStillEnough()
        {
            int[] groupMasks = { Fire | Cold | Wet };
            int[] groupNeeds = { 2 };
            int[] groupModes = { SkillRules.CountTags };

            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire, Cold, Wet }, new[] { 1, 1, 1 }, 3));
        }

        [Test]
        public void ThreeSourcesOfTorsoNeedsThreePeople()
        {
            int[] groupMasks = { Torso };
            int[] groupNeeds = { 3 };
            int[] groupModes = { SkillRules.CountSources };

            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Torso, Torso, Torso }, new[] { 10, 20, 20 }, 3));
            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Torso, Torso, Torso }, new[] { 10, 20, 30 }, 3));
        }

        [Test]
        public void GroupsOfBothKindsAreNeededTogether()
        {
            int[] groupMasks = { Fire, Torso };
            int[] groupNeeds = { 1, 2 };
            int[] groupModes = { SkillRules.CountTags, SkillRules.CountSources };

            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Torso, Torso }, new[] { 10, 20 }, 2));
            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire, Torso }, new[] { 10, 10 }, 2));
            Assert.IsTrue(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new[] { Fire | Torso, Torso }, new[] { 10, 20 }, 2));
        }

        [Test]
        public void ACheckWithNoGroupsIsNeverSatisfied()
        {
            Assert.IsFalse(SkillRules.Satisfied(new int[0], new int[0], new int[0], new[] { Fire, Cold }, new[] { 1, 2 }, 2));
            Assert.IsFalse(SkillRules.Satisfied(null, null, null, new[] { Fire, Cold }, new[] { 1, 2 }, 2));
        }

        [Test]
        public void WithNothingTouchingNoGroupIsSatisfied()
        {
            int[] groupMasks = { Fire };
            int[] groupNeeds = { 1 };
            int[] groupModes = { SkillRules.CountTags };

            Assert.IsFalse(SkillRules.Satisfied(groupMasks, groupNeeds, groupModes, new int[0], new int[0], 0));
        }

        [Test]
        public void TheWantedTagsAreThoseOfEveryGroup()
        {
            Assert.AreEqual(Fire | Cold | Torso, SkillRules.Wanted(new[] { Fire | Cold, Torso, Fire }));
            Assert.AreEqual(0, SkillRules.Wanted(new int[0]));
            Assert.AreEqual(0, SkillRules.Wanted(null));
        }

        // ---- Cancelled ----

        [Test]
        public void ACancelTagOnAnyContactCancels()
        {
            Assert.IsTrue(SkillRules.Cancelled(Cold, new[] { Fire, Cold | Wet }, 2));
        }

        [Test]
        public void WithoutACancelTagNothingIsCancelled()
        {
            Assert.IsFalse(SkillRules.Cancelled(Cold, new[] { Fire, Wet }, 2));
            Assert.IsFalse(SkillRules.Cancelled(Cold, new int[0], 0));
            Assert.IsFalse(SkillRules.Cancelled(0, new[] { Fire, Cold }, 2));
        }

        [Test]
        public void ACancelTagBeyondCountIsNotThere()
        {
            Assert.IsFalse(SkillRules.Cancelled(Cold, new[] { Fire, Cold }, 1));
        }

        // ---- MasterAction ----

        [Test]
        public void ACompleteTagCompletesWhetherOrNotTheCheckIsComplete()
        {
            Assert.AreEqual(SkillRules.MasterComplete, SkillRules.MasterAction(Fire, Fire, Cold, false));
            Assert.AreEqual(SkillRules.MasterComplete, SkillRules.MasterAction(Fire, Fire, Cold, true));
        }

        [Test]
        public void AResetTagResetsWhetherOrNotTheCheckIsComplete()
        {
            Assert.AreEqual(SkillRules.MasterReset, SkillRules.MasterAction(Cold, Fire, Cold, false));
            Assert.AreEqual(SkillRules.MasterReset, SkillRules.MasterAction(Cold, Fire, Cold, true));
        }

        [Test]
        public void AContactWithNoMasterTagDoesNothingOutright()
        {
            Assert.AreEqual(SkillRules.MasterNone, SkillRules.MasterAction(Wet | Torso, Fire, Cold, false));
            Assert.AreEqual(SkillRules.MasterNone, SkillRules.MasterAction(0, Fire, Cold, true));
            Assert.AreEqual(SkillRules.MasterNone, SkillRules.MasterAction(Fire, 0, 0, false));
        }

        [Test]
        public void ATagInBothMasksCompletesACheckThatIsNotComplete()
        {
            Assert.AreEqual(SkillRules.MasterComplete, SkillRules.MasterAction(Torso, Torso, Torso, false));
        }

        [Test]
        public void ATagInBothMasksResetsACheckThatIsComplete()
        {
            Assert.AreEqual(SkillRules.MasterReset, SkillRules.MasterAction(Torso, Torso, Torso, true));
        }

        [Test]
        public void AContactBringingACompleteTagAndAResetTagTogglesToo()
        {
            // Two different tags on one contact, one from each list: neither wins, it toggles.
            Assert.AreEqual(SkillRules.MasterComplete, SkillRules.MasterAction(Fire | Cold, Fire, Cold, false));
            Assert.AreEqual(SkillRules.MasterReset, SkillRules.MasterAction(Fire | Cold, Fire, Cold, true));
        }

        [Test]
        public void OtherTagsOnAMasterContactDoNotChangeWhatItDoes()
        {
            Assert.AreEqual(SkillRules.MasterComplete, SkillRules.MasterAction(Fire | Wet | Torso, Fire, Cold, false));
            Assert.AreEqual(SkillRules.MasterReset, SkillRules.MasterAction(Cold | Wet | Torso, Fire, Cold, false));
        }

        // ---- InRange ----

        [Test]
        public void ARangeIncludesBothItsEnds()
        {
            Assert.IsTrue(SkillRules.InRange(0.25f, 0.25f, 0.75f));
            Assert.IsTrue(SkillRules.InRange(0.75f, 0.25f, 0.75f));
            Assert.IsTrue(SkillRules.InRange(0.5f, 0.25f, 0.75f));
        }

        [Test]
        public void AValueOutsideARangeIsNotInIt()
        {
            Assert.IsFalse(SkillRules.InRange(0.2499f, 0.25f, 0.75f));
            Assert.IsFalse(SkillRules.InRange(0.7501f, 0.25f, 0.75f));
        }

        [Test]
        public void ARangeOfOnePointHoldsThatPoint()
        {
            Assert.IsTrue(SkillRules.InRange(1f, 1f, 1f));
            Assert.IsFalse(SkillRules.InRange(0.999f, 1f, 1f));
        }
    }
}
