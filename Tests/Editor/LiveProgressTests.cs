using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Live highlighting's progress bar: how long the active state has until it leaves on time alone.</summary>
    public class LiveProgressTests
    {
        StateMachineAsset _asset;

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
                UnityEngine.Object.DestroyImmediate(_asset);
        }

        [Test]
        public void AnExitTime_IsTheStatesTime()
        {
            var b = new StateMachineAssetBuilder();
            int hurt = b.AddState("Hurt", new RecordingState("Hurt"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.AddRule(hurt, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 20)));
            _asset = b.Build();

            Assert.AreEqual(20u, LiveProgress.ExitTicks(_asset, hurt, new RecordingContext()));
        }

        [Test]
        public void AStrictBound_LeavesOneTickLater()
        {
            var b = new StateMachineAssetBuilder();
            int hurt = b.AddState("Hurt", new RecordingState("Hurt"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.AddRule(hurt, idle, b.And(b.TicksInState(ValueComparison.Greater, 9)));
            _asset = b.Build();

            Assert.AreEqual(10u, LiveProgress.ExitTicks(_asset, hurt, new RecordingContext()));
        }

        [Test]
        public void AComboWindow_IsNotAnExit_ButTheExitTimeIs()
        {
            var b = new StateMachineAssetBuilder();
            int combo1 = b.AddState("Combo1", new RecordingState("Combo1"));
            int combo2 = b.AddState("Combo2", new RecordingState("Combo2"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.AddRule(combo1, combo2, b.And(
                b.Condition(new PressCondition("attack")),
                b.TicksInState(ValueComparison.GreaterOrEqual, 8),
                b.TicksInState(ValueComparison.Less, 30)));
            b.AddRule(combo1, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 30)));
            _asset = b.Build();

            Assert.AreEqual(30u, LiveProgress.ExitTicks(_asset, combo1, new RecordingContext()),
                "The window needs a press, so only the exit time counts.");
        }

        [Test]
        public void TheShortestExit_Wins()
        {
            var b = new StateMachineAssetBuilder();
            int landing = b.AddState("Landing", new RecordingState("Landing"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            int run = b.AddState("Run", new RecordingState("Run"));
            b.AddRule(landing, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 20)));
            b.AddRule(landing, run, b.Or(
                b.TicksInState(ValueComparison.GreaterOrEqual, 12),
                b.TicksInState(ValueComparison.GreaterOrEqual, 15)));
            _asset = b.Build();

            Assert.AreEqual(12u, LiveProgress.ExitTicks(_asset, landing, new RecordingContext()));
        }

        [Test]
        public void AnOr_LeavesByItsEarliestBranchOnTime_WhateverTheOthersWaitFor()
        {
            var b = new StateMachineAssetBuilder();
            int attack = b.AddState("Attack", new TimedState(40));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.AddRule(attack, idle, b.Or(b.WhenDone(), b.TicksInState(ValueComparison.GreaterOrEqual, 30)));
            _asset = b.Build();

            Assert.AreEqual(30u, LiveProgress.ExitTicks(_asset, attack, new RecordingContext()),
                "When Done may come sooner, but tick 30 is the latest it can stay.");
        }

        [Test]
        public void AnOr_InsideAnAndThatWaitsForSomethingElse_IsNotAnExit()
        {
            var b = new StateMachineAssetBuilder();
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            int attack = b.AddState("Attack", new RecordingState("Attack"));
            b.AddRule(idle, attack, b.And(
                b.Condition(new PressCondition("attack")),
                b.Or(b.Condition(new FlagCondition("ready")), b.TicksInState(ValueComparison.GreaterOrEqual, 5))));
            b.AddRule(idle, attack, b.And(b.Or(b.Condition(new FlagCondition("a")), b.Condition(new FlagCondition("b")))));
            _asset = b.Build();

            Assert.IsNull(LiveProgress.ExitTicks(_asset, idle, new RecordingContext()), "Both rules wait for something besides time.");
        }

        [Test]
        public void AStateWithoutAnExitOnTime_HasNoProgress()
        {
            var b = new StateMachineAssetBuilder();
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            int attack = b.AddState("Attack", new RecordingState("Attack"));
            b.AddRule(idle, attack, b.And(b.Condition(new PressCondition("attack"))));
            b.AddRule(idle, attack, b.And(b.TicksInState(ValueComparison.Less, 5)));
            _asset = b.Build();

            Assert.IsNull(LiveProgress.ExitTicks(_asset, idle, new RecordingContext()));
        }

        [Test]
        public void AVariableExitTime_ReadsTheContext()
        {
            var b = new StateMachineAssetBuilder { Values = new RecordingValues() };
            int hurt = b.AddState("Hurt", new RecordingState("Hurt"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.AddRule(hurt, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, "Health")));
            _asset = b.Build();

            Assert.AreEqual(7u, LiveProgress.ExitTicks(_asset, hurt, new RecordingContext { Health = 7 }));
        }

        [Test]
        public void AStatesOwnProgress_IsRead_AndClamped()
        {
            var b = new StateMachineAssetBuilder();
            int attack = b.AddState("Attack", new TimedState(4));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            _asset = b.Build();
            var context = new RecordingContext();

            Assert.AreEqual(0.25f, LiveProgress.StateProgress(_asset, attack, context, Info(1)));
            Assert.AreEqual(1f, LiveProgress.StateProgress(_asset, attack, context, Info(9)), "Past its length, it's done: full, not more.");
            Assert.IsNull(LiveProgress.StateProgress(_asset, idle, context, Info(1)), "A state that reports no progress is held.");
            Assert.IsNull(LiveProgress.StateProgress(_asset, attack, new OtherContext(), Info(1)), "A context of another type reads nothing.");
        }

        [Test]
        public void AStateWhoseProgressThrows_ShowsNone()
        {
            var b = new StateMachineAssetBuilder();
            int broken = b.AddState("Broken", new ThrowingProgressState());
            _asset = b.Build();

            Assert.IsNull(LiveProgress.StateProgress(_asset, broken, new RecordingContext(), Info(1)));
        }

        static StateInfo Info(uint ticksInState) => new StateInfo(100 + ticksInState, 100, StateInfo.None, StateInfo.None);

        [System.Serializable]
        sealed class ThrowingProgressState : RuntimeState<RecordingContext>
        {
            public override float? Progress(RecordingContext context, in StateInfo info) => throw new System.InvalidOperationException("broken");
        }

        [Test]
        public void Phase_GoesAroundOnceEveryPeriod()
        {
            Assert.AreEqual(0f, LiveProgress.Phase(0, 4));
            Assert.AreEqual(0.75f, LiveProgress.Phase(3, 4));
            Assert.AreEqual(0f, LiveProgress.Phase(4, 4), "Back where it started, so the stripes scroll without a jump.");
        }

        [Test]
        public void Fraction_IsClampedToOne()
        {
            Assert.AreEqual(0.5f, LiveProgress.Fraction(10, 20));
            Assert.AreEqual(1f, LiveProgress.Fraction(25, 20));
            Assert.AreEqual(1f, LiveProgress.Fraction(0, 0), "A state that may leave at once has nothing left to wait for.");
        }
    }
}
