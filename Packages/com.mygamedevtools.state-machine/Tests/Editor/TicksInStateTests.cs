using NUnit.Framework;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The built-in Ticks In State condition, at runtime.</summary>
    public class TicksInStateTests
    {
        StateMachineAsset _asset;

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
                UnityEngine.Object.DestroyImmediate(_asset);
        }

        [Test]
        public void ExitTime_LeavesAfterExactlyThatManyTicks()
        {
            var b = new StateMachineAssetBuilder();
            int attack = b.AddState("Attack", new RecordingState("Attack"));
            int idle = b.AddState("Idle", new RecordingState("Idle"));
            b.SetFallback(StateMachineAssetBuilder.Entry, attack);
            b.AddRule(attack, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 3)));
            _asset = b.Build("Exit Time");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, new RecordingContext());

            machine.Start(10);
            for (uint tick = 10; tick <= 12; tick++)
            {
                machine.Tick(tick);
                Assert.AreEqual(attack, machine.ActiveState, $"Still attacking at tick {tick}.");
            }

            machine.Tick(13);
            Assert.AreEqual(idle, machine.ActiveState, "Left on the third tick after the one it was entered on.");
        }

        [Test]
        public void AComboWindow_OnlyAcceptsPressesInsideIt()
        {
            var b = new StateMachineAssetBuilder();
            int combo1 = b.AddState("Combo1", new RecordingState("Combo1"));
            int combo2 = b.AddState("Combo2", new RecordingState("Combo2"));
            b.SetFallback(StateMachineAssetBuilder.Entry, combo1);
            b.AddRule(combo1, combo2, b.And(
                b.Condition(new PressCondition("attack")),
                b.TicksInState(ValueComparison.GreaterOrEqual, 2),
                b.TicksInState(ValueComparison.Less, 4)));
            _asset = b.Build("Combo Window");
            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, context);
            machine.Start(0);
            machine.Tick(0);

            context.Press("attack", 1);
            machine.Tick(1);
            Assert.AreEqual(combo1, machine.ActiveState, "Too early: tick 1 is before the window opens.");
            Assert.IsTrue(context.IsPressed("attack", 1), "A press outside the window isn't consumed.");

            context.Press("attack", 3);
            machine.Tick(2);
            machine.Tick(3);
            Assert.AreEqual(combo2, machine.ActiveState);
        }
    }
}
