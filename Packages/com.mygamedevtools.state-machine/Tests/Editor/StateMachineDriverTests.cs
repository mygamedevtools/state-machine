using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The driver's registry, driven by hand. Installing into the player loop is covered by the play mode tests.</summary>
    public class StateMachineDriverTests
    {
        StateMachineAsset _asset;

        [SetUp]
        public void SetUp() => StateMachineDriver.ResetState();

        [TearDown]
        public void TearDown()
        {
            StateMachineDriver.ResetState();
            if (_asset != null)
                UnityEngine.Object.DestroyImmediate(_asset);
        }

        RuntimeStateMachine<RecordingContext> StartedMachine(RecordingContext context, RuntimeState<RecordingContext> state = null)
        {
            if (_asset == null)
            {
                var builder = new StateMachineAssetBuilder();
                int idle = builder.AddState("Idle", state ?? new RecordingState("Idle"));
                builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
                _asset = builder.Build("Driver Test");
            }

            var machine = new RuntimeStateMachine<RecordingContext>(_asset, context);
            machine.Start(0);
            return machine;
        }

        [Test]
        public void TickAll_TicksEachRegisteredMachineOnce()
        {
            var a = new RecordingContext();
            var b = new RecordingContext();
            StateMachineDriver.Register(StartedMachine(a));
            StateMachineDriver.Register(StartedMachine(b));

            StateMachineDriver.TickAll(7);

            CollectionAssert.AreEqual(new[] { "Idle.Enter(prev -1)", "Idle.Tick(7, +7)" }, a.Log);
            CollectionAssert.AreEqual(new[] { "Idle.Enter(prev -1)", "Idle.Tick(7, +7)" }, b.Log);
        }

        [Test]
        public void Register_Twice_TicksOnce()
        {
            var context = new RecordingContext();
            RuntimeStateMachine<RecordingContext> machine = StartedMachine(context);
            StateMachineDriver.Register(machine);
            StateMachineDriver.Register(machine);

            StateMachineDriver.TickAll(1);

            Assert.AreEqual(1, StateMachineDriver.Count);
            Assert.AreEqual(1, context.Log.FindAll(entry => entry.StartsWith("Idle.Tick")).Count);
            Assert.IsTrue(machine.IsRegistered);
        }

        [Test]
        public void StoppedMachines_AreSkipped()
        {
            var context = new RecordingContext();
            RuntimeStateMachine<RecordingContext> machine = StartedMachine(context);
            StateMachineDriver.Register(machine);
            machine.Stop(0);
            context.Log.Clear();

            StateMachineDriver.TickAll(1);
            StateMachineDriver.FrameAll();

            CollectionAssert.IsEmpty(context.Log);
        }

        [Test]
        public void Unregister_SwapsTheLastMachineIntoTheHole()
        {
            var contexts = new[] { new RecordingContext(), new RecordingContext(), new RecordingContext() };
            var machines = Array.ConvertAll(contexts, context => StartedMachine(context));
            foreach (RuntimeStateMachine<RecordingContext> machine in machines)
                StateMachineDriver.Register(machine);

            StateMachineDriver.Unregister(machines[0]);
            StateMachineDriver.Unregister(machines[0]); // a second time is harmless
            StateMachineDriver.TickAll(1);

            Assert.AreEqual(2, StateMachineDriver.Count);
            Assert.IsFalse(machines[0].IsRegistered);
            Assert.IsFalse(contexts[0].Log.Exists(entry => entry.StartsWith("Idle.Tick")));
            Assert.IsTrue(contexts[1].Log.Exists(entry => entry.StartsWith("Idle.Tick")));
            Assert.IsTrue(contexts[2].Log.Exists(entry => entry.StartsWith("Idle.Tick")));
        }

        [Test]
        public void Unregister_FromInsideATick_IsSafe_AndSkipsMachinesNotReachedYet()
        {
            var first = new RecordingContext();
            var second = new RecordingContext();
            var unregistering = new UnregisteringState();
            var builder = new StateMachineAssetBuilder();
            builder.SetFallback(StateMachineAssetBuilder.Entry, builder.AddState("Unregistering", unregistering));
            StateMachineAsset unregisteringAsset = builder.Build("Unregistering");
            try
            {
                var killer = new RuntimeStateMachine<RecordingContext>(unregisteringAsset, first);
                killer.Start(0);
                RuntimeStateMachine<RecordingContext> victim = StartedMachine(second);
                unregistering.Targets = new Action[] { () => StateMachineDriver.Unregister(victim), () => StateMachineDriver.Unregister(killer) };
                StateMachineDriver.Register(killer);
                StateMachineDriver.Register(victim);

                StateMachineDriver.TickAll(1);

                Assert.AreEqual(0, StateMachineDriver.Count, "Both holes are compacted after the pass.");
                Assert.IsFalse(second.Log.Exists(entry => entry.StartsWith("Idle.Tick")), "Unregistered before the pass reached it.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(unregisteringAsset);
            }
        }

        [Test]
        public void Register_FromInsideATick_StartsOnTheNextStep()
        {
            var late = new RecordingContext();
            RuntimeStateMachine<RecordingContext> lateMachine = StartedMachine(late);
            var registering = new UnregisteringState { Targets = new Action[] { () => StateMachineDriver.Register(lateMachine) } };
            var builder = new StateMachineAssetBuilder();
            builder.SetFallback(StateMachineAssetBuilder.Entry, builder.AddState("Registering", registering));
            StateMachineAsset registeringAsset = builder.Build("Registering");
            try
            {
                var host = new RuntimeStateMachine<RecordingContext>(registeringAsset, new RecordingContext());
                host.Start(0);
                StateMachineDriver.Register(host);

                StateMachineDriver.TickAll(1);
                Assert.IsFalse(late.Log.Exists(entry => entry.StartsWith("Idle.Tick")));

                StateMachineDriver.TickAll(2);
                Assert.IsTrue(late.Log.Exists(entry => entry == "Idle.Tick(2, +2)"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(registeringAsset);
            }
        }

        [Test]
        public void AThrowingMachine_DoesNotStopTheOthers()
        {
            var builder = new StateMachineAssetBuilder();
            builder.SetFallback(StateMachineAssetBuilder.Entry, builder.AddState("Throwing", new ThrowingState()));
            StateMachineAsset throwingAsset = builder.Build("Throwing");
            try
            {
                var throwing = new RuntimeStateMachine<RecordingContext>(throwingAsset, new RecordingContext());
                throwing.Start(0);
                var healthy = new RecordingContext();
                StateMachineDriver.Register(throwing);
                StateMachineDriver.Register(StartedMachine(healthy));
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken state");

                StateMachineDriver.TickAll(1);

                Assert.IsTrue(healthy.Log.Exists(entry => entry.StartsWith("Idle.Tick")));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(throwingAsset);
            }
        }

        [Test]
        public void FrameAll_IsStampedWithTheLastSimulatedStep()
        {
            var context = new RecordingContext();
            var frameState = new FrameStampState();
            StateMachineDriver.Register(StartedMachine(context, frameState));

            StateMachineDriver.TickAll(41);
            StateMachineDriver.FrameAll();

            Assert.AreEqual(41u, frameState.LastFrameTick);
        }

        [Test]
        public void Clock_DefaultsToCounting_AndCanBeReplaced()
        {
            Assert.IsInstanceOf<CountingClock>(StateMachineDriver.Clock);
            Assert.IsFalse(StateMachineDriver.HasCustomClock);

            var custom = new FixedClock { Tick = 99 };
            StateMachineDriver.Clock = custom;

            Assert.AreSame(custom, StateMachineDriver.Clock);
            Assert.IsTrue(StateMachineDriver.HasCustomClock);

            StateMachineDriver.ResetState();
            Assert.IsFalse(StateMachineDriver.HasCustomClock, "Entering play mode forgets a previous session's clock.");
        }

        [Test]
        public void TickingAndFraming_AllocateNothing()
        {
            var builder = new StateMachineAssetBuilder();
            int a = builder.AddState("A", new CountingState());
            int b = builder.AddState("B", new CountingState());
            builder.SetFallback(StateMachineAssetBuilder.Entry, a);
            builder.AddRule(a, b, builder.And(builder.Condition(new EvenTickCondition()), builder.Or(builder.Condition(new EvenTickCondition()))));
            builder.AddRule(b, a, builder.And(builder.Condition(new OddTickCondition())));
            builder.AddRule(StateMachineAssetBuilder.AnyState, a, builder.And(builder.Condition(new NeverCondition())));
            _asset = builder.Build("Allocation Test");
            for (int i = 0; i < 100; i++)
            {
                var machine = new RuntimeStateMachine<RecordingContext>(_asset, new RecordingContext());
                machine.Start(0);
                StateMachineDriver.Register(machine);
            }

            uint tick = 0;
            StateMachineDriver.TickAll(tick++); // warm up
            StateMachineDriver.FrameAll();

            Assert.That(() =>
            {
                for (int i = 0; i < 50; i++)
                {
                    StateMachineDriver.TickAll(tick++);
                    StateMachineDriver.FrameAll();
                }
            }, Is.Not.AllocatingGCMemory());
        }

        sealed class FixedClock : IStateMachineClock
        {
            public uint Tick { get; set; }
        }

        [Serializable]
        sealed class UnregisteringState : RuntimeState<RecordingContext>
        {
            [NonSerialized] public Action[] Targets;

            public override void OnTick(RecordingContext context, in StateInfo info)
            {
                foreach (Action target in Targets)
                    target();
            }
        }

        [Serializable]
        sealed class ThrowingState : RuntimeState<RecordingContext>
        {
            public override void OnTick(RecordingContext context, in StateInfo info) => throw new InvalidOperationException("broken state");
        }

        [Serializable]
        sealed class FrameStampState : RuntimeState<RecordingContext>
        {
            public uint LastFrameTick;

            public override void OnFrame(RecordingContext context, in StateInfo info) => LastFrameTick = info.Tick;
        }

        [Serializable]
        sealed class CountingState : RuntimeState<RecordingContext>
        {
            public int Ticks;

            public override void OnTick(RecordingContext context, in StateInfo info) => Ticks++;
            public override void OnFrame(RecordingContext context, in StateInfo info) => Ticks--;
        }

        [Serializable]
        sealed class EvenTickCondition : RuntimeCondition<RecordingContext>
        {
            public override bool Evaluate(RecordingContext context, in StateInfo info) => info.Tick % 2 == 0;
        }

        [Serializable]
        sealed class OddTickCondition : RuntimeCondition<RecordingContext>
        {
            public override bool Evaluate(RecordingContext context, in StateInfo info) => info.Tick % 2 == 1;
        }

        [Serializable]
        sealed class NeverCondition : RuntimeCondition<RecordingContext>
        {
            public override bool Evaluate(RecordingContext context, in StateInfo info) => false;
        }
    }
}
