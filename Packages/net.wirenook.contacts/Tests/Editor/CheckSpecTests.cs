using System;
using NUnit.Framework;

namespace Wirenook.SkillChecks.Tests
{
    public class CheckSpecTests
    {
        private const float Tolerance = 0.0001f;

        // ---- TagGroup ----

        [Test]
        public void AGroupWithoutTagsIsRefused()
        {
            Assert.Throws<ArgumentException>(() => new TagGroup(1, SkillRules.CountTags));
            Assert.Throws<ArgumentException>(() => new TagGroup(1, SkillRules.CountTags, null));
            Assert.Throws<ArgumentException>(() => TagGroup.AnyOf());
            Assert.Throws<ArgumentException>(() => TagGroup.SourcesOf(2));
        }

        [Test]
        public void AGroupThatNeedsNothingIsRefused()
        {
            Assert.Throws<ArgumentException>(() => new TagGroup(0, SkillRules.CountTags, SkillTags.Fire));
            Assert.Throws<ArgumentException>(() => TagGroup.DifferentOf(-1, SkillTags.Fire));
            Assert.Throws<ArgumentException>(() => TagGroup.SourcesOf(0, SkillTags.Torso));
        }

        [Test]
        public void AGroupCannotNeedMoreDifferentTagsThanItHas()
        {
            Assert.Throws<ArgumentException>(() => TagGroup.DifferentOf(3, SkillTags.Fire, SkillTags.Hot));
        }

        [Test]
        public void AGroupMayNeedEveryOneOfItsTags()
        {
            TagGroup group = TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot);

            Assert.AreEqual(2, group.Need);
        }

        [Test]
        public void AGroupCountingSourcesMayNeedMoreSourcesThanItHasTags()
        {
            TagGroup group = TagGroup.SourcesOf(3, SkillTags.Torso);

            Assert.AreEqual(3, group.Need);
            Assert.AreEqual(SkillRules.CountSources, group.Mode);
            CollectionAssert.AreEqual(new[] { SkillTags.Torso }, group.Tags);
        }

        [Test]
        public void AnyOfNeedsOneTagOfTheGroup()
        {
            TagGroup group = TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot);

