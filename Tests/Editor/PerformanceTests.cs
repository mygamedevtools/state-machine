using System;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Debug = UnityEngine.Debug;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>
    /// D6's acceptance check: a thousand characters, each evaluating a realistic number of conditions per tick, with
    /// states that do no work of their own, so what's measured is the machines' own cost.
    /// </summary>
    [Category("Performance")]
    public class PerformanceTests
    {
        const int Characters = 1000;
        const int MeasuredTicks = 500;

        // Generous on purpose: this guards against regressions of an order of magnitude, not against a slow machine.
        const double CeilingMillisecondsPerTick = 5.0;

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

        [Test]
        public void AThousandCharacters_TickWithinBudget_AndAllocateNothing() => Measure(BuildCharacterLikeMachine(nested: false), "flat");

        /// <summary>
        /// The same machine with every state two sub-machines deep, each with hooks, and the Any State interrupts on the
        /// Any State inside: what nesting itself costs per tick.
        /// </summary>
        [Test]
        public void AThousandCharacters_TwoSubMachinesDeep_TickWithinBudget_AndAllocateNothing() => Measure(BuildCharacterLikeMachine(nested: true), "two sub-machines deep");

        void Measure(StateMachineAsset asset, string shape)
        {
            _asset = asset;
            var random = new Random(1234);
            for (int i = 0; i < Characters; i++)
            {
                var context = new PerfContext { Seed = random.Next(1, 997), Health = random.Next(1, 100) };
                var machine = new RuntimeStateMachine<PerfContext>(_asset, context);
                machine.Start(0);
                StateMachineDriver.Register(machine);
            }

            uint tick = 0;
            for (int i = 0; i < 50; i++)
                StateMachineDriver.TickAll(tick++); // warm up

            Assert.That(() =>
            {
                for (int i = 0; i < 50; i++)
                    StateMachineDriver.TickAll(tick++);
            }, Is.Not.AllocatingGCMemory());

            PerfCondition.Evaluations = 0;
            var stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < MeasuredTicks; i++)
                StateMachineDriver.TickAll(tick++);
            stopwatch.Stop();

            double perTick = stopwatch.Elapsed.TotalMilliseconds / MeasuredTicks;
            Debug.Log($"[StateMachine] {Characters} characters, {shape}: {perTick:F3} ms per tick, {perTick * 1000.0 / Characters:F2} µs per character " +
                      $"({PerfCondition.Evaluations / (double)MeasuredTicks / Characters:F1} condition checks per character per tick).");
            Assert.Less(perTick, CeilingMillisecondsPerTick);
        }

        /// <summary>
        /// Six states shaped like a character's: two Any State interrupts, three to five conditional rules per state
        /// with two to three conditions each, and fallbacks, so each tick checks roughly five to ten conditions.
        /// </summary>
        static StateMachineAsset BuildCharacterLikeMachine(bool nested)
        {
            var b = new StateMachineAssetBuilder();
            int inner = StateMachineAssetBuilder.Root;
            int outer = StateMachineAssetBuilder.Root;
            if (nested)
            {
                outer = b.AddSubMachine("Body");
                b.SetHooks(outer, new PerfState());
                inner = b.AddSubMachine("Character", outer);
                b.SetHooks(inner, new PerfState());
            }

            int idle = b.AddState("Idle", new PerfState(), subMachine: inner);
            int moving = b.AddState("Moving", new PerfState(), subMachine: inner);
            int attacking = b.AddState("Attacking", new PerfState(), subMachine: inner);
            int evading = b.AddState("Evading", new PerfState(), subMachine: inner);
            int stagger = b.AddState("Stagger", new PerfState(), subMachine: inner);
            int dead = b.AddState("Dead", new PerfState(), subMachine: inner);

            int C(int period, int phase) => b.Condition(new PerfCondition { Period = period, Phase = phase });

            if (nested)
            {
                b.SetFallback(RuleSource.EntryOf(StateMachineAssetBuilder.Root), RuleTarget.SubMachine(outer));
                b.SetFallback(RuleSource.EntryOf(outer), RuleTarget.SubMachine(inner));
                b.SetFallback(RuleSource.EntryOf(inner), RuleTarget.State(idle));
            }
            else
            {
                b.SetFallback(StateMachineAssetBuilder.Entry, idle);
            }

            // Nested, the interrupts sit on the Any State inside Character, the canvas their targets are on.
            b.AddRule(RuleSource.AnyStateOf(inner), RuleTarget.State(dead), b.And(b.Condition(new DeadCondition())));
            b.AddRule(RuleSource.AnyStateOf(inner), RuleTarget.State(stagger), b.And(C(97, 3), C(2, 1)), canTransitionToSelf: true);

            b.AddRule(idle, attacking, b.And(C(7, 0), C(3, 1)));
            b.AddRule(idle, evading, b.And(C(11, 2), C(5, 0), C(2, 0)));
            b.AddRule(idle, moving, b.Or(C(3, 0), C(4, 1)));

            b.AddRule(moving, attacking, b.And(C(7, 1), C(3, 2)));
            b.AddRule(moving, evading, b.And(C(13, 4), C(2, 1)));
            b.AddRule(moving, idle, b.And(C(5, 2), C(3, 0)));
            b.AddRule(moving, moving, b.And(C(17, 0), C(19, 1), C(2, 0)));

            b.AddRule(attacking, attacking, b.And(C(9, 3), C(4, 0)));
            b.AddRule(attacking, evading, b.And(C(11, 5), C(3, 1)));
            b.AddRule(attacking, idle, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 20)));

            b.AddRule(evading, attacking, b.And(C(8, 1), C(5, 3)));
            b.AddRule(evading, moving, b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 12)));

            b.AddRule(stagger, idle, b.And(C(6, 0), C(2, 1)));
            b.AddRule(stagger, moving, b.Or(C(7, 2), C(9, 4)));

            return b.Build("Performance");
        }

        sealed class PerfContext
        {
            public int Seed;
            public int Health;
        }

        [Serializable]
        sealed class PerfState : RuntimeState<PerfContext> { }

        /// <summary>True on a deterministic, per-character pattern of ticks, reading the context like a real check would.</summary>
        [Serializable]
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // a test-only counter, reset by the test
        sealed class PerfCondition : RuntimeCondition<PerfContext>
        {
            public static long Evaluations;

            public int Period;
            public int Phase;

            public override bool Evaluate(PerfContext context, in StateInfo info)
            {
                Evaluations++;
                return (info.Tick + (uint)context.Seed) % (uint)Period == (uint)Phase;
            }
        }

        [Serializable]
        sealed class DeadCondition : RuntimeCondition<PerfContext>
        {
            public override bool Evaluate(PerfContext context, in StateInfo info)
            {
                PerfCondition.Evaluations++;
                return context.Health <= 0;
            }
        }
    }
}
