using System.Collections.Generic;
using System.Linq;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Blackboard variables authored in a graph, bound by name to <see cref="RecordingValues"/>.</summary>
    public class ContextValueBindingTests
    {
        const string Folder = "Assets/__StateMachineValueTests";

        TestGraph _graph;
        string _path;
        bool _recording;
        NamedState _idle;
        NamedState _next;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Folder.Substring("Assets/".Length));

            _path = $"{Folder}/{TestContext.CurrentContext.Test.MethodName}.{TestGraph.Extension}";
            _graph = StateMachineDatabase.CreateStateMachine<TestGraph>(_path);
            _graph.UndoBeginRecordStateMachine("Build test graph");
            _recording = true;

            var entry = new Entry();
            _graph.AddState(entry);
            _idle = new NamedState();
            _graph.AddState(_idle);
            _idle.GetOptionByName(NamedState.NameOption).TrySetValue("Idle");
            _next = new NamedState();
            _graph.AddState(_next);
            _next.GetOptionByName(NamedState.NameOption).TrySetValue("Next");
            ((IGroupCondition)_graph.Connect(entry, _idle).GetRule(0).RootCondition).Add(new AlwaysCondition());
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

        ICondition Compare(IVariable variable, object operand, ConditionComparison comparison)
        {
            ICondition condition = Condition.CreateVariableCondition(variable, operand, comparison);
            ((IGroupCondition)_graph.Connect(_idle, _next).GetRule(0).RootCondition).Add(condition);
            return condition;
        }

        bool FiresWith(RecordingContext context)
        {
            StopRecording();
            StateMachineDatabase.SaveStateMachine(_graph);
            AssetDatabase.ImportAsset(_path, ImportAssetOptions.ForceUpdate);
            var asset = (StateMachineAsset)AssetDatabase.LoadMainAssetAtPath(_path);
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            machine.Tick(1);
            return machine.ActiveState == 1;
        }

        List<StateMachineCompiler.Diagnostic> Diagnose()
        {
            var diagnostics = new List<StateMachineCompiler.Diagnostic>();
            StateMachineCompiler.Compile(_graph, invokeBuilders: false, diagnostics);
            return diagnostics;
        }

        [Test]
        public void TheBlackboard_OffersExactlyTheValueTypes()
        {
            CollectionAssert.AreEquivalent(
                new[] { typeof(bool), typeof(int), typeof(float), typeof(TestStance) },
                _graph.AvailableVariableTypes);
        }

        [Test]
        public void IntVariable_BindsToItsValue()
        {
            Compare(_graph.CreateVariable("Health", 0), 0, ConditionComparison.LessOrEqual);

            Assert.IsFalse(FiresWith(new RecordingContext { Health = 5 }));
        }

        [Test]
        public void IntVariable_FiresWhenTheComparisonHolds()
        {
            Compare(_graph.CreateVariable("Health", 0), 0, ConditionComparison.LessOrEqual);

            Assert.IsTrue(FiresWith(new RecordingContext { Health = 0 }));
        }

        [Test]
        public void BoolAndFloatVariables_Bind()
        {
            ICondition attacking = Condition.CreateVariableCondition(_graph.CreateVariable("IsAttacking", false), true, ConditionComparison.Equal);
            ICondition fast = Condition.CreateVariableCondition(_graph.CreateVariable("Speed", 0f), 2.5f, ConditionComparison.Greater);
            var root = (IGroupCondition)_graph.Connect(_idle, _next).GetRule(0).RootCondition;
            root.Add(attacking);
            root.Add(fast);
            var context = new RecordingContext { Speed = 3f };
            context.Flags.Add("attacking");

            Assert.IsTrue(FiresWith(context));
        }

        [Test]
        public void EnumVariable_BindsThroughTheToolkitsStoredInteger()
        {
            Compare(_graph.CreateVariable("Stance", TestStance.Idle), TestStance.Lunge, ConditionComparison.Equal);

            Assert.IsTrue(FiresWith(new RecordingContext { Stance = TestStance.Lunge }));
        }

        [Test]
        public void EnumOperand_CanStillBeRead_FromTheToolkitsInternalType()
        {
            // The one place the package reads a Graph Toolkit internal. If a toolkit update renames it, this fails
            // here, by name, instead of enum comparisons silently breaking.
            var condition = (IVariableCondition)Condition.CreateVariableCondition(_graph.CreateVariable("Stance", TestStance.Idle), TestStance.Lunge, ConditionComparison.Equal);

            Assert.IsTrue(ContextValueBinding.TryGetEnumInt(condition.Value, out int value),
                $"Couldn't read the enum operand from {condition.Value?.GetType().FullName}.");
            Assert.AreEqual((int)TestStance.Lunge, value);
        }

        [Test]
        public void AVariableThatIsntAValue_IsReported()
        {
            Compare(_graph.CreateVariable("Mana", 0), 3, ConditionComparison.Equal);

            List<StateMachineCompiler.Diagnostic> diagnostics = Diagnose();
            Assert.IsTrue(diagnostics.Any(d => d.Message.Contains("'Mana' isn't a value of RecordingValues")), string.Join("\n", diagnostics));
        }

        [Test]
        public void AVariableOfTheWrongType_IsReported()
        {
            Compare(_graph.CreateVariable("Health", 0f), 3f, ConditionComparison.Equal);

            List<StateMachineCompiler.Diagnostic> diagnostics = Diagnose();
            Assert.IsTrue(diagnostics.Any(d => d.Message.Contains("declares it as a Int32")), string.Join("\n", diagnostics));
        }

        [Test]
        public void AddContextValues_CreatesOnlyTheMissingVariables()
        {
            _graph.CreateVariable("Health", 0);

            StateMachineCanvasMenu.AddMissing(_graph);

            CollectionAssert.AreEquivalent(new[] { "Health", "IsAttacking", "Speed", "Stance" }, _graph.GetVariables().Select(v => v.Name));
            Assert.AreEqual(typeof(TestStance), _graph.GetVariables().Single(v => v.Name == "Stance").DataType);
            CollectionAssert.IsEmpty(StateMachineCanvasMenu.Missing(_graph));
        }
    }
}