            Assert.AreEqual(1, group.Need);
            Assert.AreEqual(SkillRules.CountTags, group.Mode);
            CollectionAssert.AreEqual(new[] { SkillTags.Fire, SkillTags.Hot }, group.Tags);
        }

        [Test]
        public void DifferentOfNeedsThatManyDifferentTags()
        {
            TagGroup group = TagGroup.DifferentOf(2, SkillTags.Fire, SkillTags.Hot, SkillTags.Wind);

            Assert.AreEqual(2, group.Need);
            Assert.AreEqual(SkillRules.CountTags, group.Mode);
        }

        // ---- SignalSpec ----

        [Test]
        public void ASignalsNameStartsWithTheSignalPrefix()
        {
            Assert.Throws<ArgumentException>(() => new SignalSpec("other", 0f, 1f));
            Assert.Throws<ArgumentException>(() => new SignalSpec(null, 0f, 1f));
            Assert.Throws<ArgumentException>(() => new SignalSpec("", 0f, 1f));
            Assert.Throws<ArgumentException>(() => SignalSpec.WhenComplete("other"));
        }

        [Test]
        public void ASignalsRangeRunsFromItsLowerEndToItsUpperEnd()
        {
            Assert.Throws<ArgumentException>(() => new SignalSpec("@other", 0.75f, 0.25f));
        }

        [Test]
        public void ASignalKeepsItsNameAndRange()
        {
            var signal = new SignalSpec("@other", 0.25f, 0.75f);

            Assert.AreEqual("@other", signal.Name);
            Assert.AreEqual(0.25f, signal.Min, Tolerance);
            Assert.AreEqual(0.75f, signal.Max, Tolerance);
        }

        [Test]
        public void ASignalsRangeMayBeASinglePoint()
        {
            var signal = new SignalSpec("@other", 0.5f, 0.5f);

            Assert.AreEqual(signal.Min, signal.Max, 0f);
        }

        [Test]
        public void WhenCompleteIsTheRangeThatHoldsOnlyFull()
        {
            SignalSpec signal = SignalSpec.WhenComplete("@door");

            Assert.AreEqual("@door", signal.Name);
            Assert.IsTrue(SkillRules.InRange(1f, signal.Min, signal.Max));
            Assert.IsFalse(SkillRules.InRange(0.99f, signal.Min, signal.Max));
        }

        // ---- Compile ----

        private static CheckSpec Kettle()
        {
            var spec = new CheckSpec
            {
                CancelTags = new[] { SkillTags.Cold, SkillTags.Water },
                CompleteTags = new[] { SkillTags.GameMaster, SkillTags.Technician },
                ResetTags = new[] { SkillTags.Technician },
            };
            spec.Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot));
            spec.Need(TagGroup.DifferentOf(2, SkillTags.Water, SkillTags.Fire, "@stove"));
            spec.Need(TagGroup.SourcesOf(2, SkillTags.Hand, SkillTags.HandL, SkillTags.HandR));
            spec.Signal(new SignalSpec("@stove", 0.5f, 1f));
            return spec;
        }

        [Test]
        public void TheTagTableHasEachTagOnce()
        {
            CompiledCheck compiled = Kettle().Compile();

            CollectionAssert.AllItemsAreUnique(compiled.Tags);
            CollectionAssert.AreEquivalent(
                new[]
                {
                    SkillTags.Fire, SkillTags.Hot, SkillTags.Water, "@stove", SkillTags.Hand, SkillTags.HandL,
                    SkillTags.HandR, SkillTags.Cold, SkillTags.GameMaster, SkillTags.Technician,
                },
                compiled.Tags);
        }

        [Test]
        public void TheGroupMasksLineUpWithTheTable()
        {
            CheckSpec spec = Kettle();
            CompiledCheck compiled = spec.Compile();

            Assert.AreEqual(spec.Groups.Count, compiled.GroupMasks.Length);
            for (int g = 0; g < spec.Groups.Count; g++)
            {
                Assert.AreEqual(SkillRules.Mask(compiled.Tags, spec.Groups[g].Tags), compiled.GroupMasks[g], "group " + g);
                Assert.AreEqual(spec.Groups[g].Tags.Length, SkillRules.PopCount(compiled.GroupMasks[g]), "group " + g);
            }
        }

        [Test]
        public void TheGroupNeedsAndModesAreCarriedOver()
        {
            CompiledCheck compiled = Kettle().Compile();

            CollectionAssert.AreEqual(new[] { 1, 2, 2 }, compiled.GroupNeeds);
            CollectionAssert.AreEqual(
                new[] { SkillRules.CountTags, SkillRules.CountTags, SkillRules.CountSources }, compiled.GroupModes);
        }

        [Test]
        public void TheCancelAndMasterMasksLineUpWithTheTable()
        {
            CheckSpec spec = Kettle();
            CompiledCheck compiled = spec.Compile();

            Assert.AreEqual(SkillRules.Mask(compiled.Tags, spec.CancelTags), compiled.CancelMask);
            Assert.AreEqual(SkillRules.Mask(compiled.Tags, spec.CompleteTags), compiled.CompleteMask);
            Assert.AreEqual(SkillRules.Mask(compiled.Tags, spec.ResetTags), compiled.ResetMask);
            Assert.AreEqual(2, SkillRules.PopCount(compiled.CancelMask));
            Assert.AreEqual(2, SkillRules.PopCount(compiled.CompleteMask));
            Assert.AreEqual(1, SkillRules.PopCount(compiled.ResetMask));
        }

        [Test]
        public void ATagUsedInTwoPlacesHasTheSameBitInBoth()
        {
            CompiledCheck compiled = Kettle().Compile();
            int water = SkillRules.Bit(compiled.Tags, SkillTags.Water);
            int technician = SkillRules.Bit(compiled.Tags, SkillTags.Technician);

            Assert.AreNotEqual(0, water);
            Assert.AreEqual(water, compiled.GroupMasks[1] & water);
            Assert.AreEqual(water, compiled.CancelMask & water);
            Assert.AreNotEqual(0, technician);
            Assert.AreEqual(technician, compiled.CompleteMask & compiled.ResetMask);
        }

        [Test]
        public void MasterTagsAreNotInAnyGroupUnlessAGroupNamesThem()
        {
            CompiledCheck compiled = Kettle().Compile();

            Assert.AreEqual(0, SkillRules.Wanted(compiled.GroupMasks) & (compiled.CompleteMask | compiled.ResetMask));
        }

        [Test]
        public void TheContactTagsAreTheTableWithoutSignals()
        {
            CompiledCheck compiled = Kettle().Compile();

            CollectionAssert.Contains(compiled.Tags, "@stove");
            CollectionAssert.DoesNotContain(compiled.ContactTags, "@stove");
            Assert.AreEqual(compiled.Tags.Length - 1, compiled.ContactTags.Length);
            foreach (string tag in compiled.ContactTags)
            {
                CollectionAssert.Contains(compiled.Tags, tag);
                Assert.IsFalse(tag.StartsWith(SkillTags.SignalPrefix, StringComparison.Ordinal), tag);
            }
        }

        [Test]
        public void ASignalsMaskAndRangeLineUpWithTheTable()
        {
            CompiledCheck compiled = Kettle().Compile();

            Assert.AreEqual(1, compiled.SignalMasks.Length);
            Assert.AreEqual(SkillRules.Bit(compiled.Tags, "@stove"), compiled.SignalMasks[0]);
            Assert.AreNotEqual(0, compiled.SignalMasks[0]);
            Assert.AreEqual(0.5f, compiled.SignalMin[0], Tolerance);
            Assert.AreEqual(1f, compiled.SignalMax[0], Tolerance);
        }

        [Test]
        public void ASignalNoGroupNamesIsStillInTheTable()
        {
            CheckSpec spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire)).Signal(SignalSpec.WhenComplete("@unused"));
            CompiledCheck compiled = spec.Compile();

            CollectionAssert.AreEqual(new[] { SkillTags.Fire, "@unused" }, compiled.Tags);
            CollectionAssert.AreEqual(new[] { SkillTags.Fire }, compiled.ContactTags);
        }

        [Test]
        public void AGroupNamingASignalTheCheckDoesNotDefineIsRefused()
        {
            CheckSpec spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire, "@nowhere"));

            Assert.Throws<InvalidOperationException>(() => spec.Compile());
        }

        [Test]
        public void AGroupNamingADifferentSignalFromTheOneDefinedIsRefused()
        {
            CheckSpec spec = new CheckSpec()
                .Need(TagGroup.AnyOf("@nowhere"))
                .Signal(SignalSpec.WhenComplete("@somewhere"));

            Assert.Throws<InvalidOperationException>(() => spec.Compile());
        }

        [Test]
        public void MoreTagsThanAMaskHoldsIsRefused()
        {
            var tags = new string[SkillRules.MaxTags + 1];
            for (int i = 0; i < tags.Length; i++) tags[i] = "Tag" + i;
            CheckSpec spec = new CheckSpec().Need(TagGroup.AnyOf(tags));

            Assert.Throws<InvalidOperationException>(() => spec.Compile());
        }

        [Test]
        public void TagsSpreadOverGroupsAndListsCountTowardsTheSameLimit()
        {
            var tags = new string[SkillRules.MaxTags];
            for (int i = 0; i < tags.Length; i++) tags[i] = "Tag" + i;
            CheckSpec spec = new CheckSpec { CancelTags = new[] { "OneTooMany" } }.Need(TagGroup.AnyOf(tags));

            Assert.Throws<InvalidOperationException>(() => spec.Compile());
        }

        [Test]
        public void ExactlyAsManyTagsAsAMaskHoldsIsAccepted()
        {
            var tags = new string[SkillRules.MaxTags];
            for (int i = 0; i < tags.Length; i++) tags[i] = "Tag" + i;
            CheckSpec spec = new CheckSpec { CancelTags = new[] { "Tag0" } }.Need(TagGroup.AnyOf(tags));

            CompiledCheck compiled = spec.Compile();

            Assert.AreEqual(SkillRules.MaxTags, compiled.Tags.Length);
            Assert.AreEqual((1 << SkillRules.MaxTags) - 1, compiled.GroupMasks[0]);
            Assert.AreEqual(1, compiled.CancelMask);
        }

        [Test]
        public void AnEmptyTagIsRefused()
        {
            Assert.Throws<ArgumentException>(() => new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire, "")).Compile());
            Assert.Throws<ArgumentException>(() => new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire, null)).Compile());
            Assert.Throws<ArgumentException>(() => new CheckSpec { CancelTags = new[] { "" } }.Compile());
        }

        [Test]
        public void ACheckWithNoGroupsCompilesToEmptyArrays()
        {
            CompiledCheck compiled = new CheckSpec().Compile();

            Assert.AreEqual(0, compiled.Tags.Length);
            Assert.AreEqual(0, compiled.ContactTags.Length);
            Assert.AreEqual(0, compiled.GroupMasks.Length);
            Assert.AreEqual(0, compiled.GroupNeeds.Length);
            Assert.AreEqual(0, compiled.GroupModes.Length);
            Assert.AreEqual(0, compiled.SignalMasks.Length);
            Assert.AreEqual(0, compiled.CancelMask);
            Assert.AreEqual(0, compiled.CompleteMask);
            Assert.AreEqual(0, compiled.ResetMask);
        }

        [Test]
        public void NeedAndSignalAddToTheSpecAndHandItBack()
        {
            var spec = new CheckSpec();
            TagGroup group = TagGroup.AnyOf(SkillTags.Fire);
            SignalSpec signal = SignalSpec.WhenComplete("@other");

            Assert.AreSame(spec, spec.Need(group));
            Assert.AreSame(spec, spec.Signal(signal));
            Assert.AreSame(group, spec.Groups[0]);
            Assert.AreSame(signal, spec.Signals[0]);
        }

        [Test]
        public void WithoutWorldOnlyTagsEveryContactTagIsHeardFromAnything()
        {
            var spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot));
            spec.CompleteTags = new[] { SkillTags.GameMaster };

            CompiledCheck compiled = spec.Compile();

            CollectionAssert.AreEqual(compiled.ContactTags, compiled.SharedContactTags);
            CollectionAssert.IsEmpty(compiled.WorldContactTags);
        }

        [Test]
        public void WorldOnlyTagsAreSplitFromTheRest()
        {
            var spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire, SkillTags.Hot));
            spec.CancelTags = new[] { SkillTags.Water };
            spec.CompleteTags = new[] { SkillTags.GameMaster };
            spec.WorldOnlyTags = new[] { SkillTags.Fire, SkillTags.Hot, SkillTags.Water, SkillTags.Cold };

            CompiledCheck compiled = spec.Compile();

            CollectionAssert.AreEqual(new[] { SkillTags.Fire, SkillTags.Hot, SkillTags.Water }, compiled.WorldContactTags,
                "a world-only tag the check never names (Cold) is left out");
            CollectionAssert.AreEqual(new[] { SkillTags.GameMaster }, compiled.SharedContactTags);
            CollectionAssert.AreEquivalent(compiled.ContactTags, new[] { SkillTags.Fire, SkillTags.Hot, SkillTags.Water, SkillTags.GameMaster },
                "the masks still name every tag, wherever it is heard from");
        }

        [Test]
        public void ACheckMayHearOnlyTheWorld()
        {
            var spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Technician));
            spec.WorldOnlyTags = new[] { SkillTags.Technician };

            CompiledCheck compiled = spec.Compile();

            CollectionAssert.IsEmpty(compiled.SharedContactTags);
            CollectionAssert.AreEqual(new[] { SkillTags.Technician }, compiled.WorldContactTags);
        }

        [Test]
        public void AnEmptyWorldOnlyTagIsRefused()
        {
            var spec = new CheckSpec().Need(TagGroup.AnyOf(SkillTags.Fire));
            spec.WorldOnlyTags = new[] { "" };

            Assert.Throws<ArgumentException>(() => spec.Compile());
        }

        // ---- Durations ----

        [Test]
        public void SecondsToFillIsOneOverTheAdvanceRateWhateverItsSign()
        {
            Assert.AreEqual(4f, new CheckSpec { AdvanceRate = 0.25f }.SecondsToFill, Tolerance);
            Assert.AreEqual(4f, new CheckSpec { AdvanceRate = -0.25f }.SecondsToFill, Tolerance);
        }

        [Test]
        public void SecondsToCancelIsOneOverTheCancelRateWhateverItsSign()
        {
            Assert.AreEqual(0.5f, new CheckSpec { CancelRate = 2f }.SecondsToCancel, Tolerance);
            Assert.AreEqual(0.5f, new CheckSpec { CancelRate = -2f }.SecondsToCancel, Tolerance);
        }

        [Test]
        public void SecondsToDriftIsOneOverTheIdleRateWhicheverWayItDrifts()
        {
            Assert.AreEqual(8f, new CheckSpec { IdleRate = -0.125f }.SecondsToDrift, Tolerance);
            Assert.AreEqual(8f, new CheckSpec { IdleRate = 0.125f }.SecondsToDrift, Tolerance);
        }

        [Test]
        public void SecondsToFadeIsOneOverAFallingCompleteRate()
        {
            Assert.AreEqual(2f, new CheckSpec { CompleteRate = -0.5f }.SecondsToFade, Tolerance);
        }

        [Test]
        public void ACheckThatStaysFullNeverFades()
        {
            Assert.IsTrue(float.IsPositiveInfinity(new CheckSpec { CompleteRate = 0f }.SecondsToFade));
            Assert.IsTrue(float.IsPositiveInfinity(new CheckSpec { CompleteRate = 0.5f }.SecondsToFade));
        }

        [Test]
        public void ARateOfNothingTakesForever()
        {
            var spec = new CheckSpec { AdvanceRate = 0f, CancelRate = 0f, IdleRate = 0f };

            Assert.IsTrue(float.IsPositiveInfinity(spec.SecondsToFill));
            Assert.IsTrue(float.IsPositiveInfinity(spec.SecondsToCancel));
            Assert.IsTrue(float.IsPositiveInfinity(spec.SecondsToDrift));
        }

        [Test]
        public void LeftAsItComesACheckFillsInASecondEmptiesInASecondAndOtherwiseHolds()
        {
            var spec = new CheckSpec();

            Assert.AreEqual(1f, spec.SecondsToFill, Tolerance);
            Assert.AreEqual(1f, spec.SecondsToCancel, Tolerance);
            Assert.IsTrue(float.IsPositiveInfinity(spec.SecondsToDrift));
            Assert.IsTrue(float.IsPositiveInfinity(spec.SecondsToFade));
            Assert.IsFalse(spec.Latch);
            Assert.AreEqual(0f, spec.ResetAfter, 0f);
            Assert.AreEqual(0f, spec.StartProgress, 0f);
            Assert.AreEqual(0f, spec.ProximityWeight, 0f);
        }

        [Test]
        public void ASimulatedFillTakesSecondsToFill()
        {
            CheckSpec spec = new CheckSpec { AdvanceRate = 0.25f }.Need(TagGroup.AnyOf(SkillTags.Fire));
            var check = new CheckSimulator(spec);

            check.Enter(0d, 1, SkillTags.Fire);

            Assert.IsFalse(check.IsComplete(spec.SecondsToFill - 0.125d));
            Assert.IsTrue(check.IsComplete(spec.SecondsToFill));
        }
    }
}
