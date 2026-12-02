using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Graphs built from code, compiled and imported, then run.</summary>
    public class StateMachineImporterTests
    {
        const string Folder = "Assets/__StateMachineImporterTests";

        TestGraph _graph;
        string _path;
        bool _recording;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Folder.Substring("Assets/".Length));

            _path = $"{Folder}/{TestContext.CurrentContext.Test.MethodName}.{TestGraph.Extension}";
            _graph = StateMachineDatabase.CreateStateMachine<TestGraph>(_path);
            _graph.UndoBeginRecordStateMachine("Build test graph");
            _recording = true;
        }

        [TearDown]
        public void TearDown()
        {
            StopRecording();
            AssetDatabase.DeleteAsset(Folder);
        }

        void StopRecording()
        {
            if (!_recording)
                return;
            _graph.UndoEndRecordStateMachine();
            _recording = false;
        }

        T Add<T>(T state) where T : State
        {
            _graph.AddState(state);
            return state;
        }

        NamedState Named(string logName)
        {
            NamedState state = Add(new NamedState());
            Assert.IsTrue(state.GetOptionByName(NamedState.NameOption).TrySetValue(logName));
            return state;
        }

        ITransition Connect(IState from, IState to, params ICondition[] conditions)
        {
            ITransition transition = _graph.Connect(from, to);
            var root = (IGroupCondition)transition.GetRule(transition.RuleCount - 1).RootCondition;
            foreach (ICondition condition in conditions)
                root.Add(condition);
            return transition;
        }

        static ICondition Flag(string flag) => new FlagConditionNode { Value = flag };
        static ICondition Press(string press) => new PressConditionNode { Value = press };
        static ICondition Always() => new AlwaysCondition();
        static ICondition WhenDone() => new WhenDoneCondition();

        StateMachineAsset Import()
        {
            StopRecording();
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var asset = AssetDatabase.LoadMainAssetAtPath(_path) as StateMachineAsset;
            Assert.IsNotNull(asset, "The compiled asset must be the graph file's main object.");
            return asset;
        }

        List<StateMachineDiagnostic> Diagnose(bool invokeBuilders = false)
        {
            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineCompiler.Compile(_graph, invokeBuilders, diagnostics);
            return diagnostics;
        }

        static void AssertReported(List<StateMachineDiagnostic> diagnostics, string fragment, bool isError, object context = null)
        {
            bool found = diagnostics.Any(d => d.Message.Contains(fragment) && d.IsError == isError && (context == null || ReferenceEquals(d.Context, context)));
            Assert.IsTrue(found, $"Expected {(isError ? "an error" : "a warning")} containing \"{fragment}\". Got:\n{string.Join("\n", diagnostics)}");
        }

        // ---- Importing and running --------------------------------------------------------------

        [Test]
        public void Import_CompilesTheGraph_IntoTheMainObject()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            NamedState moving = Named("Moving");
            Connect(entry, idle, Always());
            Connect(idle, moving, Flag("go"));

            StateMachineAsset asset = Import();

            Assert.AreEqual(_graph.ID, asset.GraphId);
            Assert.AreEqual(2, asset.StateCount, "Entry and Any State aren't states the machine can be in.");
            Assert.AreEqual(idle.ID, asset.GetStateId(0));
            Assert.AreEqual(moving.ID, asset.GetStateId(1));
            Assert.IsInstanceOf<RecordingState>(asset.GetState(0));
            Assert.AreEqual("Idle", ((RecordingState)asset.GetState(0)).Name, "Build() read the state's option.");
        }

        [Test]
        public void ImportedMachine_RunsTheGraph()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            NamedState moving = Named("Moving");
            Connect(entry, idle, Always());
            Connect(idle, moving, Flag("go"), Flag("ready"));
            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(Import(), context);

            machine.Start(0);
            machine.Tick(0);
            context.Flags.Add("go");
            machine.Tick(1);
            Assert.AreEqual(0, machine.ActiveState, "Both conditions of the rule must pass.");

            context.Flags.Add("ready");
            machine.Tick(2);
            Assert.AreEqual(1, machine.ActiveState);
            CollectionAssert.Contains(context.Log, "Moving.Enter(prev 0)");
        }

        [Test]
        public void EntryFallback_IsCheckedLast_WhateverOrderItWasDrawnIn()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            NamedState dead = Named("Dead");
            Connect(entry, idle, Always()); // drawn first
            Connect(entry, dead, Flag("dead"));
            var context = new RecordingContext();
            context.Flags.Add("dead");
            var machine = new RuntimeStateMachine<RecordingContext>(Import(), context);

            machine.Start(0);

            Assert.AreEqual(1, machine.ActiveState);
        }

        [Test]
        public void AnyState_TakesCanTransitionToSelf_FromItsNode()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            NamedState stagger = Named("Stagger");
            NamedState dead = Named("Dead");
            AnyState interrupts = Add(new AnyState());
            AnyState restarts = Add(new AnyState());
            Assert.IsTrue(restarts.GetOptionByName(AnyState.CanTransitionToSelfOption).TrySetValue(true));
            Connect(entry, idle, Always());
            Connect(interrupts, dead, Flag("dead"));
            Connect(restarts, stagger, Press("hit"));
            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(Import(), context);
            machine.Start(0);
            machine.Tick(0);

            context.Press("hit", 1);
            machine.Tick(1);
            context.Press("hit", 2);
            machine.Tick(2);
            Assert.AreEqual(2, context.Log.Count(line => line.StartsWith("Stagger.Enter")), "A new hit restarts the stagger.");

            context.Flags.Add("dead");
            machine.Tick(3);
            machine.Tick(4);
            Assert.AreEqual(1, context.Log.Count(line => line.StartsWith("Dead.Enter")), "Death must never restart.");
        }

        [Test]
        public void TicksInState_IsOfferedToEveryGraph_AndCompiles()
        {
            Entry entry = Add(new Entry());
            NamedState attack = Named("Attack");
            NamedState idle = Named("Idle");
            Connect(entry, attack, Always());
            // The comparison is set from the dropdown, not from code, so this uses the default: Equal.
            var exitTime = new TicksInStateCondition { Value = 2 };
            Assert.AreEqual(ConditionComparison.Equal, exitTime.Comparison);
            Connect(attack, idle, exitTime);
            var attribute = (UseWithStateMachineAttribute)System.Attribute.GetCustomAttribute(typeof(TicksInStateCondition), typeof(UseWithStateMachineAttribute));
            Assert.IsTrue(attribute.IsStateMachineTypeSupported(typeof(TestGraph)));

            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(Import(), context);
            machine.Start(0);
            machine.Tick(0);
            machine.Tick(1);
            Assert.AreEqual(0, machine.ActiveState);
            machine.Tick(2);
            Assert.AreEqual(1, machine.ActiveState);
        }

        [Test]
        public void TicksInState_RejectsANegativeCount()
        {
            Entry entry = Add(new Entry());
            NamedState attack = Named("Attack");
            Connect(entry, attack, Always());
            Connect(attack, Named("Idle"), new TicksInStateCondition { Value = -1 });

            AssertReported(Diagnose(), "negative number of ticks", isError: false);
        }

        [Test]
        public void EmptyRules_NeverFire()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            NamedState moving = Named("Moving");
            Connect(entry, idle, Always());
            Connect(idle, moving); // a transition dragged and left unfinished

            AssertReported(Diagnose(), "has no conditions, so it never fires", isError: false);

            var context = new RecordingContext();
            var machine = new RuntimeStateMachine<RecordingContext>(Import(), context);
            machine.Start(0);
            machine.Tick(0);
            machine.Tick(1);
            Assert.AreEqual(0, machine.ActiveState);
        }

        // ---- Validation ---------------------------------------------------------------------------

        [Test]
        public void NoEntry_IsAnError()
        {
            Named("Idle");

            AssertReported(Diagnose(), "has no Entry state", isError: true);
        }

        [Test]
        public void ASecondEntry_IsAnError()
        {
            Entry entry = Add(new Entry());
            Entry second = Add(new Entry());
            Connect(entry, Named("Idle"), Always());

            AssertReported(Diagnose(), "exactly one Entry", isError: true, second);
        }

        [Test]
        public void EntryWithoutAFallback_IsAnError()
        {
            Entry entry = Add(new Entry());
            Connect(entry, Named("Idle"), Flag("spawned"));

            AssertReported(Diagnose(), "Entry needs a transition whose only condition is Always", isError: true, entry);
        }

        [Test]
        public void AlwaysOnAnyState_IsAnError()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            ITransition transition = Connect(Add(new AnyState()), idle, Always());

            AssertReported(Diagnose(), "Any State can't have an Always transition", isError: true, transition);
        }

        [Test]
        public void AlwaysOnAState_IsAnError_ThatPointsToWhenDone()
        {
            Entry entry = Add(new Entry());
            NamedState attack = Named("Attack");
            Connect(entry, attack, Always());
            ITransition transition = Connect(attack, Named("Idle"), Always());

            AssertReported(Diagnose(), $"'{attack.Title}' can't have an Always transition", isError: true, transition);
            AssertReported(Diagnose(), "use When Done", isError: true, transition);
        }

        [Test]
        public void TwoEntryFallbacks_AreAnError()
        {
            Entry entry = Add(new Entry());
            Connect(entry, Named("Idle"), Always());
            ITransition second = Connect(entry, Named("Moving"), Always());

            AssertReported(Diagnose(), "Entry has more than one Always transition", isError: true, second);
        }

        // ---- When Done ----------------------------------------------------------------------------

        [Test]
        public void WhenDone_CompilesAndRuns()
        {
            Entry entry = Add(new Entry());
            TimedStateNode attack = Add(new TimedStateNode());
            NamedState idle = Named("Idle");
            Connect(entry, attack, Always());
            Connect(attack, idle, WhenDone());
            StateMachineAsset asset = Import();
            var machine = new RuntimeStateMachine<RecordingContext>(asset, new RecordingContext());

            machine.Start(0);
            machine.Tick(0);
            machine.Tick(1);
            Assert.IsInstanceOf<TimedState>(asset.GetState(machine.ActiveState), "One of two ticks.");
            machine.Tick(2);

            Assert.AreEqual("Idle", ((RecordingState)asset.GetState(machine.ActiveState)).Name);
        }

        [Test]
        public void WhenDone_OnEntry_IsAnError()
        {
            Entry entry = Add(new Entry());
            Connect(entry, Named("Idle"), Always());
            ITransition transition = Connect(entry, Named("Moving"), WhenDone());

            AssertReported(Diagnose(), "Entry can't use When Done", isError: true, transition);
        }

        [Test]
        public void WhenDone_OnAStateThatNeverFinishes_IsABuildWarning()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            ITransition transition = Connect(idle, Named("Moving"), Flag("go"), WhenDone());

            Assert.IsFalse(Diagnose().Any(d => d.Message.Contains("never finishes")), "Validation runs no game code, so it can't tell.");
            AssertReported(Diagnose(invokeBuilders: true), "RecordingState never finishes", isError: false, transition);
        }

        [Test]
        public void WhenDone_OnAStateThatFinishes_IsNotReported()
        {
            Entry entry = Add(new Entry());
            TimedStateNode attack = Add(new TimedStateNode());
            Connect(entry, attack, Always());
            Connect(attack, Named("Idle"), WhenDone());

            Assert.IsEmpty(Diagnose(invokeBuilders: true));
        }

        [Test]
        public void AlwaysInsideARuleWithOtherConditions_IsSkipped()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            Connect(idle, Named("Moving"), Flag("go"), Always());

            AssertReported(Diagnose(), "Always must be the only condition in its rule", isError: false);
        }

        [Test]
        public void TransitionsIntoEntryOrAnyState_AreIgnored()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            ITransition intoEntry = Connect(idle, entry, Flag("restart"));

            AssertReported(Diagnose(), "can't be entered", isError: false, intoEntry);
        }

        [Test]
        public void AStateThatBuildsNothing_IsAnError()
        {
            Entry entry = Add(new Entry());
            Connect(entry, Named("Idle"), Always());
            NotBuildingState stray = Add(new NotBuildingState());

            AssertReported(Diagnose(), "implement IStateBuilder<RecordingContext>", isError: true, stray);
        }

        [Test]
        public void BuildFailures_AreReportedOnTheirState_ButOnlyWhenBuilding()
        {
            Entry entry = Add(new Entry());
            Connect(entry, Named("Idle"), Always());
            ThrowingBuildState throwing = Add(new ThrowingBuildState());
            UnserializableRuntimeState unserializable = Add(new UnserializableRuntimeState());

            CollectionAssert.IsEmpty(Diagnose(invokeBuilders: false), "Validation runs no game code.");

            List<StateMachineDiagnostic> diagnostics = Diagnose(invokeBuilders: true);
            AssertReported(diagnostics, "threw InvalidOperationException: no config", isError: true, throwing);
            AssertReported(diagnostics, "isn't [Serializable]", isError: true, unserializable);
        }

        [Test]
        public void CreateAsset_StartsWithAnEntryAndAnAnyState()
        {
            string path = $"{Folder}/Created.{TestGraph.Extension}";

            TestGraph created = StateMachineGraph.CreateAsset<TestGraph>(path);

            TestGraph reloaded = StateMachineDatabase.LoadStateMachineForImporter<TestGraph>(path);
            CollectionAssert.AreEqual(new[] { typeof(Entry), typeof(AnyState) }, reloaded.GetStates().Select(s => s.GetType()).ToArray());
            var diagnostics = new List<StateMachineDiagnostic>();
            StateMachineCompiler.Compile(created, invokeBuilders: false, diagnostics);
            Assert.AreEqual(1, diagnostics.Count, string.Join("\n", diagnostics));
            AssertReported(diagnostics, "Entry needs a transition whose only condition is Always", isError: true);
        }

        // ---- The console ---------------------------------------------------------------------------

        [Test]
        public void Import_LogsStructuralErrors_SoAGraphAnUpgradeBreaksIsNeverSilent()
        {
            // Valid in 0.2.0, where a state's Always was its fallback: the import now drops A → B.
            Entry entry = Add(new Entry());
            NamedState a = Named("A");
            Connect(entry, a, Always());
            Connect(a, Named("B"), Always());

            List<string> errors = ImportCapturingErrors();

            // Saving imports the graph once and the forced import again, so the error can arrive twice.
            Assert.IsNotEmpty(errors, "The import must log the error.");
            Assert.IsTrue(errors.All(e => Regex.IsMatch(e, $@"^{Regex.Escape(_path)}: '[^']+' can't have an Always transition \('[^']+ → [^']+'\): only Entry can")),
                string.Join("\n", errors));
        }

        /// <summary>Imports the graph and returns the errors it logged, which the test then owns.</summary>
        List<string> ImportCapturingErrors()
        {
            var errors = new List<string>();
            void Capture(string message, string stackTrace, LogType type)
            {
                if (type == LogType.Error)
                    errors.Add(message);
            }

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Capture;
            try
            {
                Import();
            }
            finally
            {
                Application.logMessageReceived -= Capture;
            }

            return errors;
        }

        [Test]
        public void Import_KeepsStructuralWarnings_OnTheGraph()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            Connect(idle, Named("Moving")); // an empty rule, which never fires: a warning

            Import();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Import_OfAGraphThatHasOnlyItsStartingStates_LogsNothing()
        {
            Add(new Entry());
            Add(new AnyState());

            Import();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Validate_ReturnsWhatTheImporterFinds_WarningsAndBuildsIncluded()
        {
            Entry entry = Add(new Entry());
            NamedState idle = Named("Idle");
            Connect(entry, idle, Always());
            ITransition empty = Connect(idle, Named("Moving"));
            ThrowingBuildState throwing = Add(new ThrowingBuildState());
            StopRecording();

            IReadOnlyList<StateMachineDiagnostic> diagnostics = _graph.Validate();

            AssertReported(diagnostics.ToList(), "has no conditions, so it never fires", isError: false, empty);
            AssertReported(diagnostics.ToList(), "threw InvalidOperationException: no config", isError: true, throwing);
            Assert.IsTrue(diagnostics.All(d => d.SubMachine == string.Empty), "Everything here is on the root canvas.");
        }

        // ---- Discovery and reimporting -------------------------------------------------------------

        [Test]
        public void BuiltIns_AreOfferedToEveryDerivedGraph()
        {
            foreach (System.Type builtIn in new[] { typeof(Entry), typeof(AnyState), typeof(AlwaysCondition) })
            {
                var attribute = (UseWithStateMachineAttribute)System.Attribute.GetCustomAttribute(builtIn, typeof(UseWithStateMachineAttribute));
                Assert.IsTrue(attribute.IsStateMachineTypeSupported(typeof(TestGraph)), builtIn.Name);
            }
        }

        [Test]
        public void CodeDependencyHash_CoversTheCodeThatBuildsAndRunsGraphs_AndIsStable()
        {
            UnityEngine.Hash128 hash = StateMachineCodeDependency.ComputeHash();

            Assert.IsTrue(hash.isValid);
            Assert.AreEqual(hash, StateMachineCodeDependency.ComputeHash(), "Unchanged code must not trigger reimports.");
            Assert.IsTrue(StateMachineCodeDependency.CoveredAssemblies().Contains(typeof(TestGraph).Assembly.GetName().Name),
                "An assembly with builders must be covered, or editing Build() would leave compiled assets stale.");
        }
    }
}
