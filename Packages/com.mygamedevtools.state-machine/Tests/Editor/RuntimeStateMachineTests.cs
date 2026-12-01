using System;
using NUnit.Framework;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>
    /// The runner's semantics, on machines assembled in code. Nothing here needs a graph, a scene or play mode.
    /// </summary>
    public class RuntimeStateMachineTests
    {
        StateMachineAssetBuilder _builder;
        RecordingContext _context;
        StateMachineAsset _asset;

        [SetUp]
        public void SetUp()
        {
            _builder = new StateMachineAssetBuilder();
            _context = new RecordingContext();
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
                UnityEngine.Object.DestroyImmediate(_asset);
        }

        int State(string name) => _builder.AddState(name, new RecordingState(name));
        int Flag(string flag) => _builder.Condition(new FlagCondition(flag));
        int Press(string press) => _builder.Condition(new PressCondition(press));

        RuntimeStateMachine<RecordingContext> Run(uint startTick = 0)
        {
            _asset = _builder.Build("Test Machine");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);
            machine.Start(startTick);
            return machine;
        }

        // ---- Starting --------------------------------------------------------------------------

        [Test]
        public void Start_EntersTheInitialState_WithOnEnterOnly()
        {
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);

            RuntimeStateMachine<RecordingContext> machine = Run();

            Assert.AreEqual(idle, machine.ActiveState);
            CollectionAssert.AreEqual(new[] { "Idle.Enter(prev -1)" }, _context.Log,
                "The initial state must not get an OnExit before its OnEnter.");
        }

        [Test]
        public void Start_PrefersAPassingEntryRule_OverTheFallback()
        {
            int idle = State("Idle");
            int dead = State("Dead");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle); // added first, still checked last
            _builder.AddRule(StateMachineAssetBuilder.Entry, dead, _builder.And(Flag("dead")));
            _context.Flags.Add("dead");

            Assert.AreEqual(dead, Run().ActiveState);
        }

        [Test]
        public void Start_FallsBack_WhenNoEntryRulePasses()
        {
            int idle = State("Idle");
            int dead = State("Dead");
            _builder.AddRule(StateMachineAssetBuilder.Entry, dead, _builder.And(Flag("dead")));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);

            Assert.AreEqual(idle, Run().ActiveState);
        }

        [Test]
        public void Start_WithNoWayIn_Throws()
        {
            int idle = State("Idle");
            _builder.AddRule(StateMachineAssetBuilder.Entry, idle, _builder.And(Flag("never")));
            _asset = _builder.Build("No Way In");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);

            Assert.Throws<InvalidOperationException>(() => machine.Start(0));
            Assert.IsFalse(machine.IsRunning);
        }

        [Test]
        public void Start_Twice_Throws()
        {
            _builder.SetFallback(StateMachineAssetBuilder.Entry, State("Idle"));
            RuntimeStateMachine<RecordingContext> machine = Run();

            Assert.Throws<InvalidOperationException>(() => machine.Start(1));
        }

        [Test]
        public void Tick_BeforeStart_Throws()
        {
            _builder.SetFallback(StateMachineAssetBuilder.Entry, State("Idle"));
            _asset = _builder.Build();
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);

            Assert.Throws<InvalidOperationException>(() => machine.Tick(0));
        }

        [Test]
        public void Constructor_RejectsAnAssetBuiltForAnotherContext()
        {
            int other = _builder.AddState("Other", new OtherContextState());
            _builder.SetFallback(StateMachineAssetBuilder.Entry, other);
            _asset = _builder.Build("Wrong Context");

            var exception = Assert.Throws<InvalidOperationException>(() => new RuntimeStateMachine<RecordingContext>(_asset, _context));
            StringAssert.Contains("'Other'", exception.Message);
            StringAssert.Contains(nameof(OtherContext), exception.Message);
        }

        // ---- One tick ---------------------------------------------------------------------------

        [Test]
        public void FirstTick_RunsTheInitialState_EvenWhenALeavingRulePasses()
        {
            int idle = State("Idle");
            int moving = State("Moving");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, moving, _builder.And(Flag("go")));
            _context.Flags.Add("go");
            RuntimeStateMachine<RecordingContext> machine = Run();

            machine.Tick(0);
            Assert.AreEqual(idle, machine.ActiveState, "A state gets one OnTick before it can be left.");

            machine.Tick(1);
            Assert.AreEqual(moving, machine.ActiveState);
        }

        [Test]
        public void Tick_FiresAtMostOneTransition()
        {
            int a = State("A");
            int b = State("B");
            int c = State("C");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, a);
            _builder.AddRule(a, b, _builder.And(Flag("go")));
            _builder.AddRule(b, c, _builder.And(Flag("go")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Flags.Add("go");

            machine.Tick(1);
            Assert.AreEqual(b, machine.ActiveState, "B's rule also passes, but only one transition fires per tick.");
            CollectionAssert.Contains(_context.Log, "B.Tick(1, +0)", "B runs before anything can take it out again.");

            machine.Tick(2);
            Assert.AreEqual(c, machine.ActiveState);
        }

        [Test]
        public void Transition_RunsTakenExitEnterThenTheNewStatesTick_InOneStep()
        {
            int idle = State("Idle");
            int attack = State("Attack");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, attack, _builder.And(Press("attack")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Log.Clear();
            _context.Press("attack", 1);

            machine.Tick(1);

            CollectionAssert.AreEqual(new[]
            {
                "attack.Taken",
                $"Idle.Exit(next {attack})",
                $"Attack.Enter(prev {idle})",
                "Attack.Tick(1, +0)",
            }, _context.Log);
            Assert.AreEqual(1u, machine.EnteredTick);
        }

        [Test]
        public void LocalSelfTransition_ReentersTheState()
        {
            int attack = State("Attack");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(attack, attack, _builder.And(Press("attack")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Log.Clear();
            _context.Press("attack", 1);

            machine.Tick(1);

            CollectionAssert.AreEqual(new[]
            {
                "attack.Taken",
                $"Attack.Exit(next {attack})",
                $"Attack.Enter(prev {attack})",
                "Attack.Tick(1, +0)",
            }, _context.Log);
        }

        // ---- Any State ------------------------------------------------------------------------------

        [Test]
        public void AnyState_IsCheckedBeforeTheActiveStatesRules()
        {
            int moving = State("Moving");
            int attack = State("Attack");
            int dead = State("Dead");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, moving);
            _builder.AddRule(moving, attack, _builder.And(Flag("attack")));
            _builder.AddRule(StateMachineAssetBuilder.AnyState, dead, _builder.And(Flag("dead")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Flags.Add("attack");
            _context.Flags.Add("dead");

            machine.Tick(1);

            Assert.AreEqual(dead, machine.ActiveState);
        }

        [Test]
        public void AnyState_DoesNotReenterTheActiveState_ByDefault()
        {
            int moving = State("Moving");
            int dead = State("Dead");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, moving);
            _builder.AddRule(StateMachineAssetBuilder.AnyState, dead, _builder.And(Flag("dead")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Flags.Add("dead");
            machine.Tick(1);
            _context.Log.Clear();

            machine.Tick(2);

            CollectionAssert.AreEqual(new[] { "Dead.Tick(2, +1)" }, _context.Log, "No hand-written 'activeState != target' guard needed.");
        }

        [Test]
        public void AnyState_CanReenterTheActiveState_WhenItsRuleAllowsIt()
        {
            int stagger = State("Stagger");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, stagger);
            _builder.AddRule(StateMachineAssetBuilder.AnyState, stagger, _builder.And(Press("hit")), canTransitionToSelf: true);
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Log.Clear();
            _context.Press("hit", 1);

            machine.Tick(1);

            CollectionAssert.Contains(_context.Log, $"Stagger.Enter(prev {stagger})");
        }

        // ---- When Done --------------------------------------------------------------------------------

        [Test]
        public void WhenDone_PassesOnceAStateThatKnowsItsLength_HasRunIt()
        {
            int attack = _builder.AddState("Attack", new TimedState(3));
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(attack, idle, _builder.And(_builder.WhenDone()));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            machine.Tick(1);
            machine.Tick(2);
            Assert.AreEqual(attack, machine.ActiveState, "Two of three ticks: not done yet.");

            machine.Tick(3);

            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void WhenDone_AsksIsDone_WhenAStateFinishesOnSomethingElse()
        {
            int dash = _builder.AddState("Dash", new FlagDoneState("arrived"));
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, dash);
            _builder.AddRule(dash, idle, _builder.And(_builder.WhenDone()));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            machine.Tick(1);
            Assert.AreEqual(dash, machine.ActiveState);

            _context.Flags.Add("arrived");
            machine.Tick(2);

            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void WhenDone_NeverPasses_ForAStateThatNeverFinishes()
        {
            int idle = State("Idle");
            int other = State("Other");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, other, _builder.And(_builder.WhenDone()));
            RuntimeStateMachine<RecordingContext> machine = Run();

            for (uint tick = 0; tick < 100; tick++)
                machine.Tick(tick);

            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void WhenDone_CombinesWithOtherConditions()
        {
            int attack = _builder.AddState("Attack", new TimedState(1));
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(attack, idle, _builder.And(_builder.WhenDone(), Flag("grounded")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            machine.Tick(1);
            machine.Tick(2);
            Assert.AreEqual(attack, machine.ActiveState, "Done, but not grounded.");

            _context.Flags.Add("grounded");
            machine.Tick(3);

            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void WhenDone_OnAnyState_AsksTheActiveState()
        {
            int attack = _builder.AddState("Attack", new TimedState(2));
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(StateMachineAssetBuilder.AnyState, idle, _builder.And(_builder.WhenDone()));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            machine.Tick(1);
            Assert.AreEqual(attack, machine.ActiveState);

            machine.Tick(2);
            Assert.AreEqual(idle, machine.ActiveState);

            for (uint tick = 3; tick < 50; tick++)
                machine.Tick(tick);
            Assert.AreEqual(idle, machine.ActiveState, "Idle never finishes, and Any State doesn't re-enter it anyway.");
        }

        // ---- Fallbacks and empty rules ----------------------------------------------------------------

        [Test]
        public void EmptyGroups_NeverPass()
        {
            int idle = State("Idle");
            int a = State("A");
            int b = State("B");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, a, _builder.And());
            _builder.AddRule(idle, b, _builder.Or());
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);

            machine.Tick(1);

            Assert.AreEqual(idle, machine.ActiveState, "An unfinished rule is not 'always'.");
        }

        [Test]
        public void Builder_GivesOnlyEntryAFallback()
        {
            int idle = State("Idle");
            int other = State("Other");

            Assert.Throws<ArgumentException>(() => _builder.SetFallback(StateMachineAssetBuilder.AnyState, idle));
            Assert.Throws<ArgumentException>(() => _builder.SetFallback(idle, other), "A state's fallback would be taken on its first tick.");
        }

        // ---- Consuming input ---------------------------------------------------------------------

        [Test]
        public void ARuleThatFails_DoesNotConsume_SoALaterRuleStillSeesThePress()
        {
            // Fixed-input rule 6: attack plus a window, then attack alone. Outside the window the first rule
            // fails on its second clause, and the press must survive for the second rule.
            int attack = State("Attack");
            int combo = State("Combo");
            int again = State("Again");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(attack, combo, _builder.And(Press("attack"), Flag("window")));
            _builder.AddRule(attack, again, _builder.And(Press("attack")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Press("attack", 1);

            machine.Tick(1);

            Assert.AreEqual(again, machine.ActiveState);
            Assert.AreEqual(1, _context.Log.FindAll(entry => entry == "attack.Taken").Count, "Consumed exactly once, by the rule that fired.");
        }

        [Test]
        public void OnTaken_InAnOrGroup_RunsOnlyOnTheConditionsThatWereTrue()
        {
            int idle = State("Idle");
            int evade = State("Evade");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, evade, _builder.Or(Press("evade"), Press("dodge")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Press("dodge", 1);

            machine.Tick(1);

            CollectionAssert.Contains(_context.Log, "dodge.Taken");
            CollectionAssert.DoesNotContain(_context.Log, "evade.Taken");
        }

        [Test]
        public void OnTaken_SeesWhichConditionsWereTrue_BeforeAnyOfThemConsumes()
        {
            // Both leaves of the Or read the same press. Consuming in the first must not hide it from the second.
            int idle = State("Idle");
            int evade = State("Evade");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, evade, _builder.Or(Press("evade"), Press("evade")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Press("evade", 1);

            machine.Tick(1);

            Assert.AreEqual(2, _context.Log.FindAll(entry => entry == "evade.Taken").Count);
        }

        [Test]
        public void EntrysFallback_ConsumesNothing()
        {
            int idle = State("Idle");
            int attack = State("Attack");
            _builder.AddRule(StateMachineAssetBuilder.Entry, attack, _builder.And(Press("attack"), Flag("never")));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _context.Press("attack", 0);

            RuntimeStateMachine<RecordingContext> machine = Run();

            Assert.AreEqual(idle, machine.ActiveState);
            Assert.IsTrue(_context.IsPressed("attack", 0));
        }

        // ---- Frames, stopping and time ----------------------------------------------------------------

        [Test]
        public void Frame_RunsTheActiveStatesOnFrame_AndNeverTransitions()
        {
            int idle = State("Idle");
            int moving = State("Moving");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, moving, _builder.And(Flag("go")));
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Flags.Add("go");
            _context.Log.Clear();

            machine.Frame(1);

            CollectionAssert.AreEqual(new[] { "Idle.Frame" }, _context.Log);
            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void Stop_ExitsTheActiveState_WithNoNextState()
        {
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            RuntimeStateMachine<RecordingContext> machine = Run();
            _context.Log.Clear();

            machine.Stop(5);

            CollectionAssert.AreEqual(new[] { "Idle.Exit(next -1)" }, _context.Log);
            Assert.IsFalse(machine.IsRunning);
            Assert.DoesNotThrow(() => machine.Stop(6), "Stopping a stopped machine does nothing.");
            Assert.DoesNotThrow(() => machine.Start(7), "A stopped machine can start again.");
        }

        [Test]
        public void TicksInState_CountsAcrossTheUintWrap()
        {
            int idle = State("Idle");
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            RuntimeStateMachine<RecordingContext> machine = Run(startTick: uint.MaxValue - 1);
            machine.Tick(uint.MaxValue - 1);
            machine.Tick(uint.MaxValue);
            machine.Tick(0);
            machine.Tick(1);

            Assert.AreEqual("Idle.Tick(1, +3)", _context.Log[_context.Log.Count - 1]);
        }

        [Test]
        public void DrivingTheMachineFromItsOwnCallback_Throws()
        {
            var reentrant = new ReentrantState();
            int state = _builder.AddState("Reentrant", reentrant);
            _builder.SetFallback(StateMachineAssetBuilder.Entry, state);
            _asset = _builder.Build("Reentrant");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);
            reentrant.Machine = machine;
            machine.Start(0);

            Assert.Throws<InvalidOperationException>(() => machine.Tick(0));
            Assert.DoesNotThrow(() => machine.Stop(1), "The guard must reset after the exception.");
        }

        [Serializable]
        sealed class ReentrantState : RuntimeState<RecordingContext>
        {
            [NonSerialized] public RuntimeStateMachine<RecordingContext> Machine;

            public override void OnTick(RecordingContext context, in StateInfo info) => Machine.Tick(info.Tick + 1);
        }
    }
}
