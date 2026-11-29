using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Ticks In State vs Variable: a state's duration read from the context, so it can differ per character.</summary>
    public class TicksInStateVariableTests
    {
        const string Folder = "Assets/__StateMachineTicksVsVariableTests";

        StateMachineAsset _asset;

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
                Object.DestroyImmediate(_asset);
            AssetDatabase.DeleteAsset(Folder);
        }

        // ---- Runtime --------------------------------------------------------------------------------

        /// <summary>A state with no callbacks, so allocation checks measure only the machine.</summary>
        sealed class QuietState : RuntimeState<RecordingContext> { }

        /// <summary>Idle → Next on "Ticks In State (comparison) Health", Health being RecordingValues' int value.</summary>
        RuntimeStateMachine<RecordingContext> Machine(RecordingContext context, ValueComparison comparison, bool quiet = false)
        {
            var b = new StateMachineAssetBuilder { Values = new RecordingValues() };
            int idle = b.AddState("Idle", quiet ? new QuietState() : (RuntimeState)new RecordingState("Idle"));
            int next = b.AddState("Next", quiet ? new QuietState() : (RuntimeState)new RecordingState("Next"));
            b.SetFallback(StateMachineAssetBuilder.Entry, idle);
            b.AddRule(idle, next, b.And(b.TicksInState(comparison, "Health")));
            _asset = b.Build("Ticks vs Value");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, context);
            machine.Start(0);
            return machine;
        }

        [Test]
        public void LeavesAfterThisCharactersOwnDuration()
        {
            var context = new RecordingContext { Health = 3 };
            RuntimeStateMachine<RecordingContext> machine = Machine(context, ValueComparison.GreaterOrEqual);

            for (uint tick = 0; tick <= 2; tick++)
            {
                machine.Tick(tick);
                Assert.AreEqual(0, machine.ActiveState, $"Still idle at tick {tick}.");
            }

            machine.Tick(3);
            Assert.AreEqual(1, machine.ActiveState, "Left once it had run for the context's 3 ticks.");
        }

        [Test]
        public void ReadsTheValueOnEveryEvaluation()
        {
            var context = new RecordingContext { Health = 10 };
            RuntimeStateMachine<RecordingContext> machine = Machine(context, ValueComparison.GreaterOrEqual);
            machine.Tick(0);
            machine.Tick(1);
            Assert.AreEqual(0, machine.ActiveState);

            context.Health = 2;
            machine.Tick(2);
            Assert.AreEqual(1, machine.ActiveState, "A value changed mid-state applies on the next evaluation.");
        }

        [Test]
        public void ANegativeValue_ComparesAsLessThanAnyTicks()
        {
            var context = new RecordingContext { Health = -1 };
            RuntimeStateMachine<RecordingContext> machine = Machine(context, ValueComparison.Less);
            for (uint tick = 0; tick < 5; tick++)
                machine.Tick(tick);

            Assert.AreEqual(0, machine.ActiveState, "Ticks In State < -1 never passes; the value doesn't wrap to a huge number.");
        }

        [Test]
        public void Evaluating_AllocatesNothing()
        {
            var context = new RecordingContext { Health = int.MaxValue };
            RuntimeStateMachine<RecordingContext> machine = Machine(context, ValueComparison.GreaterOrEqual, quiet: true);
            machine.Tick(0);
            uint tick = 1;

            Assert.That(() => { for (int i = 0; i < 100; i++) machine.Tick(tick++); }, Is.Not.AllocatingGCMemory());
        }

        // ---- Authoring ------------------------------------------------------------------------------

        sealed class Authored
        {
            public TestGraph Graph;
            public string Path;
            public ITransitionRule Rule;

            /// <summary>The rule's first condition, looked up again by state name: undo replaces the graph's objects.</summary>
            public TicksInStateVariableCondition CurrentCondition()
            {
                IState Named(string name) => Graph.GetStates().OfType<NamedState>().Single(s => s.Option<string>(NamedState.NameOption) == name);
                return (TicksInStateVariableCondition)((IGroupCondition)Graph.GetTransitions(Named("Idle"), Named("Next")).First().GetRule(0).RootCondition).Get(0);
            }
        }

        static Authored Author(string name)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Folder.Substring("Assets/".Length));

            var authored = new Authored { Path = $"{Folder}/{name}.{TestGraph.Extension}" };
            authored.Graph = StateMachineDatabase.CreateStateMachine<TestGraph>(authored.Path);
            authored.Graph.UndoBeginRecordStateMachine("Build test graph");
            var entry = new Entry();
            authored.Graph.AddState(entry);
            var idle = new NamedState();
            authored.Graph.AddState(idle);
            idle.GetOptionByName(NamedState.NameOption).TrySetValue("Idle");
            var next = new NamedState();
            authored.Graph.AddState(next);
            next.GetOptionByName(NamedState.NameOption).TrySetValue("Next");
            ((IGroupCondition)authored.Graph.Connect(entry, idle).GetRule(0).RootCondition).Add(new AlwaysCondition());
            authored.Rule = authored.Graph.Connect(idle, next).GetRule(0);
            authored.Graph.UndoEndRecordStateMachine();
            return authored;
        }

        static TicksInStateVariableCondition AddCondition(Authored authored, IVariable variable, ConditionComparison comparison)
        {
            var condition = new TicksInStateVariableCondition { Value = variable?.ID ?? default };
            authored.Graph.UndoBeginRecordStateMachine("Add condition");
            ((IGroupCondition)authored.Rule.RootCondition).Add(condition);
            authored.Graph.UndoEndRecordStateMachine();

            // Condition<T>.Comparison is read-only from code; set it the way its dropdown does.
            FieldInfo field = typeof(Condition).GetField("m_Implementation", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Graph Toolkit's Condition no longer has m_Implementation; update this test helper.");
            object implementation = field.GetValue(condition);
            implementation.GetType().GetProperty("Comparison").SetValue(implementation, comparison);
            return condition;
        }

        static RuntimeStateMachine<RecordingContext> Import(Authored authored, RecordingContext context)
        {
            StateMachineDatabase.SaveStateMachine(authored.Graph);
            AssetDatabase.ImportAsset(authored.Path, ImportAssetOptions.ForceUpdate);
            var asset = (StateMachineAsset)AssetDatabase.LoadMainAssetAtPath(authored.Path);
            var machine = new RuntimeStateMachine<RecordingContext>(asset, context);
            machine.Start(0);
            machine.Tick(0);
            return machine;
        }

        static List<StateMachineCompiler.Diagnostic> Diagnose(Authored authored)
        {
            var diagnostics = new List<StateMachineCompiler.Diagnostic>();
            StateMachineCompiler.Compile(authored.Graph, invokeBuilders: false, diagnostics);
            return diagnostics;
        }

        static void AssertReports(Authored authored, string expected)
        {
            List<StateMachineCompiler.Diagnostic> diagnostics = Diagnose(authored);
            Assert.IsTrue(diagnostics.Any(d => d.Message.Contains(expected)), $"Expected '{expected}' in:\n" + string.Join("\n", diagnostics.Select(d => d.Message)));
        }

        [Test]
        public void AGraphCondition_CompilesAndReadsTheVariablesValue()
        {
            Authored authored = Author(nameof(AGraphCondition_CompilesAndReadsTheVariablesValue));
            AddCondition(authored, authored.Graph.CreateVariable("Health", 0), ConditionComparison.GreaterOrEqual);
            Assert.IsEmpty(Diagnose(authored).Select(d => d.Message));

            RuntimeStateMachine<RecordingContext> machine = Import(authored, new RecordingContext { Health = 2 });
            machine.Tick(1);
            Assert.AreEqual(0, machine.ActiveState, "One tick in, short of Health = 2.");
            machine.Tick(2);
            Assert.AreEqual(1, machine.ActiveState);
        }

        [Test]
        public void TheComparisonChosen_IsTheOneCompiled()
        {
            // With the value at 0, ≥ passes on the first evaluation and = never does: one tick in is already past 0.
            Authored authored = Author(nameof(TheComparisonChosen_IsTheOneCompiled));
            AddCondition(authored, authored.Graph.CreateVariable("Health", 0), ConditionComparison.GreaterOrEqual);

            RuntimeStateMachine<RecordingContext> machine = Import(authored, new RecordingContext { Health = 0 });
            machine.Tick(1);

            Assert.AreEqual(1, machine.ActiveState);
        }

        [Test]
        public void RenamingTheVariable_KeepsTheConditionAttached()
        {
            // Created under a name RecordingValues doesn't declare, then renamed to one it does: the condition
            // follows the variable by ID, and the variable binds under its new name.
            Authored authored = Author(nameof(RenamingTheVariable_KeepsTheConditionAttached));
            IVariable variable = authored.Graph.CreateVariable("Mana", 0);
            AddCondition(authored, variable, ConditionComparison.GreaterOrEqual);
            AssertReports(authored, "'Mana' isn't an int value of RecordingValues");

            authored.Graph.UndoBeginRecordStateMachine("Rename");
            variable.Name = "Health";
            authored.Graph.UndoEndRecordStateMachine();

            Assert.IsEmpty(Diagnose(authored).Select(d => d.Message));
            RuntimeStateMachine<RecordingContext> machine = Import(authored, new RecordingContext { Health = 1 });
            machine.Tick(1);
            Assert.AreEqual(1, machine.ActiveState);
        }

        [Test]
        public void TheDropdown_OffersEveryComparison()
        {
            // Graph Toolkit derives the choices from the value type, which here is a variable's ID.
            PropertyInfo supported = typeof(Condition<Hash128>).GetProperty("SupportedComparisons", BindingFlags.Instance | BindingFlags.NonPublic);
            var comparisons = (IReadOnlyList<ConditionComparison>)supported.GetValue(new TicksInStateVariableCondition());

            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(ConditionComparison)), comparisons);
        }

        [Test]
        public void NoVariable_IsReported()
        {
            Authored authored = Author(nameof(NoVariable_IsReported));
            AddCondition(authored, null, ConditionComparison.GreaterOrEqual);

            AssertReports(authored, "has no variable");
        }

        [Test]
        public void ADeletedVariable_IsReported()
        {
            Authored authored = Author(nameof(ADeletedVariable_IsReported));
            IVariable variable = authored.Graph.CreateVariable("Health", 0);
            AddCondition(authored, variable, ConditionComparison.GreaterOrEqual);
            authored.Graph.UndoBeginRecordStateMachine("Delete");
            authored.Graph.RemoveVariable(variable, false);
            authored.Graph.UndoEndRecordStateMachine();

            AssertReports(authored, "a variable that was deleted");
        }

        [Test]
        public void AVariableThatIsNoLongerAnInt_IsReported()
        {
            Authored authored = Author(nameof(AVariableThatIsNoLongerAnInt_IsReported));
            IVariable variable = authored.Graph.CreateVariable("Health", 0);
            AddCondition(authored, variable, ConditionComparison.GreaterOrEqual);
            authored.Graph.UndoBeginRecordStateMachine("Retype");
            variable.DataType = typeof(float);
            authored.Graph.UndoEndRecordStateMachine();

            AssertReports(authored, "which is now a Single; it needs an int");
        }

        [Test]
        public void AnIntVariableThatIsntAContextValue_IsReported()
        {
            Authored authored = Author(nameof(AnIntVariableThatIsntAContextValue_IsReported));
            AddCondition(authored, authored.Graph.CreateVariable("Mana", 0), ConditionComparison.GreaterOrEqual);

            AssertReports(authored, "'Mana' isn't an int value of RecordingValues");
        }

        sealed class FakeConditionView : IConditionView
        {
            public VisualElement Root { get; } = new VisualElement();
        }

        [Test]
        public void TheRow_OffersIntVariables_AndWritesTheChosenOnesId()
        {
            Authored authored = Author(nameof(TheRow_OffersIntVariables_AndWritesTheChosenOnesId));
            IVariable health = authored.Graph.CreateVariable("Health", 0);
            IVariable armor = authored.Graph.CreateVariable("Armor", 0);
            authored.Graph.CreateVariable("Speed", 0f);
            TicksInStateVariableCondition condition = AddCondition(authored, health, ConditionComparison.GreaterOrEqual);

            // Graph Toolkit creates and initializes the row itself; Initialize is an explicit interface member.
            var view = new TicksInStateVariableConditionView();
            System.Type userView = typeof(ConditionView<TicksInStateVariableCondition>).GetInterfaces().Single(i => i.Name == "IUserConditionView");
            userView.GetMethod("Initialize").Invoke(view, new object[] { condition, new FakeConditionView() });
            view.OnViewBuilt();

            CollectionAssert.AreEqual(new[] { "Armor", "Health" }, view.Field.choices, "Only int variables, in name order.");
            Assert.AreEqual("Health", view.Field.value, "Shows the referenced variable's current name.");

            // The dropdown's change event calls Pick; events need a panel, which this detached row doesn't have.
            Undo.IncrementCurrentGroup();   // so the undo below takes back only the pick
            view.Pick(0);
            Assert.AreEqual(armor.ID, condition.Value, "Picking a variable stores its ID.");

            Undo.PerformUndo();
            Assert.AreEqual(health.ID, authored.CurrentCondition().Value, "Picking a variable can be undone.");
        }

        [Test]
        public void TheRow_FollowsARename()
        {
            Authored authored = Author(nameof(TheRow_FollowsARename));
            IVariable health = authored.Graph.CreateVariable("Health", 0);
            TicksInStateVariableCondition condition = AddCondition(authored, health, ConditionComparison.GreaterOrEqual);
            var view = new TicksInStateVariableConditionView();
            System.Type userView = typeof(ConditionView<TicksInStateVariableCondition>).GetInterfaces().Single(i => i.Name == "IUserConditionView");
            userView.GetMethod("Initialize").Invoke(view, new object[] { condition, new FakeConditionView() });
            view.OnViewBuilt();

            authored.Graph.UndoBeginRecordStateMachine("Rename");
            health.Name = "Vitality";
            authored.Graph.UndoEndRecordStateMachine();
            view.Refresh();   // scheduled every 250 ms while the row is in a panel

            Assert.AreEqual("Vitality", view.Field.value);
            CollectionAssert.AreEqual(new[] { "Vitality" }, view.Field.choices);
            Assert.AreEqual(health.ID, condition.Value, "Still the same variable.");
        }

        [Test]
        public void TheRow_ShowsMissing_WhenTheVariableIsDeleted()
        {
            Authored authored = Author(nameof(TheRow_ShowsMissing_WhenTheVariableIsDeleted));
            IVariable health = authored.Graph.CreateVariable("Health", 0);
            TicksInStateVariableCondition condition = AddCondition(authored, health, ConditionComparison.GreaterOrEqual);
            authored.Graph.UndoBeginRecordStateMachine("Delete");
            authored.Graph.RemoveVariable(health, false);
            authored.Graph.UndoEndRecordStateMachine();

            var view = new TicksInStateVariableConditionView();
            System.Type userView = typeof(ConditionView<TicksInStateVariableCondition>).GetInterfaces().Single(i => i.Name == "IUserConditionView");
            userView.GetMethod("Initialize").Invoke(view, new object[] { condition, new FakeConditionView() });
            view.OnViewBuilt();

            Assert.AreEqual(TicksInStateVariableConditionView.Missing, view.Field.value);
        }

        [Test]
        public void TheAddConditionMenu_OffersEachIntVariable_AndAddsTheCondition()
        {
            Authored authored = Author(nameof(TheAddConditionMenu_OffersEachIntVariable_AndAddsTheCondition));
            authored.Graph.CreateVariable("Health", 0);
            authored.Graph.CreateVariable("Speed", 0f);
            authored.Graph.CreateVariable("IsAttacking", false);
            var menu = new DropdownMenu();
            // Graph Toolkit builds this context itself; its constructor isn't public.
            ConstructorInfo constructor = typeof(ConditionMenuContext)
                .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SingleOrDefault(c => c.GetParameters().Length == 6);
            Assert.IsNotNull(constructor, "ConditionMenuContext's constructor changed; update this test.");
            var context = (ConditionMenuContext)constructor.Invoke(new object[] { authored.Graph, authored.Rule.Transition, authored.Rule, null, Vector2.zero, menu });

            MethodInfo addEntries = typeof(TicksInStateVariableCondition).GetMethod("AddEntries", BindingFlags.Static | BindingFlags.NonPublic);
            addEntries.Invoke(null, new object[] { context });
            List<DropdownMenuAction> actions = menu.MenuItems().OfType<DropdownMenuAction>().ToList();

            CollectionAssert.AreEqual(new[] { "Ticks In State vs/Health" }, actions.Select(a => a.name), "Only int variables are offered.");
            actions[0].Execute();
            var root = (IGroupCondition)authored.Rule.RootCondition;
            Assert.AreEqual(1, root.Count);
            Assert.AreEqual(authored.Graph.GetVariables().Single(v => v.Name == "Health").ID, ((TicksInStateVariableCondition)root.Get(0)).Value);
        }
    }
}
