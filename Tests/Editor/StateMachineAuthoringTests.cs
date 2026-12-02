using System;
using System.IO;
using System.Linq;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The package's API for authoring graphs from code, and the Graph Toolkit internals it relies on.</summary>
    public class StateMachineAuthoringTests
    {
        const string Folder = "Assets/__StateMachineAuthoringTests";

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

        T Add<T>(Unity.GraphToolkit.Editor.StateMachine machine, T state) where T : State
        {
            machine.UndoBeginRecordStateMachine("Add state");
            machine.AddState(state);
            machine.UndoEndRecordStateMachine();
            return state;
        }

        [Test]
        public void TheGraphToolkitInternals_TheAuthoringApiUses_AllExist()
        {
            Assert.IsEmpty(GraphToolkitInternals.Missing(),
                "Graph Toolkit renamed internals that StateMachineAuthoring relies on; update GraphToolkitInternals.");
        }

        [Test]
        public void AddSubMachine_AddsABox_HoldingAnEmptyMachineOfTheGraphsType()
        {
            _graph.UndoBeginRecordStateMachine("Add Climb");
            IState box = _graph.AddSubMachine("Climb", new Vector2(300f, 40f));
            _graph.UndoEndRecordStateMachine();

            Assert.IsInstanceOf<ISubgraphState>(box);
            Assert.AreEqual("Climb", box.Title);
            Unity.GraphToolkit.Editor.StateMachine inside = ((ISubgraphState)box).GetSubgraphAsStateMachine();
            Assert.IsInstanceOf<TestGraph>(inside);
            Assert.IsEmpty(inside.GetStates());
        }

        [Test]
        public void AddSubMachine_Nests()
        {
            _graph.UndoBeginRecordStateMachine("Add Climb");
            IState climb = _graph.AddSubMachine("Climb");
            _graph.UndoEndRecordStateMachine();
            Unity.GraphToolkit.Editor.StateMachine inside = ((ISubgraphState)climb).GetSubgraphAsStateMachine();

            inside.UndoBeginRecordStateMachine("Add Ledge");
            IState ledge = inside.AddSubMachine("Ledge");
            inside.UndoEndRecordStateMachine();

            Assert.AreEqual(1, inside.GetStates().Count(s => s is ISubgraphState));
            Assert.AreEqual("Ledge", ledge.Title);
        }

        [Test]
        public void AddSubMachine_ToAGraphWithoutSubgraphSupport_SaysHowToTurnItOn()
        {
            string path = $"{Folder}/Flat.{TestFlatGraph.Extension}";
            TestFlatGraph flat = StateMachineDatabase.CreateStateMachine<TestFlatGraph>(path);

            var exception = Assert.Throws<InvalidOperationException>(() => flat.AddSubMachine("Climb"));
            StringAssert.Contains("StateMachineOptions.SupportsSubgraphs", exception.Message);
        }

        [Test]
        public void Rename_IsSaved_EvenForAStateTheToolkitNumbered()
        {
            Exit top = Add(_graph, new Exit());
            Exit drop = Add(_graph, new Exit());
            Assert.AreEqual("Exit (1)", drop.Title, "Graph Toolkit numbers a second Exit's title.");

            LogAssert.ignoreFailingMessages = true; // exits on the root canvas: the import reports them
            _graph.UndoBeginRecordStateMachine("Rename exits");
            top.Rename("Top");
            drop.Rename("Drop");
            _graph.UndoEndRecordStateMachine();
            StateMachineDatabase.SaveStateMachine(_graph);

            Assert.AreEqual("Top", top.Name);
            Assert.AreEqual("Drop", drop.Name);
            string saved = File.ReadAllText(_path);
            StringAssert.Contains("m_Title: Top", saved);
            StringAssert.Contains("m_Title: Drop", saved);
        }

        [Test]
        public void Rename_BeforeTheStateIsAdded_IsKept()
        {
            var top = new Exit();
            var drop = new Exit();
            top.Rename("Top");
            drop.Rename("Drop");
            LogAssert.ignoreFailingMessages = true; // exits on the root canvas: the import reports them
            Add(_graph, top);
            Add(_graph, drop);
            StateMachineDatabase.SaveStateMachine(_graph);

            Assert.AreEqual("Drop", drop.Name, "Named before it's added, a second Exit isn't numbered.");
            StringAssert.Contains("m_Title: Drop", File.ReadAllText(_path));
        }

        [Test]
        public void SetComparison_IsTheComparisonCompiled()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState a = Add(_graph, new NamedState());
            NamedState b = Add(_graph, new NamedState());
            Assert.IsTrue(b.GetOptionByName(NamedState.NameOption).TrySetValue("B"));
            _graph.UndoBeginRecordStateMachine("Connect");
            ((IGroupCondition)_graph.Connect(entry, a).GetRule(0).RootCondition).Add(new AlwaysCondition());
            var ticks = new TicksInStateCondition { Value = 2 };
            ((IGroupCondition)_graph.Connect(a, b).GetRule(0).RootCondition).Add(ticks);
            ticks.SetComparison(ConditionComparison.GreaterOrEqual);
            _graph.UndoEndRecordStateMachine();

            Assert.AreEqual(ConditionComparison.GreaterOrEqual, ticks.Comparison);
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var machine = new RuntimeStateMachine<RecordingContext>((StateMachineAsset)AssetDatabase.LoadMainAssetAtPath(_path), new RecordingContext());
            machine.Start(0);
            machine.Tick(1);
            Assert.AreNotEqual("B", ((RecordingState)machine.Asset.GetState(machine.ActiveState)).Name, "One tick in A: not yet.");
            machine.Tick(2);
            Assert.AreEqual("B", ((RecordingState)machine.Asset.GetState(machine.ActiveState)).Name, "Two ticks in A: Ticks In State ≥ 2 passes.");
            machine.Tick(3);
            Assert.AreEqual("B", ((RecordingState)machine.Asset.GetState(machine.ActiveState)).Name);
        }

        // ---- Moving states into a sub-machine ------------------------------------------------------

        NamedState Named(string logName)
        {
            NamedState state = Add(_graph, new NamedState());
            Assert.IsTrue(state.GetOptionByName(NamedState.NameOption).TrySetValue(logName));
            return state;
        }

        ITransition Connect(Unity.GraphToolkit.Editor.StateMachine machine, IState from, IState to, params ICondition[] conditions)
        {
            machine.UndoBeginRecordStateMachine("Connect");
            ITransition transition = machine.Connect(from, to);
            var root = (IGroupCondition)transition.GetRule(transition.RuleCount - 1).RootCondition;
            foreach (ICondition condition in conditions)
                root.Add(condition);
            machine.UndoEndRecordStateMachine();
            return transition;
        }

        static ICondition Flag(string flag) => new FlagConditionNode { Value = flag };

        static string Active(RuntimeStateMachine<RecordingContext> machine) => ((RecordingState)machine.Asset.GetState(machine.ActiveState)).Name;

        /// <summary>
        /// Walk → Hang [grab], Fall → Over [catch], Hang → Over [Health ≥ 5], Hang → Fall [drop], Over → Walk [Ticks In
        /// State ≥ 1]: Hang and Over are a ledge, entered two ways and left two ways.
        /// </summary>
        (NamedState hang, NamedState over) BuildLedge()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState walk = Named("Walk");
            NamedState fall = Named("Fall");
            NamedState hang = Named("Hang");
            NamedState over = Named("Over");
            _graph.UndoBeginRecordStateMachine("Health");
            IVariable health = _graph.CreateVariable("Health", 0, VariableKind.Local);
            _graph.UndoEndRecordStateMachine();

            Connect(_graph, entry, walk, new AlwaysCondition());
            Connect(_graph, walk, hang, Flag("grab"));
            Connect(_graph, fall, over, Flag("catch"));
            Connect(_graph, hang, over, Condition.CreateVariableCondition(health, 5, ConditionComparison.GreaterOrEqual));
            Connect(_graph, hang, fall, Flag("drop"));
            var ticks = new TicksInStateCondition { Value = 1 };
            Connect(_graph, over, walk, ticks);
            _graph.UndoBeginRecordStateMachine("Comparison");
            ticks.SetComparison(ConditionComparison.GreaterOrEqual);
            _graph.UndoEndRecordStateMachine();
            return (hang, over);
        }

        /// <summary>Walks the ledge both ways in, and both ways out, and returns where each step landed.</summary>
        string[] RunLedge()
        {
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var context = new RecordingContext { Health = 0 };
            var machine = new RuntimeStateMachine<RecordingContext>((StateMachineAsset)AssetDatabase.LoadMainAssetAtPath(_path), context);
            var landed = new System.Collections.Generic.List<string>();
            machine.Start(0);
            machine.Tick(0);
            uint tick = 1;
            void Step(Action change)
            {
                change();
                machine.Tick(tick++);
                landed.Add(Active(machine));
            }

            Step(() => context.Flags.Add("grab"));                                         // Walk → Hang
            Step(() => { context.Flags.Remove("grab"); context.Flags.Add("drop"); });      // Hang → Fall
            Step(() => { context.Flags.Remove("drop"); context.Flags.Add("catch"); });     // Fall → Over
            Step(() => context.Flags.Remove("catch"));                                     // Over → Walk
            Step(() => context.Flags.Add("grab"));                                         // Walk → Hang
            Step(() => { context.Flags.Remove("grab"); context.Health = 5; });            // Hang → Over
            return landed.ToArray();
        }

        [Test]
        public void MoveIntoSubMachine_KeepsWhatTheGraphDoes()
        {
            (NamedState hang, NamedState over) = BuildLedge();
            string[] before = RunLedge();
            CollectionAssert.AreEqual(new[] { "Hang", "Fall", "Over", "Walk", "Hang", "Over" }, before, "The graph before the move.");

            SubMachineMove move = _graph.MoveIntoSubMachine(new IState[] { hang, over }, "Ledge", new Vector2(400f, 0f));

            Assert.IsEmpty(move.Notes, string.Join("\n", move.Notes));
            Assert.IsEmpty(_graph.Validate(), string.Join("\n", _graph.Validate()));
            CollectionAssert.AreEqual(before, RunLedge(), "The graph after the move.");
        }

        [Test]
        public void MoveIntoSubMachine_NamesItsExitsAfterTheirTargets_AndRoutesThem()
        {
            (NamedState hang, NamedState over) = BuildLedge();

            SubMachineMove move = _graph.MoveIntoSubMachine(new IState[] { hang, over }, "Ledge", Vector2.zero);

            string TitleOf(string logName) => _graph.GetStates().OfType<NamedState>().Single(n => n.Option<string>(NamedState.NameOption) == logName).Title;
            CollectionAssert.AreEquivalent(new[] { TitleOf("Fall"), TitleOf("Walk") }, move.Inside.GetStates().OfType<Exit>().Select(e => e.Name));
            Assert.AreEqual(1, move.Inside.GetStates().Count(s => s is Entry));
            CollectionAssert.AreEqual(new[] { "Health" }, move.Inside.GetVariables().Select(v => v.Name));
            Assert.AreEqual(2, move.Box.GetOutgoingTransitions().Count(), "One route per exit.");
            Assert.IsTrue(move.Box.GetOutgoingTransitions().All(t => ((IGroupCondition)t.GetRule(0).RootCondition).Get(0) is ExitedViaCondition));
            CollectionAssert.AreEqual(new[] { "Hang", "Over" }, move.States.Select(s => ((NamedState)s).Option<string>(NamedState.NameOption)));
        }

        [Test]
        public void MoveIntoSubMachine_RefusesEntryAnyStateAndExit()
        {
            Entry entry = Add(_graph, new Entry());
            NamedState idle = Named("Idle");

            Assert.Throws<ArgumentException>(() => _graph.MoveIntoSubMachine(new IState[] { entry, idle }, "Box", Vector2.zero));
            Assert.AreEqual(2, _graph.GetStates().Count(), "Nothing moved.");
        }

        [Test]
        public void SetComparison_BeforeTheConditionIsInARule_SaysToAddItFirst()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => new TicksInStateCondition().SetComparison(ConditionComparison.Less));
            StringAssert.Contains("add it to a rule", exception.Message);
        }
    }
}
