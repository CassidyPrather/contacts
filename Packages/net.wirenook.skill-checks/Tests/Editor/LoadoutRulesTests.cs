using System;
using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    public class LoadoutRulesTests
    {
        // The offer used throughout: three elements, of which a player may carry one, and three
        // tools, of which two.
        private const int Fire = 1 << 0;
        private const int Cold = 1 << 1;
        private const int Wet = 1 << 2;
        private const int Weapon = 1 << 3;
        private const int Shield = 1 << 4;
        private const int Brush = 1 << 5;

        private const int FireIndex = 0;
        private const int ColdIndex = 1;
        private const int WetIndex = 2;
        private const int WeaponIndex = 3;
        private const int ShieldIndex = 4;
        private const int BrushIndex = 5;

        private static readonly int[] Groups = { Fire | Cold | Wet, Weapon | Shield | Brush };
        private static readonly int[] Most = { 1, 2 };
        private const int NoTotal = -1;

        private static LoadoutSpec Offer()
        {
            return new LoadoutSpec()
                .Offer("Element", 1, SkillTags.Fire, SkillTags.Cold, SkillTags.Wet)
                .Offer("Tool", 2, SkillTags.Weapon, SkillTags.Shield, SkillTags.Brush);
        }

        // ---- Valid ----

        [Test]
        public void UpToTwoOfFiveMayBeChosen()
        {
            Assert.IsTrue(LoadoutRules.Valid(0, null, null, 2));
            Assert.IsTrue(LoadoutRules.Valid(0b00100, null, null, 2));
            Assert.IsTrue(LoadoutRules.Valid(0b10100, null, null, 2));
            Assert.IsFalse(LoadoutRules.Valid(0b10101, null, null, 2));
            Assert.IsFalse(LoadoutRules.Valid(0b11111, null, null, 2));
        }

        [Test]
        public void OneFromThisGroupAndTwoFromThat()
        {
            Assert.IsTrue(LoadoutRules.Valid(Fire | Weapon | Shield, Groups, Most, NoTotal));
            Assert.IsTrue(LoadoutRules.Valid(Wet | Brush, Groups, Most, NoTotal));
            Assert.IsFalse(LoadoutRules.Valid(Fire | Cold, Groups, Most, NoTotal));
            Assert.IsFalse(LoadoutRules.Valid(Weapon | Shield | Brush, Groups, Most, NoTotal));
        }

        [Test]
        public void TheTotalAndTheGroupsAllHaveToBeRespected()
        {
            Assert.IsTrue(LoadoutRules.Valid(Fire | Weapon, Groups, Most, 2));
            Assert.IsFalse(LoadoutRules.Valid(Fire | Weapon | Shield, Groups, Most, 2));
            Assert.IsFalse(LoadoutRules.Valid(Fire | Cold, Groups, Most, 2));
        }

        [Test]
        public void ALimitBelowZeroIsNoLimit()
        {
            int everything = Fire | Cold | Wet | Weapon | Shield | Brush;

            Assert.IsTrue(LoadoutRules.Valid(everything, null, null, -1));
            Assert.IsTrue(LoadoutRules.Valid(everything, Groups, new[] { -1, -1 }, -1));
            Assert.IsTrue(LoadoutRules.Valid(Fire | Cold | Wet | Weapon, Groups, new[] { -1, 2 }, -1));
            Assert.IsFalse(LoadoutRules.Valid(everything, Groups, new[] { -1, 2 }, -1));
            Assert.IsFalse(LoadoutRules.Valid(everything, Groups, new[] { -1, -1 }, 5));
        }

        [Test]
        public void ALimitOfZeroAllowsNone()
        {
            Assert.IsTrue(LoadoutRules.Valid(0, Groups, Most, 0));
            Assert.IsFalse(LoadoutRules.Valid(Fire, Groups, Most, 0));
            Assert.IsFalse(LoadoutRules.Valid(Fire, Groups, new[] { 0, 2 }, NoTotal));
            Assert.IsTrue(LoadoutRules.Valid(Weapon, Groups, new[] { 0, 2 }, NoTotal));
        }

        [Test]
        public void ATagInNoGroupIsBoundOnlyByTheTotal()
        {
            int loose = 1 << 8;

            Assert.IsTrue(LoadoutRules.Valid(Fire | Weapon | Shield | loose, Groups, Most, 4));
            Assert.IsFalse(LoadoutRules.Valid(Fire | Weapon | Shield | loose, Groups, Most, 3));
        }

        [Test]
        public void CountIsHowManyTagsASelectionHolds()
        {
            Assert.AreEqual(0, LoadoutRules.Count(0));
            Assert.AreEqual(3, LoadoutRules.Count(Fire | Weapon | Brush));
        }

        // ---- CanAdd ----

        [Test]
        public void ATagCanBeAddedWhileItsGroupHasRoom()
        {
            Assert.IsTrue(LoadoutRules.CanAdd(0, FireIndex, Groups, Most, NoTotal));
            Assert.IsTrue(LoadoutRules.CanAdd(Fire | Weapon, ShieldIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void ATagCannotBeAddedToAFullGroup()
        {
            Assert.IsFalse(LoadoutRules.CanAdd(Fire, ColdIndex, Groups, Most, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(Weapon | Shield, BrushIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void ATagCannotBeAddedPastTheTotal()
        {
            Assert.IsFalse(LoadoutRules.CanAdd(Weapon | Shield, FireIndex, Groups, Most, 2));
        }

        [Test]
        public void ATagAlreadyChosenCannotBeAdded()
        {
            Assert.IsFalse(LoadoutRules.CanAdd(Fire, FireIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void ATagInTwoGroupsCountsInBoth()
        {
            // Index 1 sits in both groups; each allows one.
            int[] overlapping = { 0b011, 0b110 };
            int[] one = { 1, 1 };

            Assert.IsTrue(LoadoutRules.CanAdd(0, 1, overlapping, one, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(0b001, 1, overlapping, one, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(0b100, 1, overlapping, one, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(0b010, 0, overlapping, one, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(0b010, 2, overlapping, one, NoTotal));
            Assert.IsTrue(LoadoutRules.CanAdd(0b001, 2, overlapping, one, NoTotal));
        }

        // ---- Toggle ----

        [Test]
        public void PressingAChosenTagRemovesIt()
        {
            Assert.AreEqual(Weapon, LoadoutRules.Toggle(Fire | Weapon, FireIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void PressingAChosenTagRemovesItEvenFromASelectionOverItsLimits()
        {
            Assert.AreEqual(Cold | Wet, LoadoutRules.Toggle(Fire | Cold | Wet, FireIndex, Groups, Most, 1));
        }

        [Test]
        public void PressingATagAddsItWhenTheLimitsAllow()
        {
            Assert.AreEqual(Fire, LoadoutRules.Toggle(0, FireIndex, Groups, Most, NoTotal));
            Assert.AreEqual(Fire | Weapon | Brush, LoadoutRules.Toggle(Fire | Weapon, BrushIndex, Groups, Most, 3));
        }

        [Test]
        public void PressingATagTheLimitsRefuseLeavesTheSelectionAsItWas()
        {
            Assert.AreEqual(Fire, LoadoutRules.Toggle(Fire, ColdIndex, Groups, Most, NoTotal));
            Assert.AreEqual(Weapon | Shield, LoadoutRules.Toggle(Weapon | Shield, BrushIndex, Groups, Most, NoTotal));
            Assert.AreEqual(Weapon | Shield, LoadoutRules.Toggle(Weapon | Shield, FireIndex, Groups, Most, 2));
        }

        [Test]
        public void PressingUpToTwoOfFiveStopsAtTwo()
        {
            int selection = 0;
            selection = LoadoutRules.Toggle(selection, 0, null, null, 2);
            selection = LoadoutRules.Toggle(selection, 3, null, null, 2);
            Assert.AreEqual(0b01001, selection);

            selection = LoadoutRules.Toggle(selection, 4, null, null, 2);
            Assert.AreEqual(0b01001, selection);

            selection = LoadoutRules.Toggle(selection, 0, null, null, 2);
            selection = LoadoutRules.Toggle(selection, 4, null, null, 2);
            Assert.AreEqual(0b11000, selection);
        }

        [Test]
        public void AnIndexOutsideAMaskChangesNothing()
        {
            Assert.AreEqual(Fire, LoadoutRules.Toggle(Fire, -1, Groups, Most, NoTotal));
            Assert.AreEqual(Fire, LoadoutRules.Toggle(Fire, SkillRules.MaxTags, Groups, Most, NoTotal));
            Assert.AreEqual(Fire, LoadoutRules.Toggle(Fire, 99, Groups, Most, NoTotal));
            Assert.AreEqual(Fire, LoadoutRules.ToggleReplacing(Fire, -1, Groups, Most, NoTotal));
            Assert.AreEqual(Fire, LoadoutRules.ToggleReplacing(Fire, SkillRules.MaxTags, Groups, Most, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(Fire, -1, Groups, Most, NoTotal));
            Assert.IsFalse(LoadoutRules.CanAdd(Fire, SkillRules.MaxTags, Groups, Most, NoTotal));
        }

        [Test]
        public void TheLastPlaceAMaskHoldsCanBeChosenAndGivenUp()
        {
            int last = SkillRules.MaxTags - 1;

            int chosen = LoadoutRules.Toggle(0, last, null, null, NoTotal);
            Assert.AreEqual(1 << last, chosen);
            Assert.AreEqual(0, LoadoutRules.Toggle(chosen, last, null, null, NoTotal));
        }

        // ---- ToggleReplacing ----

        [Test]
        public void InAGroupThatAllowsOneAPressReplacesTheOneChosen()
        {
            Assert.AreEqual(Cold, LoadoutRules.ToggleReplacing(Fire, ColdIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void AReplacementLeavesTheOtherGroupsAlone()
        {
            Assert.AreEqual(Wet | Weapon | Shield, LoadoutRules.ToggleReplacing(Fire | Weapon | Shield, WetIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void AFullGroupThatAllowsTwoStillRefuses()
        {
            Assert.AreEqual(Weapon | Shield, LoadoutRules.ToggleReplacing(Weapon | Shield, BrushIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void TheTotalStillRefusesAnAddition()
        {
            Assert.AreEqual(Weapon | Shield, LoadoutRules.ToggleReplacing(Weapon | Shield, FireIndex, Groups, Most, 2));
        }

        [Test]
        public void AReplacementDoesNotGrowTheSelectionSoAFullTotalAllowsIt()
        {
            Assert.AreEqual(Cold | Weapon, LoadoutRules.ToggleReplacing(Fire | Weapon, ColdIndex, Groups, Most, 2));
        }

        [Test]
        public void PressingAChosenTagRemovesItWhenReplacingToo()
        {
            Assert.AreEqual(Weapon, LoadoutRules.ToggleReplacing(Fire | Weapon, FireIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void WithRoomInTheGroupReplacingAddsLikeAPlainPress()
        {
            Assert.AreEqual(Fire | Weapon, LoadoutRules.ToggleReplacing(Weapon, FireIndex, Groups, Most, NoTotal));
            Assert.AreEqual(Weapon | Brush, LoadoutRules.ToggleReplacing(Weapon, BrushIndex, Groups, Most, NoTotal));
        }

        [Test]
        public void ARefusedReplacementGivesNothingUp()
        {
            // Index 1 is in a group of one (with 0) and in a group of two (with 2 and 3) that is
            // full. Replacing 0 would still overfill the group of two, so nothing changes.
            int[] masks = { 0b0011, 0b1110 };
            int[] most = { 1, 2 };

            Assert.AreEqual(0b1101, LoadoutRules.ToggleReplacing(0b1101, 1, masks, most, NoTotal));
        }

        [Test]
        public void ATagInTwoGroupsOfOneReplacesTheChoiceInBoth()
        {
            int[] overlapping = { 0b011, 0b110 };
            int[] one = { 1, 1 };

            Assert.AreEqual(0b010, LoadoutRules.ToggleReplacing(0b101, 1, overlapping, one, NoTotal));
        }

        [Test]
        public void WithoutGroupsReplacingIsAPlainPress()
        {
            Assert.AreEqual(0b011, LoadoutRules.ToggleReplacing(0b001, 1, null, null, 2));
            Assert.AreEqual(0b011, LoadoutRules.ToggleReplacing(0b011, 2, null, null, 2));
            Assert.AreEqual(0b001, LoadoutRules.ToggleReplacing(0b011, 1, null, null, 2));
        }

        // ---- Enough ----

        [Test]
        public void EnoughIsAtLeastWhatEachGroupAsksFor()
        {
            int[] least = { 1, 2 };

            Assert.IsFalse(LoadoutRules.Enough(0, Groups, least));
            Assert.IsFalse(LoadoutRules.Enough(Fire | Weapon, Groups, least));
            Assert.IsFalse(LoadoutRules.Enough(Weapon | Shield, Groups, least));
            Assert.IsTrue(LoadoutRules.Enough(Fire | Weapon | Shield, Groups, least));
            Assert.IsTrue(LoadoutRules.Enough(Fire | Cold | Weapon | Shield | Brush, Groups, least));
        }

        [Test]
        public void GroupsThatAskForNothingAreAlwaysSatisfied()
        {
            Assert.IsTrue(LoadoutRules.Enough(0, Groups, new[] { 0, 0 }));
            Assert.IsTrue(LoadoutRules.Enough(0, null, null));
            Assert.IsTrue(LoadoutRules.Enough(Fire, null, null));
        }

        // ---- LoadoutSpec ----

        [Test]
        public void AnOfferListsItsTagsInTheOrderOffered()
        {
            LoadoutSpec spec = Offer();

            CollectionAssert.AreEqual(
                new[] { SkillTags.Fire, SkillTags.Cold, SkillTags.Wet, SkillTags.Weapon, SkillTags.Shield, SkillTags.Brush },
                spec.Tags);
        }

        [Test]
        public void OfferHandsTheSpecBackAndKeepsTheGroupAsDescribed()
        {
            var spec = new LoadoutSpec();

            Assert.AreSame(spec, spec.Offer("Element", 1, SkillTags.Fire, SkillTags.Cold));
            Assert.AreEqual(1, spec.Groups.Count);
            Assert.AreEqual("Element", spec.Groups[0].Name);
            Assert.AreEqual(1, spec.Groups[0].Most);
            CollectionAssert.AreEqual(new[] { SkillTags.Fire, SkillTags.Cold }, spec.Groups[0].Tags);
        }

        [Test]
        public void ALoadoutHasNoTotalLimitUntilGivenOne()
        {
            Assert.AreEqual(-1, new LoadoutSpec().Most);
        }

        [Test]
        public void ATagOfferedInTwoGroupsIsOnTheOfferOnceAndInBothMasks()
        {
            LoadoutSpec spec = new LoadoutSpec()
                .Offer("First", 1, SkillTags.Fire, SkillTags.Cold)
                .Offer("Second", 1, SkillTags.Cold, SkillTags.Wet);

            CollectionAssert.AreEqual(new[] { SkillTags.Fire, SkillTags.Cold, SkillTags.Wet }, spec.Tags);
            CollectionAssert.AreEqual(new[] { 0b011, 0b110 }, spec.GroupMasks());
        }

        [Test]
        public void TheGroupMasksLineUpWithTheOffer()
        {
            LoadoutSpec spec = Offer();

            CollectionAssert.AreEqual(Groups, spec.GroupMasks());
        }

        [Test]
        public void GroupMostIsEachGroupsLimitInOrder()
        {
            CollectionAssert.AreEqual(Most, Offer().GroupMost());
        }

        [Test]
        public void SelectedNamesTheChosenTagsInOfferOrder()
        {
            LoadoutSpec spec = Offer();

            CollectionAssert.AreEqual(new[] { SkillTags.Fire, SkillTags.Shield, SkillTags.Brush }, spec.Selected(Brush | Fire | Shield));
            CollectionAssert.AreEqual(new string[0], spec.Selected(0));
        }

        [Test]
        public void SelectedIgnoresPlacesBeyondTheOffer()
        {
            LoadoutSpec spec = Offer();

            CollectionAssert.AreEqual(new[] { SkillTags.Wet }, spec.Selected(Wet | (1 << 20)));
        }

        [Test]
        public void OfferingMoreTagsThanAMaskHoldsIsRefused()
        {
            var tags = new string[SkillRules.MaxTags + 1];
            for (int i = 0; i < tags.Length; i++) tags[i] = "Tag" + i;
            LoadoutSpec spec = new LoadoutSpec().Offer("Everything", 3, tags);

            Assert.Throws<InvalidOperationException>(() => spec.GroupMasks());
        }

        [Test]
        public void OfferingExactlyAsManyTagsAsAMaskHoldsIsAccepted()
        {
            var tags = new string[SkillRules.MaxTags];
            for (int i = 0; i < tags.Length; i++) tags[i] = "Tag" + i;
            LoadoutSpec spec = new LoadoutSpec().Offer("Everything", 3, tags);

            Assert.AreEqual((1 << SkillRules.MaxTags) - 1, spec.GroupMasks()[0]);
        }

        [Test]
        public void APlayerPicksOneElementAndTwoToolsByPressingButtons()
        {
            LoadoutSpec spec = Offer();
            spec.Most = 3;
            int[] masks = spec.GroupMasks();
            int[] most = spec.GroupMost();
            int selection = 0;

            selection = LoadoutRules.ToggleReplacing(selection, spec.Tags.IndexOf(SkillTags.Fire), masks, most, spec.Most);
            selection = LoadoutRules.ToggleReplacing(selection, spec.Tags.IndexOf(SkillTags.Weapon), masks, most, spec.Most);
            selection = LoadoutRules.ToggleReplacing(selection, spec.Tags.IndexOf(SkillTags.Wet), masks, most, spec.Most);
            selection = LoadoutRules.ToggleReplacing(selection, spec.Tags.IndexOf(SkillTags.Brush), masks, most, spec.Most);
            selection = LoadoutRules.ToggleReplacing(selection, spec.Tags.IndexOf(SkillTags.Shield), masks, most, spec.Most);

            CollectionAssert.AreEqual(new[] { SkillTags.Wet, SkillTags.Weapon, SkillTags.Brush }, spec.Selected(selection));
            Assert.IsTrue(LoadoutRules.Valid(selection, masks, most, spec.Most));
            Assert.IsTrue(LoadoutRules.Enough(selection, masks, new[] { 1, 2 }));
        }
    }
}
