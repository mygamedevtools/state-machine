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

        /// <summary>
        /// An Exit, named by the title Graph Toolkit gives it: "Exit", then "Exit (1)". Authors rename exits in the graph,
        /// but a title set from code isn't saved (a Graph Toolkit known issue), so tests use the given names.
        /// </summary>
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
        static ICondition ExitedVia(string exit) => new ExitedViaCondition { Value = exit };

        StateMachineAsset Import()
        {
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var asset = AssetDatabase.LoadMainAssetAtPath(_path) as StateMachineAsset;
            Assert.IsNotNull(asset, "The compiled asset must be the graph file's main object.");
            return asset;
        }

        List<StateMachineCompiler.Diagnostic> Diagnose()
        {
            var diagnostics = new List<StateMachineCompiler.Diagnostic>();
            StateMachineCompiler.Compile(_graph, invokeBuilders: false, diagnostics);
            return diagnostics;
        }

        static void AssertReported(List<StateMachineCompiler.Diagnostic> diagnostics, string fragment, bool isError, object context = null)
        {
            bool found = diagnostics.Any(d => d.Message.Contains(fragment) && d.IsError == isError && (context == null || ReferenceEquals(d.Context, context)));
            Assert.IsTrue(found, $"Expected {(isError ? "an error" : "a warning")} containing \"{fragment}\". Got:\n{string.Join("\n", diagnostics)}");
        }

        /// <summary>Root: Entry → Walk, Walk → Climb [climb], Climb exits to Fall via its first exit (Drop), otherwise back to Walk.</summary>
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
            Connect(_graph, climbBox, fall, ExitedVia(drop.Name));
            Connect(_graph, climbBox, walk, Always());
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
        public void TheBoxsAlways_TakesExitsThatNoExitedViaNames()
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

            AssertReported(Diagnose(), $"Nothing leaves 'Climb' through Exit '{drop.Name}'", isError: true, context: drop);
        }

        [Test]
        public void ExitedVia_NamingNoExit_SkipsTheRule()
        {
            (IState climbBox, GraphStateMachine climb) = BuildTraversal();
            NamedState stand = Named(_graph, "Stand");
            ITransition misnamed = Connect(_graph, climbBox, stand, ExitedVia("Dorp"));
            string exits = string.Join(", ", climb.GetStates().OfType<Exit>().Select(e => $"'{e.Name}'"));

            AssertReported(Diagnose(), $"'Climb' has no Exit named 'Dorp'. Its exits: {exits}.", isError: false, context: misnamed);
        }

        [Test]
        public void ExitedVia_AnywhereButOnABox_SkipsTheRule()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState idle = Named(_graph, "Idle");
            NamedState moving = Named(_graph, "Moving");
            Connect(_graph, entry, idle, Always());
            ITransition wrong = Connect(_graph, idle, moving, ExitedVia("Drop"));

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

            AssertReported(Diagnose(), "only Entry and a sub-machine's box can", isError: true, context: always);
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

            List<StateMachineCompiler.Diagnostic> diagnostics = Diagnose();

            Assert.IsFalse(diagnostics.Any(d => d.Message.Contains("Ticks In State vs Variable")), string.Join("\n", diagnostics));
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
