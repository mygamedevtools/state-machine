using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>
    /// Sub-machines on machines assembled in code: where transitions into and out of them land, the order hooks run
    /// in, and what each check sees. The shape follows a character's traversal: walking on the root canvas, a Climb
    /// sub-machine, and a Ledge sub-machine inside it.
    /// </summary>
    public class SubMachineTests
    {
        const int Root = StateMachineAssetBuilder.Root;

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

        int State(string name, int subMachine = Root) => _builder.AddState(name, new RecordingState(name), subMachine: subMachine);

        int SubMachine(string name, int parent = Root, bool hooks = true)
        {
            int subMachine = _builder.AddSubMachine(name, parent);
            if (hooks)
                _builder.SetHooks(subMachine, new RecordingState(name));
            return subMachine;
        }

        int Flag(string flag) => _builder.And(_builder.Condition(new FlagCondition(flag)));
        int Press(string press) => _builder.And(_builder.Condition(new PressCondition(press)));

        /// <summary>Passes on the tick after the state was entered: the earliest a state can be left.</summary>
        int Next() => _builder.And(_builder.TicksInState(ValueComparison.GreaterOrEqual, 1));

        void Rule(RuleSource from, RuleTarget to, int root, bool canTransitionToSelf = false) => _builder.AddRule(from, to, root, canTransitionToSelf);
        void Fallback(RuleSource from, RuleTarget to) => _builder.SetFallback(from, to);

        static RuleSource From(int state) => RuleSource.State(state);
        static RuleTarget To(int state) => RuleTarget.State(state);
        static RuleTarget Into(int subMachine) => RuleTarget.SubMachine(subMachine);

        RuntimeStateMachine<RecordingContext> Run(uint startTick = 0)
        {
            _asset = _builder.Build("Traversal");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);
            machine.Start(startTick);
            return machine;
        }

        /// <summary>Starts, runs the initial state's first tick, and forgets what was logged so far.</summary>
        RuntimeStateMachine<RecordingContext> Started()
        {
            RuntimeStateMachine<RecordingContext> machine = Run();
            machine.Tick(0);
            _context.Log.Clear();
            return machine;
        }

        void AssertLog(params string[] expected) => CollectionAssert.AreEqual(expected, _context.Log, string.Join("\n", _context.Log));

        // ---- Entering --------------------------------------------------------------------------

        [Test]
        public void Start_EntersEverySubMachineAroundTheInitialState_OutermostFirst()
        {
            _builder.SetHooks(Root, new RecordingState("Machine"));
            int climb = SubMachine("Climb");
            int ledge = SubMachine("Ledge", climb);
            int hang = State("Hang", ledge);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Fallback(RuleSource.EntryOf(ledge), To(hang));

            RuntimeStateMachine<RecordingContext> machine = Run();

            Assert.AreEqual(hang, machine.ActiveState);
            AssertLog("Machine.Enter(prev -1)", "Climb.Enter(prev -1)", "Ledge.Enter(prev -1)", "Hang.Enter(prev -1)");
        }

        [Test]
        public void ATransitionIntoABox_LandsWhereItsEntryChooses_InTheSameTick()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb");
            int grab = State("Grab", climb);
            int descend = State("Descend", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Rule(From(walk), Into(climb), Flag("climb"));
            Rule(RuleSource.EntryOf(climb), To(descend), Flag("at top"));
            Fallback(RuleSource.EntryOf(climb), To(grab));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("climb");
            _context.Flags.Add("at top");
            machine.Tick(1);

            Assert.AreEqual(descend, machine.ActiveState);
            AssertLog("Walk.Exit(next 2)", "Climb.Enter(prev 0)", "Descend.Enter(prev 0)", "Climb.Tick(1, +0)", "Descend.Tick(1, +0)");
            Assert.AreEqual(2, machine.LastTransitionCount, "Walk → Climb, then Climb's Entry → Descend.");
        }

        [Test]
        public void EnteredFrom_RoutesAnEntry_ByTheStateTheTransitionLeft()
        {
            int walk = State("Walk");
            int ledge = State("Ledge");
            int climb = SubMachine("Climb", hooks: false);
            int grab = State("Grab", climb);
            int descend = State("Descend", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Rule(From(walk), To(ledge), Flag("to ledge"));
            Rule(From(walk), Into(climb), Flag("climb"));
            Rule(From(ledge), Into(climb), Flag("climb"));
            Rule(RuleSource.EntryOf(climb), To(descend), _builder.And(_builder.EnteredFrom(ledge)));
            Fallback(RuleSource.EntryOf(climb), To(grab));

            RuntimeStateMachine<RecordingContext> fromWalk = Started();
            var ledgeContext = new RecordingContext();
            var fromLedge = new RuntimeStateMachine<RecordingContext>(_asset, ledgeContext);
            fromLedge.Start(0);
            fromLedge.Tick(0);

            _context.Flags.Add("climb");
            fromWalk.Tick(1);
            ledgeContext.Flags.Add("to ledge");
            fromLedge.Tick(1);
            ledgeContext.Flags.Add("climb");
            fromLedge.Tick(2);

            Assert.AreEqual(grab, fromWalk.ActiveState, "Entered from Walk: the fallback.");
            Assert.AreEqual(descend, fromLedge.ActiveState, "Entered from Ledge.");
        }

        [Test]
        public void EnteredFrom_OnANestedEntry_NamesTheStateLeftOutside()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int ledge = SubMachine("Ledge", climb, hooks: false);
            int pull = State("Pull", ledge);
            int edge = State("Edge", ledge);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Rule(From(walk), Into(climb), Flag("climb"));
            Rule(From(hang), Into(ledge), Flag("up"));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Rule(RuleSource.EntryOf(ledge), To(edge), _builder.And(_builder.EnteredFrom(walk)));
            Fallback(RuleSource.EntryOf(ledge), To(pull));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("climb");
            machine.Tick(1);

            Assert.AreEqual(edge, machine.ActiveState, "Walk → Climb's Entry → Ledge's Entry: the state left is still Walk.");
        }

        [Test]
        public void EnteredFrom_NeverPasses_WhenTheMachineStarts()
        {
            int idle = State("Idle");
            int moving = State("Moving");
            Rule(RuleSource.EntryOf(Root), To(moving), _builder.And(_builder.EnteredFrom(idle)));
            Fallback(RuleSource.EntryOf(Root), To(idle));

            RuntimeStateMachine<RecordingContext> machine = Run();

            Assert.AreEqual(idle, machine.ActiveState);
        }

        [Test]
        public void TheBuilder_RefusesEnteredFrom_AnywhereButAnEntry()
        {
            int walk = State("Walk");
            int run = State("Run");

            Assert.Throws<ArgumentException>(() => Rule(From(walk), To(run), _builder.And(_builder.EnteredFrom(run))));
        }

        static readonly Hash128 ClimbVia = Hash128.Compute("Walk → Climb #1");
        static readonly Hash128 PullVia = Hash128.Compute("Walk → Climb #2");
        static readonly Hash128 AnyVia = Hash128.Compute("Any State → Climb");

        [Test]
        public void EnteredVia_RoutesAnEntry_ByTheTransitionThatEnteredIt()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int grab = State("Grab", climb);
            int over = State("Over", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            _builder.AddRule(From(walk), Into(climb), Flag("climb"), transitionId: ClimbVia);
            _builder.AddRule(From(walk), Into(climb), Flag("pull"), transitionId: PullVia);
            Rule(RuleSource.EntryOf(climb), To(over), _builder.And(_builder.EnteredVia(PullVia)));
            Fallback(RuleSource.EntryOf(climb), To(grab));

            RuntimeStateMachine<RecordingContext> climbing = Started();
            var pullContext = new RecordingContext();
            var pulling = new RuntimeStateMachine<RecordingContext>(_asset, pullContext);
            pulling.Start(0);
            pulling.Tick(0);

            _context.Flags.Add("climb");
            climbing.Tick(1);
            pullContext.Flags.Add("pull");
            pulling.Tick(1);

            Assert.AreEqual(grab, climbing.ActiveState, "Entered through Walk's first transition: the fallback.");
            Assert.AreEqual(over, pulling.ActiveState, "Entered through Walk's second transition.");
        }

        [Test]
        public void EnteredVia_NamesATransitionFromAnyState()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int grab = State("Grab", climb);
            int over = State("Over", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            _builder.AddRule(From(walk), Into(climb), Flag("climb"), transitionId: ClimbVia);
            _builder.AddRule(RuleSource.AnyStateOf(Root), Into(climb), Flag("pull"), transitionId: AnyVia);
            Rule(RuleSource.EntryOf(climb), To(over), _builder.And(_builder.EnteredVia(AnyVia)));
            Fallback(RuleSource.EntryOf(climb), To(grab));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("pull");
            machine.Tick(1);

            Assert.AreEqual(over, machine.ActiveState);
        }

        [Test]
        public void EnteredVia_OnANestedEntry_NamesTheTransitionIntoItsOwnBox()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int ledge = SubMachine("Ledge", climb, hooks: false);
            int pull = State("Pull", ledge);
            int edge = State("Edge", ledge);
            Hash128 climbIntoLedge = Hash128.Compute("Climb's Entry → Ledge");
            Fallback(RuleSource.EntryOf(Root), To(walk));
            _builder.AddRule(From(walk), Into(climb), Flag("climb"), transitionId: ClimbVia);
            _builder.SetFallback(RuleSource.EntryOf(climb), Into(ledge), climbIntoLedge);
            Rule(RuleSource.EntryOf(ledge), To(pull), _builder.And(_builder.EnteredVia(ClimbVia)));
            Rule(RuleSource.EntryOf(ledge), To(edge), _builder.And(_builder.EnteredVia(climbIntoLedge)));
            Fallback(RuleSource.EntryOf(ledge), To(pull));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("climb");
            machine.Tick(1);

            Assert.AreEqual(edge, machine.ActiveState, "Ledge was entered through Climb's Entry, not Walk's transition into Climb.");
        }

        [Test]
        public void TheBuilder_RefusesEnteredVia_AnywhereButAnEntry_OrWithoutATransition()
        {
            int walk = State("Walk");
            int run = State("Run");

            Assert.Throws<ArgumentException>(() => Rule(From(walk), To(run), _builder.And(_builder.EnteredVia(ClimbVia))));
            Assert.Throws<ArgumentException>(() => _builder.EnteredVia(default));
        }

        [Test]
        public void ASubMachinesEntryConditions_SeeTheStateTheTransitionLeft_AsPrevious()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int grab = State("Grab", climb);
            int descend = State("Descend", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Rule(From(walk), Into(climb), Flag("climb"));
            Rule(RuleSource.EntryOf(climb), To(descend), _builder.And(_builder.Condition(new PreviousIs(walk))));
            Fallback(RuleSource.EntryOf(climb), To(grab));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("climb");
            machine.Tick(1);

            Assert.AreEqual(descend, machine.ActiveState);
        }

        [Serializable]
        sealed class PreviousIs : RuntimeCondition<RecordingContext>
        {
            readonly int _state;
            public PreviousIs(int state) => _state = state;
            public override bool Evaluate(RecordingContext context, in StateInfo info) => info.Previous == _state;
        }

        // ---- Checks while inside ---------------------------------------------------------------

        [Test]
        public void ABoxsConditionalEdge_FiresFromEveryStateInside()
        {
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Flag("move"));
            Rule(RuleSource.SubMachine(climb), To(fall), Flag("slip"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("move");
            machine.Tick(1);
            Assert.AreEqual(shimmy, machine.ActiveState);

            _context.Flags.Add("slip");
            machine.Tick(2);
            Assert.AreEqual(fall, machine.ActiveState, "The box's edge applies to Shimmy too, though only Hang's transition was drawn.");
        }

        [Test]
        public void TheRootAnyState_BeatsABoxsEdge()
        {
            int dead = State("Dead");
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(RuleSource.SubMachine(climb), To(fall), Flag("go"));
            Rule(RuleSource.AnyStateOf(Root), To(dead), Flag("go"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("go");
            machine.Tick(1);

            Assert.AreEqual(dead, machine.ActiveState);
        }

        [Test]
        public void ABoxsEdge_BeatsTheAnyStateInside_WhichBeatsTheStatesOwnRules()
        {
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int stagger = State("Stagger", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Flag("own"));
            Rule(RuleSource.AnyStateOf(climb), To(stagger), Flag("inner"));
            Rule(RuleSource.SubMachine(climb), To(fall), Flag("box"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("own");
            _context.Flags.Add("inner");
            _context.Flags.Add("box");
            machine.Tick(1);
            Assert.AreEqual(fall, machine.ActiveState, "The box's edge, drawn outside, is more general than anything inside.");
        }

        [Test]
        public void TheAnyStateInside_BeatsTheStatesOwnRules()
        {
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int stagger = State("Stagger", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Flag("go"));
            Rule(RuleSource.AnyStateOf(climb), To(stagger), Flag("go"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("go");
            machine.Tick(1);

            Assert.AreEqual(stagger, machine.ActiveState);
        }

        [Test]
        public void OuterSubMachines_AreCheckedBeforeInnerOnes()
        {
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int over = State("Over", climb);
            int ledge = SubMachine("Ledge", climb, hooks: false);
            int hang = State("Hang", ledge);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Fallback(RuleSource.EntryOf(ledge), To(hang));
            Rule(RuleSource.SubMachine(ledge), To(over), Flag("go"));
            Rule(RuleSource.SubMachine(climb), To(fall), Flag("go"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("go");
            machine.Tick(1);

            Assert.AreEqual(fall, machine.ActiveState);
        }

        [Test]
        public void AnAnyStateInside_DoesNothingOutside()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int stagger = State("Stagger", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(RuleSource.AnyStateOf(climb), To(stagger), Flag("hit"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("hit");
            machine.Tick(1);

            Assert.AreEqual(walk, machine.ActiveState);
        }

        [Test]
        public void MovingBetweenStatesInside_RunsNoHooks()
        {
            int climb = SubMachine("Climb");
            int hang = State("Hang", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Flag("move"));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("move");
            machine.Tick(1);

            AssertLog("Hang.Exit(next 1)", "Shimmy.Enter(prev 0)", "Climb.Tick(1, +1)", "Shimmy.Tick(1, +0)");
        }

        // ---- Leaving ---------------------------------------------------------------------------

        [Test]
        public void ExitedVia_RoutesEachExit()
        {
            int walk = State("Walk");
            int fall = State("Fall");
            int climb = SubMachine("Climb");
            int hang = State("Hang", climb);
            int over = State("Over", climb);
            int top = _builder.AddExit(climb, "Top");
            int drop = _builder.AddExit(climb, "Drop");
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), RuleTarget.Exit(drop), Flag("down"));
            Rule(From(hang), To(over), Flag("up"));
            Rule(From(over), RuleTarget.Exit(top), Next());
            Rule(RuleSource.SubMachine(climb), To(fall), _builder.And(_builder.ExitedVia(drop)));
            Rule(RuleSource.SubMachine(climb), To(walk), _builder.And(_builder.ExitedVia(top)));

            RuntimeStateMachine<RecordingContext> machine = Started();
            _context.Flags.Add("down");
            machine.Tick(1);
            Assert.AreEqual(fall, machine.ActiveState);
            AssertLog("Hang.Exit(next 1)", "Climb.Exit(next 1)", "Fall.Enter(prev 2)", "Fall.Tick(1, +0)");

            UnityEngine.Object.DestroyImmediate(_asset);
            machine = Started();
            _context.Flags.Clear();
            _context.Flags.Add("up");
            machine.Tick(1);
            machine.Tick(2);
            Assert.AreEqual(walk, machine.ActiveState, "Top's route leads to Walk.");
        }

        [Test]
        public void AnExitRoute_IsNotCheckedWhileTheSubMachineRuns()
        {
            int walk = State("Walk");
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int drop = _builder.AddExit(climb, "Drop");
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), RuleTarget.Exit(drop), Flag("down"));
            Rule(RuleSource.SubMachine(climb), To(fall), _builder.And(_builder.ExitedVia(drop), _builder.Condition(new FlagCondition("tired"))));
            Rule(RuleSource.SubMachine(climb), To(walk), _builder.And(_builder.ExitedVia(drop)));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("tired");
            machine.Tick(1);

            Assert.AreEqual(hang, machine.ActiveState, "A rule with Exited Via waits for its exit, even when its other conditions pass.");
        }

        [Test]
        public void AnExitsPlainRoute_IsCheckedLast_WhereverItWasDrawn()
        {
            int walk = State("Walk");
            int swim = State("Swim");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int drop = _builder.AddExit(climb, "Drop");
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), RuleTarget.Exit(drop), Flag("down"));
            Rule(RuleSource.SubMachine(climb), To(walk), _builder.And(_builder.ExitedVia(drop))); // drawn first
            Rule(RuleSource.SubMachine(climb), To(swim), _builder.And(_builder.ExitedVia(drop), _builder.Condition(new FlagCondition("water"))));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("down");
            _context.Flags.Add("water");
            machine.Tick(1);

            Assert.AreEqual(swim, machine.ActiveState, "The route that tests more comes first; Exited Via alone is the default.");
        }

        [Test]
        public void LeavingNestedSubMachines_RunsTheirHooksInnermostFirst()
        {
            int fall = State("Fall");
            int climb = SubMachine("Climb");
            int ledge = SubMachine("Ledge", climb);
            int hang = State("Hang", ledge);
            int drop = _builder.AddExit(climb, "Drop");
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Fallback(RuleSource.EntryOf(ledge), To(hang));
            Rule(RuleSource.SubMachine(ledge), RuleTarget.Exit(drop), Flag("down")); // Ledge's edge, drawn in Climb, to Climb's exit
            Rule(RuleSource.SubMachine(climb), To(fall), _builder.And(_builder.ExitedVia(drop)));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("down");
            machine.Tick(1);

            Assert.AreEqual(fall, machine.ActiveState);
            AssertLog("Hang.Exit(next 0)", "Ledge.Exit(next 0)", "Climb.Exit(next 0)", "Fall.Enter(prev 1)", "Fall.Tick(1, +0)");
            Assert.AreEqual(2, machine.LastTransitionCount, "Ledge → Exit 'Drop', then Climb → Fall.");
        }

        [Test]
        public void MovingBetweenSiblingSubMachines_LeavesOneAndEntersTheOther()
        {
            int ground = SubMachine("Ground");
            int climb = SubMachine("Climb");
            int approach = State("Approach", ground);
            int grab = State("Grab", climb);
            int toClimb = _builder.AddExit(ground, "Exit");
            Fallback(RuleSource.EntryOf(Root), Into(ground));
            Fallback(RuleSource.EntryOf(ground), To(approach));
            Fallback(RuleSource.EntryOf(climb), To(grab));
            Rule(From(approach), RuleTarget.Exit(toClimb), Flag("reached"));
            Rule(RuleSource.SubMachine(ground), Into(climb), _builder.And(_builder.ExitedVia(toClimb)));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Flags.Add("reached");
            machine.Tick(1);

            Assert.AreEqual(grab, machine.ActiveState);
            AssertLog("Approach.Exit(next 1)", "Ground.Exit(next 1)", "Climb.Enter(prev 0)", "Grab.Enter(prev 0)", "Climb.Tick(1, +0)", "Grab.Tick(1, +0)");
            Assert.AreEqual(3, machine.LastTransitionCount);
        }

        [Test]
        public void ABoxsEdgeBackIntoItself_RestartsTheSubMachine()
        {
            int climb = SubMachine("Climb");
            int hang = State("Hang", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Flag("move"));
            Rule(RuleSource.SubMachine(climb), Into(climb), Press("regrab"));
            RuntimeStateMachine<RecordingContext> machine = Started();
            _context.Flags.Add("move");
            machine.Tick(1);
            _context.Flags.Clear();
            _context.Log.Clear();

            _context.Press("regrab", 2);
            machine.Tick(2);

            Assert.AreEqual(hang, machine.ActiveState);
            AssertLog("regrab.Taken", "Shimmy.Exit(next 0)", "Climb.Exit(next 0)", "Climb.Enter(prev 1)", "Hang.Enter(prev 1)", "Climb.Tick(2, +0)", "Hang.Tick(2, +0)");
        }

        [Test]
        public void Stop_LeavesEverySubMachine_InnermostFirst()
        {
            _builder.SetHooks(Root, new RecordingState("Machine"));
            int climb = SubMachine("Climb");
            int hang = State("Hang", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            RuntimeStateMachine<RecordingContext> machine = Started();

            machine.Stop(5);

            AssertLog("Hang.Exit(next -1)", "Climb.Exit(next -1)", "Machine.Exit(next -1)");
        }

        // ---- Hooks and time --------------------------------------------------------------------

        [Test]
        public void Hooks_TickAndFrame_OutermostFirst_BeforeTheState()
        {
            _builder.SetHooks(Root, new RecordingState("Machine"));
            int climb = SubMachine("Climb");
            int ledge = SubMachine("Ledge", climb);
            int hang = State("Hang", ledge);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Fallback(RuleSource.EntryOf(ledge), To(hang));
            RuntimeStateMachine<RecordingContext> machine = Started();

            machine.Tick(1);
            machine.Frame(1);

            AssertLog("Machine.Tick(1, +1)", "Climb.Tick(1, +1)", "Ledge.Tick(1, +1)", "Hang.Tick(1, +1)",
                "Machine.Frame", "Climb.Frame", "Ledge.Frame", "Hang.Frame");
        }

        [Test]
        public void TicksInSubMachine_CountsFromEnteringTheSubMachine_NotTheState()
        {
            int fall = State("Fall");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int shimmy = State("Shimmy", climb);
            Fallback(RuleSource.EntryOf(Root), Into(climb));
            Fallback(RuleSource.EntryOf(climb), To(hang));
            Rule(From(hang), To(shimmy), Next());
            Rule(From(shimmy), To(hang), Next());
            Rule(RuleSource.SubMachine(climb), To(fall), _builder.And(_builder.TicksInSubMachine(ValueComparison.GreaterOrEqual, 5, climb)));
            RuntimeStateMachine<RecordingContext> machine = Run();

            uint tick = 0;
            while (machine.ActiveState != fall && tick < 20)
                machine.Tick(tick++);

            Assert.AreEqual(6u, tick, "Five ticks in Climb, though no state inside it lasted more than one; the sixth leaves.");
        }

        [Test]
        public void OnTaken_RunsForEveryRuleInTheChain_OnlyOnceTheChainIsResolved()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int grab = State("Grab", climb);
            int descend = State("Descend", climb);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Rule(From(walk), Into(climb), Press("climb"));
            Rule(RuleSource.EntryOf(climb), To(grab), Press("climb")); // tests the same press again
            Fallback(RuleSource.EntryOf(climb), To(descend));
            RuntimeStateMachine<RecordingContext> machine = Started();

            _context.Press("climb", 1);
            machine.Tick(1);

            Assert.AreEqual(grab, machine.ActiveState, "Consuming the press as Walk → Climb fired would have sent Entry to its fallback.");
            Assert.AreEqual(2, _context.Log.FindAll(line => line == "climb.Taken").Count);
        }

        // ---- Reading where the machine is ------------------------------------------------------

        [Test]
        public void TheAsset_NamesStatesByTheirPath_AndKnowsWhatContainsWhat()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int ledge = SubMachine("Ledge", climb, hooks: false);
            int hang = State("Hang", ledge);
            Fallback(RuleSource.EntryOf(Root), To(walk));
            Fallback(RuleSource.EntryOf(climb), Into(ledge));
            Fallback(RuleSource.EntryOf(ledge), To(hang));
            _asset = _builder.Build("Paths");

            Assert.AreEqual("Climb › Ledge › Hang", _asset.GetStatePath(hang));
            Assert.AreEqual("Walk", _asset.GetStatePath(walk));
            Assert.AreEqual(climb, _asset.IndexOfSubMachine("Climb"));
            Assert.IsTrue(_asset.IsInSubMachine(hang, climb));
            Assert.IsTrue(_asset.IsInSubMachine(hang, ledge));
            Assert.IsTrue(_asset.IsInSubMachine(hang, Root));
            Assert.IsFalse(_asset.IsInSubMachine(walk, climb));
        }

        [Test]
        public void Ticking_AcrossSubMachines_AllocatesNothing()
        {
            _asset = BuildSilent();
            var machine = new RuntimeStateMachine<SilentContext>(_asset, new SilentContext());
            machine.Start(0);
            uint tick = 0;
            for (int i = 0; i < 20; i++)
                machine.Tick(tick++); // warm up: every path taken once

            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++)
                    machine.Tick(tick++);
            }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>Walk into Climb's Ledge, out to Over, out through Climb's exit and back: every kind of crossing, with states that log nothing.</summary>
        static StateMachineAsset BuildSilent()
        {
            var b = new StateMachineAssetBuilder();
            int walk = b.AddState("Walk", new SilentState());
            int climb = b.AddSubMachine("Climb");
            b.SetHooks(climb, new SilentState());
            int ledge = b.AddSubMachine("Ledge", climb);
            b.SetHooks(ledge, new SilentState());
            int hang = b.AddState("Hang", new SilentState(), subMachine: ledge);
            int over = b.AddState("Over", new SilentState(), subMachine: climb);
            int top = b.AddExit(climb, "Top");
            b.SetFallback(RuleSource.EntryOf(Root), RuleTarget.State(walk));
            b.AddRule(RuleSource.State(walk), RuleTarget.SubMachine(climb), b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 1)));
            b.SetFallback(RuleSource.EntryOf(climb), RuleTarget.SubMachine(ledge));
            b.SetFallback(RuleSource.EntryOf(ledge), RuleTarget.State(hang));
            b.AddRule(RuleSource.SubMachine(ledge), RuleTarget.State(over), b.And(b.TicksInSubMachine(ValueComparison.GreaterOrEqual, 1, ledge)));
            b.AddRule(RuleSource.State(over), RuleTarget.Exit(top), b.And(b.TicksInState(ValueComparison.GreaterOrEqual, 1)));
            b.AddRule(RuleSource.SubMachine(climb), RuleTarget.State(walk), b.And(b.ExitedVia(top)));
            return b.Build("Silent");
        }

        public sealed class SilentContext { }

        [Serializable]
        sealed class SilentState : RuntimeState<SilentContext> { }

        // ---- What the builder refuses ----------------------------------------------------------

        [Test]
        public void TheBuilder_RefusesRulesThatCrossCanvases()
        {
            int walk = State("Walk");
            int climb = SubMachine("Climb", hooks: false);
            int hang = State("Hang", climb);
            int shimmy = State("Shimmy", climb);
            int drop = _builder.AddExit(climb, "Drop");

            Assert.Throws<ArgumentException>(() => Rule(From(walk), To(hang), Flag("x")), "Walk can't see inside Climb.");
            Assert.Throws<ArgumentException>(() => Rule(From(walk), RuleTarget.Exit(drop), Flag("x")), "Walk isn't inside Climb.");
            Assert.Throws<ArgumentException>(() => Fallback(RuleSource.EntryOf(climb), RuleTarget.Exit(drop)), "Entry can't leave at once.");
            Assert.Throws<ArgumentException>(() => Rule(From(hang), To(shimmy), _builder.And(_builder.ExitedVia(drop))), "Exited Via belongs on a box's rule.");
            Assert.Throws<ArgumentException>(() => _builder.AddExit(Root, "Out"));
            Assert.Throws<ArgumentException>(() => Rule(RuleSource.EntryOf(climb), To(hang), _builder.And(_builder.WhenDone())), "Nothing inside has run yet.");
            Assert.Throws<ArgumentException>(() => Fallback(From(hang), To(shimmy)), "Only Entry has a fallback.");
            Assert.Throws<ArgumentException>(() => Fallback(RuleSource.SubMachine(climb), To(walk)), "A box routes its exits with Exited Via.");
            Assert.Throws<ArgumentException>(() => Rule(RuleSource.SubMachine(climb), To(walk), _builder.And(_builder.WhenDone())), "When Done on a box would fire when any state inside finishes.");
        }
    }
}
