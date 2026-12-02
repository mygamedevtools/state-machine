using System.Collections.Generic;
using System.Linq;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using GraphStateMachine = Unity.GraphToolkit.Editor.StateMachine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Graphs with local sub-machines, built from code, compiled and imported, then run.</summary>
    public class SubMachineImporterTests
    {
        const string Folder = "Assets/__SubMachineImporterTests";

        TestGraph _graph;
        string _path;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Folder.Substring("Assets/".Length));

            _path = $"{Folder}/{TestContext.CurrentContext.Test.MethodName}.{TestGraph.Extension}";
            _graph = StateMachineDatabase.CreateStateMachine<TestGraph>(_path);
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(Folder);

        static T Add<T>(GraphStateMachine machine, T state) where T : State
        {
            machine.UndoBeginRecordStateMachine("Add state");
            machine.AddState(state);
            machine.UndoEndRecordStateMachine();
            return state;
        }

        static NamedState Named(GraphStateMachine machine, string logName)
        {
            NamedState state = Add(machine, new NamedState());
            Assert.IsTrue(state.GetOptionByName(NamedState.NameOption).TrySetValue(logName));
            return state;
        }

        /// <summary>An Exit, named by the title Graph Toolkit gives it: "Exit", then "Exit (1)".</summary>
        static Exit AddExit(GraphStateMachine machine) => Add(machine, new Exit());

        static IState Box(GraphStateMachine machine, string name)
        {
            machine.UndoBeginRecordStateMachine("Add sub-machine");
            IState box = TestSubMachines.Add(machine, name);
            machine.UndoEndRecordStateMachine();
            return box;
        }

        static ITransition Connect(GraphStateMachine machine, IState from, IState to, params ICondition[] conditions)
        {
            machine.UndoBeginRecordStateMachine("Connect");
            ITransition transition = machine.Connect(from, to);
            var root = (IGroupCondition)transition.GetRule(transition.RuleCount - 1).RootCondition;
            foreach (ICondition condition in conditions)
                root.Add(condition);
            machine.UndoEndRecordStateMachine();
            return transition;
        }

        /// <summary>A state's index by the name its runtime state logs under: titles are Graph Toolkit's, not the test's.</summary>
        static int IndexOf(StateMachineAsset asset, string logName)
        {
            for (int i = 0; i < asset.StateCount; i++)
                if (asset.GetState(i) is RecordingState state && state.Name == logName)
                    return i;
            return StateInfo.None;
        }

        static string LogName(StateMachineAsset asset, int state) => ((RecordingState)asset.GetState(state)).Name;

        static ICondition Flag(string flag) => new FlagConditionNode { Value = flag };
        static ICondition Always() => new AlwaysCondition();
        static ICondition ExitedVia(Exit exit) => new ExitedViaCondition { Value = exit.ID };

        StateMachineAsset Import()
        {
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var asset = AssetDatabase.LoadMainAssetAtPath(_path) as StateMachineAsset;
            Assert.IsNotNull(asset, "The compiled asset must be the graph file's main object.");
            return asset;
        }

        List<StateMachineDiagnostic> Diagnose()
        {
            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineCompiler.Compile(_graph, invokeBuilders: false, diagnostics);
            return diagnostics;
        }

        static void AssertReported(List<StateMachineDiagnostic> diagnostics, string fragment, bool isError, object context = null)
        {
            bool found = diagnostics.Any(d => d.Message.Contains(fragment) && d.IsError == isError && (context == null || ReferenceEquals(d.Context, context)));
            Assert.IsTrue(found, $"Expected {(isError ? "an error" : "a warning")} containing \"{fragment}\". Got:\n{string.Join("\n", diagnostics)}");
        }

        /// <summary>Root: Entry → Walk, Walk → Climb [climb]; Climb's first exit (Drop) leads to Fall, its second (Top) back to Walk.</summary>
        (IState climbBox, GraphStateMachine climb) BuildTraversal()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState walk = Named(_graph, "Walk");
            NamedState fall = Named(_graph, "Fall");
            IState climbBox = Box(_graph, "Climb");
            GraphStateMachine climb = TestSubMachines.Inside(climbBox);

            var hooks = Add(climb, new HooksEntry());
            Assert.IsTrue(hooks.GetOptionByName(HooksEntry.NameOption).TrySetValue("Climb"));
            NamedState hang = Named(climb, "Hang");
            NamedState over = Named(climb, "Over");
            Exit drop = AddExit(climb);
            Exit top = AddExit(climb);
            Assert.AreNotEqual(drop.Name, top.Name, "Graph Toolkit numbers a second Exit's title.");

            Connect(_graph, entry, walk, Always());
            Connect(_graph, walk, climbBox, Flag("climb"));
            Connect(climb, hooks, hang, Always());
            Connect(climb, hang, drop, Flag("down"));
            Connect(climb, hang, over, Flag("up"));
            Connect(climb, over, top, new TicksInStateCondition { Value = 1 }); // Equal, the default: the tick after entering
            Connect(_graph, climbBox, fall, ExitedVia(drop));
            Connect(_graph, climbBox, walk, ExitedVia(top));
            return (climbBox, climb);
        }

        // ---- Importing and running --------------------------------------------------------------

        [Test]
        public void Import_FlattensSubMachines_IntoOneAsset()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();

            StateMachineAsset asset = Import();

            Assert.AreEqual(4, asset.StateCount, "Walk, Fall, Hang and Over: boxes, Entries and Exits aren't states.");
            Assert.AreEqual(2, asset.SubMachineCount);
            Assert.AreEqual("Climb", asset.GetSubMachineName(1));
            Assert.AreEqual(climbBox.ID, asset.SubMachines[1].StateId, "Live highlighting finds the box by its ID.");
            int hang = IndexOf(asset, "Hang");
            NamedState authored = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Hang");
            Assert.AreEqual(authored.ID, asset.GetStateId(hang));
            Assert.AreEqual(1, asset.GetSubMachineOf(hang));
            StringAssert.StartsWith("Climb › ", asset.GetStatePath(hang));
            Assert.AreEqual(0, asset.GetSubMachineOf(IndexOf(asset, "Walk")));
            Assert.IsEmpty(Diagnose().Where(d => d.IsError), string.Join("\n", Diagnose()));
        }

        [Test]
        public void ImportedSubMachines_RunAsDrawn()
        {
            BuildTraversal();
            var context = new RecordingContext();
            StateMachineAsset asset = Import();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);

            context.Flags.Add("climb");
            machine.Tick(1);
            Assert.AreEqual("Hang", LogName(asset, machine.ActiveState));
            CollectionAssert.IsSubsetOf(new[] { "Climb.Enter(prev 0)", "Hang.Enter(prev 0)" }, context.Log, "The custom Entry's hooks ran.");

            context.Flags.Clear();
            context.Flags.Add("down");
            machine.Tick(2);
            Assert.AreEqual("Fall", LogName(asset, machine.ActiveState), "Exited Via 'Drop' routed the exit.");
            CollectionAssert.Contains(context.Log, $"Climb.Exit(next {IndexOf(asset, "Fall")})");
        }

        [Test]
        public void EachExit_LeadsWhereItsExitedViaRouteSays()
        {
            BuildTraversal();
            var context = new RecordingContext();
            StateMachineAsset asset = Import();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            context.Flags.Add("climb");
            machine.Tick(1);
            context.Flags.Clear();
            context.Flags.Add("up");
            machine.Tick(2);
            machine.Tick(3); // Over → Exit 'Top'

            Assert.AreEqual("Walk", LogName(asset, machine.ActiveState));
        }

        // ---- Problems ---------------------------------------------------------------------------

        [Test]
        public void ASubMachineWithoutAnEntry_IsReportedOnItsBox()
        {
            Entry entry = Add(_graph, new Entry());
            IState box = Box(_graph, "Climb");
            Named(TestSubMachines.Inside(box), "Hang");
            Connect(_graph, entry, box, Always());

            AssertReported(Diagnose(), "'Climb' has no Entry", isError: true, context: box);
        }

        [Test]
        public void AnExitOnTheRootCanvas_IsAnError()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState idle = Named(_graph, "Idle");
            Exit exit = AddExit(_graph);
            Connect(_graph, entry, idle, Always());

            AssertReported(Diagnose(), "only works inside a sub-machine", isError: true, context: exit);
        }

        [Test]
        public void AnExitNothingLeadsOnFrom_IsAnError()
        {
            Entry entry = Add(_graph, new Entry());
            IState box = Box(_graph, "Climb");
            GraphStateMachine climb = TestSubMachines.Inside(box);
            Entry inner = Add(climb, new Entry());
            NamedState hang = Named(climb, "Hang");
            Exit drop = AddExit(climb);
            Connect(_graph, entry, box, Always());
            Connect(climb, inner, hang, Always());
            Connect(climb, hang, drop, Flag("down"));

            AssertReported(Diagnose(), $"Nothing is sure to leave 'Climb' through Exit '{drop.Name}'", isError: true, context: drop);
        }

        [Test]
        public void ExitedVia_WithNoExitPicked_SkipsTheRule()
        {
            (IState climbBox, _) = BuildTraversal();
            NamedState stand = Named(_graph, "Stand");
            ITransition unpicked = Connect(_graph, climbBox, stand, new ExitedViaCondition());

            AssertReported(Diagnose(), "Exited Via has no Exit: pick one in its row", isError: false, context: unpicked);
        }

        [Test]
        public void ExitedVia_NamingADeletedExit_SkipsTheRule()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit gone = AddExit(climb);
            NamedState stand = Named(_graph, "Stand");
            ITransition stale = Connect(_graph, climbBox, stand, ExitedVia(gone));
            climb.UndoBeginRecordStateMachine("Delete exit");
            climb.RemoveState(gone);
            climb.UndoEndRecordStateMachine();

            AssertReported(Diagnose(), "Exited Via names an Exit that was deleted", isError: false, context: stale);
        }

        [Test]
        public void ExitedVia_NamingAnotherBoxsExit_SkipsTheRule()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit climbExit = climb.GetStates().OfType<Exit>().First();
            IState swimBox = Box(_graph, "Swim");
            GraphStateMachine swim = TestSubMachines.Inside(swimBox);
            Entry swimEntry = Add(swim, new Entry());
            NamedState paddle = Named(swim, "Paddle");
            Connect(swim, swimEntry, paddle, Always());
            NamedState stand = Named(_graph, "Stand");
            ITransition wrong = Connect(_graph, swimBox, stand, ExitedVia(climbExit));

            AssertReported(Diagnose(), $"Exited Via names Exit '{climbExit.Name}' of 'Climb', not one of 'Swim'", isError: false, context: wrong);
        }

        [Test]
        public void TheRow_OffersTheBoxsExits_AndWritesTheChosenOnesId()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit[] exits = climb.GetStates().OfType<Exit>().OrderBy(e => e.Name, System.StringComparer.Ordinal).ToArray();
            ITransition route = climbBox.GetOutgoingTransitions().First(t => ((IGroupCondition)t.GetRule(0).RootCondition).Get(0) is ExitedViaCondition c && c.Value == exits[0].ID);
            var condition = (ExitedViaCondition)((IGroupCondition)route.GetRule(0).RootCondition).Get(0);

            // Graph Toolkit creates and initializes the row itself; Initialize is an explicit interface member.
            var view = new ExitedViaConditionView();
            System.Type userView = typeof(ConditionView<ExitedViaCondition>).GetInterfaces().Single(i => i.Name == "IUserConditionView");
            userView.GetMethod("Initialize").Invoke(view, new object[] { condition, new FakeConditionView() });
            view.OnViewBuilt();

            CollectionAssert.AreEqual(exits.Select(e => e.Name).ToArray(), view.Field.choices, "The box's exits, in title order.");
            Assert.AreEqual(exits[0].Name, view.Field.value, "Shows the referenced exit's current title.");

            view.Pick(1);
            Assert.AreEqual(exits[1].ID, condition.Value, "Picking an exit stores its ID.");
        }

        [Test]
        public void TheRow_ShowsMissing_WhenTheExitIsDeleted()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit gone = AddExit(climb);
            var condition = new ExitedViaCondition { Value = gone.ID };
            NamedState stand = Named(_graph, "Stand");
            Connect(_graph, climbBox, stand, condition);
            var view = new ExitedViaConditionView();
            System.Type userView = typeof(ConditionView<ExitedViaCondition>).GetInterfaces().Single(i => i.Name == "IUserConditionView");
            userView.GetMethod("Initialize").Invoke(view, new object[] { condition, new FakeConditionView() });
            view.OnViewBuilt();

            climb.UndoBeginRecordStateMachine("Delete exit");
            climb.RemoveState(gone);
            climb.UndoEndRecordStateMachine();
            view.Refresh();   // scheduled every 250 ms while the row is in a panel

            Assert.AreEqual(ExitedViaConditionView.Missing, view.Field.value);
        }

        sealed class FakeConditionView : IConditionView
        {
            public UnityEngine.UIElements.VisualElement Root { get; } = new UnityEngine.UIElements.VisualElement();
        }

        [Test]
        public void ExitedVia_AnywhereButOnABox_SkipsTheRule()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState idle = Named(_graph, "Idle");
            NamedState moving = Named(_graph, "Moving");
            Connect(_graph, entry, idle, Always());
            ITransition wrong = Connect(_graph, idle, moving, new ExitedViaCondition());

            AssertReported(Diagnose(), "Exited Via only works on a transition leaving a sub-machine's box", isError: false, context: wrong);
        }

        [Test]
        public void EntryStraightToAnExit_IsAnError()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            IState inner = climb.GetStates().First(s => s is Entry);
            Exit drop = climb.GetStates().OfType<Exit>().First();
            ITransition leak = Connect(climb, inner, drop, Flag("instant"));

            AssertReported(Diagnose(), "would leave 'Climb' as soon as it's entered", isError: true, context: leak);
        }

        [Test]
        public void WhenDone_OnASubMachinesEntry_IsAnError()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            IState inner = climb.GetStates().First(s => s is Entry);
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            ITransition early = Connect(climb, inner, over, new WhenDoneCondition());

            AssertReported(Diagnose(), "Entry can't use When Done", isError: true, context: early);
        }

        [Test]
        public void Always_OnAStateInsideASubMachine_IsAnError()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            NamedState hang = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Hang");
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            ITransition always = Connect(climb, hang, over, Always());

            AssertReported(Diagnose(), "only Entry can. To leave the state when it finishes, use When Done", isError: true, context: always);

            StateMachineDiagnostic reported = Diagnose().First(d => ReferenceEquals(d.Context, always));
            Assert.AreEqual("Climb", reported.SubMachine);
            StringAssert.StartsWith("in 'Climb': ", reported.Describe());
        }

        [Test]
        public void AnExitRoutedOnlyWithMoreConditions_IsAnError()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit top = climb.GetStates().OfType<Exit>().Last();
            ITransition plain = _graph.GetStates().First(s => s is ISubgraphState).GetOutgoingTransitions().First(t => t.ToState is NamedState n && n.Option<string>(NamedState.NameOption) == "Walk");
            _graph.UndoBeginRecordStateMachine("Remove the plain route");
            ((IGroupCondition)plain.GetRule(0).RootCondition).Add(Flag("rested"));
            _graph.UndoEndRecordStateMachine();

            AssertReported(Diagnose(), $"Nothing is sure to leave 'Climb' through Exit '{top.Name}'", isError: true, context: top);
        }

        [Test]
        public void ASecondPlainRoute_ForOneExit_IsReported()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Exit top = climb.GetStates().OfType<Exit>().Last();
            NamedState stand = Named(_graph, "Stand");
            ITransition again = Connect(_graph, climbBox, stand, ExitedVia(top));

            AssertReported(Diagnose(), "which was created first and is always taken instead", isError: false, context: again);
        }

        [Test]
        public void Always_OnABox_IsAnError()
        {
            (IState climbBox, _) = BuildTraversal();
            NamedState stand = Named(_graph, "Stand");
            ITransition always = Connect(_graph, climbBox, stand, Always());

            AssertReported(Diagnose(), "Route each of its exits with a transition whose only condition is Exited Via", isError: true, context: always);
        }

        [Test]
        public void WhenDone_OnABox_IsAnError()
        {
            (IState climbBox, _) = BuildTraversal();
            NamedState stand = Named(_graph, "Stand");
            ITransition done = Connect(_graph, climbBox, stand, new WhenDoneCondition());

            AssertReported(Diagnose(), "lead its states to an Exit", isError: true, context: done);
        }

        [Test]
        public void TicksInSubMachine_OnEntry_SkipsTheRule()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            IState inner = climb.GetStates().First(s => s is Entry);
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            ITransition early = Connect(climb, inner, over, new TicksInSubMachineCondition { Value = 3 });

            AssertReported(Diagnose(), "Ticks In Sub-Machine can't be used on Entry", isError: false, context: early);
        }

        [Test]
        public void AVariableCondition_InsideASubMachine_FindsItsCanvasesVariable()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            climb.UndoBeginRecordStateMachine("Add variable");
            IVariable health = climb.CreateVariable("Health", 0, VariableKind.Local);
            climb.UndoEndRecordStateMachine();
            NamedState hang = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Hang");
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            Connect(climb, hang, over, new TicksInStateVariableCondition { Value = health.ID });

            List<StateMachineDiagnostic> diagnostics = Diagnose();

            Assert.IsFalse(diagnostics.Any(d => d.Message.Contains("Ticks In State vs Variable")), string.Join("\n", diagnostics));
        }

        [Test]
        public void EnteredFrom_RoutesASubMachinesEntry_ByWhereItWasEnteredFrom()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Entry entry = climb.GetStates().OfType<Entry>().Single();
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            NamedState fallState = _graph.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Fall");
            ITransition fromFall = Connect(climb, entry, over, new EnteredFromCondition { Value = fallState.ID });
            Connect(_graph, fallState, climbBox, Flag("climb"));
            Assert.IsFalse(Diagnose().Any(d => ReferenceEquals(d.Context, fromFall)), string.Join("\n", Diagnose()));

            StateMachineAsset asset = Import();
            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            context.Flags.Add("climb");
            machine.Tick(1);
            Assert.AreEqual("Hang", LogName(asset, machine.ActiveState), "Entered from Walk: Entry's Always.");

            context.Flags.Remove("climb");
            context.Flags.Add("down");
            machine.Tick(2);
            Assert.AreEqual("Fall", LogName(asset, machine.ActiveState));

            context.Flags.Remove("down");
            context.Flags.Add("climb");
            machine.Tick(3);
            Assert.AreEqual("Over", LogName(asset, machine.ActiveState), "Entered from Fall.");
        }

        [Test]
        public void EnteredFrom_OffersEveryStateOutsideTheSubMachine_ByPath()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();

            List<EnteredFromCondition.Candidate> candidates = EnteredFromCondition.Candidates((StateMachineGraph)climb);

            CollectionAssert.AreEquivalent(
                _graph.GetStates().OfType<NamedState>().Select(s => s.Title),
                candidates.Select(c => c.Path),
                "The root's states, but not Hang or Over, which are inside, nor Entry, Any State, Exits or boxes.");
            Assert.IsNull(EnteredFromCondition.SubMachineOf(_graph.GetStates().OfType<Entry>().Single().GetOutgoingTransitions().First()),
                "The root's Entry isn't a sub-machine's.");
        }

        [Test]
        public void EnteredFrom_OnTheRootEntry_IsSkipped()
        {
            BuildTraversal();
            Entry entry = _graph.GetStates().OfType<Entry>().Single();
            NamedState walk = Named(_graph, "Run");
            ITransition wrong = Connect(_graph, entry, walk, new EnteredFromCondition { Value = walk.ID });

            AssertReported(Diagnose(), "this Entry runs when the machine starts", isError: false, context: wrong);
        }

        [Test]
        public void EnteredFrom_NamingAStateInsideTheSubMachine_IsSkipped()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            Entry entry = climb.GetStates().OfType<Entry>().Single();
            NamedState hang = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Hang");
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            ITransition wrong = Connect(climb, entry, over, new EnteredFromCondition { Value = hang.ID });

            AssertReported(Diagnose(), "which is inside 'Climb'", isError: false, context: wrong);
        }

        static NamedState Find(GraphStateMachine machine, string logName) =>
            machine.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == logName);

        [Test]
        public void EnteredVia_RoutesASubMachinesEntry_ByTheTransitionIntoItsBox()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Entry entry = climb.GetStates().OfType<Entry>().Single();
            ITransition pull = Connect(_graph, Find(_graph, "Walk"), climbBox, Flag("pull")); // Walk's second way into Climb
            ITransition viaPull = Connect(climb, entry, Find(climb, "Over"), new EnteredViaCondition { Value = pull.ID });
            Assert.IsFalse(Diagnose().Any(d => ReferenceEquals(d.Context, viaPull)), string.Join("\n", Diagnose()));

            StateMachineAsset asset = Import();
            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            context.Flags.Add("climb");
            machine.Tick(1);
            Assert.AreEqual("Hang", LogName(asset, machine.ActiveState), "Entered through Walk → Climb [climb]: Entry's Always.");

            context.Flags.Clear();
            context.Flags.Add("down");
            machine.Tick(2);
            context.Flags.Clear();
            context.Flags.Add("pull");
            machine.Tick(3);
            Assert.AreEqual("Fall", LogName(asset, machine.ActiveState), "Fall doesn't lead into Climb.");

            var pulling = new RuntimeStateMachine<RecordingContext>(asset, new RecordingContext());
            pulling.Start(0);
            pulling.Tick(0);
            pulling.Context.Flags.Add("pull");
            pulling.Tick(1);
            Assert.AreEqual("Over", LogName(asset, pulling.ActiveState), "Entered through Walk → Climb [pull].");
        }

        [Test]
        public void EnteredVia_OffersTheTransitionsIntoTheBox_NumberedWhenAStateHasSeveral()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            NamedState walk = Find(_graph, "Walk");
            Connect(_graph, walk, climbBox, Flag("pull"));
            Connect(_graph, Find(_graph, "Fall"), climbBox, Flag("climb"));

            List<EnteredViaCondition.Candidate> candidates = EnteredViaCondition.Candidates((StateMachineGraph)climb);

            CollectionAssert.AreEquivalent(
                new[] { $"{walk.Title} → Climb #1", $"{walk.Title} → Climb #2", $"{Find(_graph, "Fall").Title} → Climb" },
                candidates.Select(c => c.Label));
        }

        [Test]
        public void EnteredVia_NamingADeletedTransition_IsSkipped()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            NamedState fall = Find(_graph, "Fall");
            ITransition gone = Connect(_graph, fall, climbBox, Flag("climb"));
            UnityEngine.Hash128 id = gone.ID;
            _graph.UndoBeginRecordStateMachine("Disconnect");
            _graph.Disconnect(fall, climbBox);
            _graph.UndoEndRecordStateMachine();
            ITransition wrong = Connect(climb, climb.GetStates().OfType<Entry>().Single(), Find(climb, "Over"), new EnteredViaCondition { Value = id });

            AssertReported(Diagnose(), "names a transition that was deleted or redrawn", isError: false, context: wrong);
        }

        [Test]
        public void EnteredVia_OnTheRootEntry_IsSkipped()
        {
            (IState climbBox, _) = BuildTraversal();
            ITransition into = _graph.GetStates().OfType<NamedState>().SelectMany(s => s.GetOutgoingTransitions()).First(t => t.ToState == climbBox);
            ITransition wrong = Connect(_graph, _graph.GetStates().OfType<Entry>().Single(), Named(_graph, "Run"), new EnteredViaCondition { Value = into.ID });

            AssertReported(Diagnose(), "this Entry runs when the machine starts", isError: false, context: wrong);
        }

        [Test]
        public void AnEntryRule_AnEarlierOneAlwaysTakesFirst_IsReported()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            Entry entry = climb.GetStates().OfType<Entry>().Single();
            NamedState walk = Find(_graph, "Walk");
            ITransition walkIn = walk.GetOutgoingTransitions().First(t => t.ToState == climbBox);
            ITransition narrower = Connect(climb, entry, Find(climb, "Over"), new EnteredFromCondition { Value = walk.ID }, Flag("up"));
            ITransition fromWalk = Connect(climb, entry, Find(climb, "Over"), new EnteredFromCondition { Value = walk.ID });
            ITransition sameWay = Connect(climb, entry, Find(climb, "Hang"), new EnteredFromCondition { Value = walk.ID });
            ITransition walksWay = Connect(climb, entry, Find(climb, "Hang"), new EnteredViaCondition { Value = walkIn.ID }, Flag("up"));

            List<StateMachineDiagnostic> diagnostics = Diagnose();

            Assert.IsFalse(diagnostics.Any(d => ReferenceEquals(d.Context, narrower) || ReferenceEquals(d.Context, fromWalk)),
                "A narrower rule first is fine, and so is the catch-all after it.\n" + string.Join("\n", diagnostics));
            AssertReported(diagnostics, "is never taken", isError: false, context: sameWay);
            AssertReported(diagnostics, "is never taken", isError: false, context: walksWay);
        }

        [Test]
        public void AddContextValues_OnASubMachinesCanvas_GivesItVariablesItsConditionsBind()
        {
            (_, GraphStateMachine climb) = BuildTraversal();
            var inside = (StateMachineGraph)climb;
            CollectionAssert.IsNotEmpty(StateMachineCanvasMenu.Missing(inside), "A sub-machine's Blackboard starts empty.");

            StateMachineCanvasMenu.AddMissing(inside);

            CollectionAssert.IsEmpty(StateMachineCanvasMenu.Missing(inside));
            IVariable health = climb.GetVariables().Single(v => v.Name == "Health");
            NamedState hang = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Hang");
            NamedState over = climb.GetStates().OfType<NamedState>().First(s => s.Option<string>(NamedState.NameOption) == "Over");
            ITransition low = Connect(climb, hang, over, Condition.CreateVariableCondition(health, 3, ConditionComparison.Less));
            Assert.IsFalse(Diagnose().Any(d => ReferenceEquals(d.Context, low)), string.Join("\n", Diagnose()));
        }

        [Test]
        public void TicksInSubMachine_OnABox_ReadsThatSubMachinesTime()
        {
            (IState climbBox, _) = BuildTraversal();
            NamedState tired = Named(_graph, "Tired");
            Connect(_graph, climbBox, tired, new TicksInSubMachineCondition { Value = 3 }); // Equal, the default
            var context = new RecordingContext();
            StateMachineAsset asset = Import();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            context.Flags.Add("climb");
            machine.Tick(1); // Climb entered on tick 1

            for (uint tick = 2; tick <= 4; tick++)
                machine.Tick(tick);

            Assert.AreEqual("Tired", LogName(asset, machine.ActiveState), "Three ticks after entering Climb, whichever state it was in.");
        }
    }
}
