using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The package's look: what it colors, what it dashes, and what it leaves alone.</summary>
    public class StateMachineStyleTests
    {
        const string Folder = "Assets/__StateMachineStyleTests";

        TestGraph _graph;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets", Folder.Substring("Assets/".Length));
            _graph = StateMachineDatabase.CreateStateMachine<TestGraph>($"{Folder}/{TestContext.CurrentContext.Test.MethodName}.{TestGraph.Extension}");
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(Folder);

        ITransition Connect(IState from, IState to, ICondition condition)
        {
            ITransition transition = _graph.Connect(from, to);
            ((IGroupCondition)transition.GetRule(0).RootCondition).Add(condition);
            return transition;
        }

        [Test]
        public void EntryAndAnyState_TakeTheirColors_AndPassThemToTheirTransitions()
        {
            _graph.UndoBeginRecordStateMachine("Build");
            var entry = new Entry();
            var any = new AnyState();
            var idle = new NamedState();
            var hurt = new NamedState();
            _graph.AddState(entry);
            _graph.AddState(any);
            _graph.AddState(idle);
            _graph.AddState(hurt);
            ITransition start = Connect(entry, idle, new AlwaysCondition());
            ITransition hit = Connect(any, hurt, new FlagConditionNode { Value = "hit" });
            ITransition recover = Connect(hurt, idle, new FlagConditionNode { Value = "recovered" });
            _graph.UndoEndRecordStateMachine();

            StateMachineStyle.Apply(_graph);

            Assert.AreEqual(StateMachineStyle.EntryColor, entry.DefaultColor);
            Assert.AreEqual(StateMachineStyle.AnyStateColor, any.DefaultColor);
            Assert.AreEqual(StateMachineStyle.StateColor, idle.DefaultColor);
            Assert.AreEqual(StateMachineStyle.EntryColor, start.LineColor);
            Assert.AreEqual(StateMachineStyle.AnyStateColor, hit.LineColor);
            Assert.AreEqual(StateMachineStyle.TransitionColor, recover.LineColor);
        }

        [Test]
        public void EntrysAlwaysFallback_IsDashed_AndAConditionalRuleIsNot()
        {
            _graph.UndoBeginRecordStateMachine("Build");
            var entry = new Entry();
            var idle = new NamedState();
            var jump = new NamedState();
            _graph.AddState(entry);
            _graph.AddState(idle);
            _graph.AddState(jump);
            ITransition fallback = Connect(entry, idle, new AlwaysCondition());
            ITransition conditional = Connect(idle, jump, new FlagConditionNode { Value = "jump" });
            _graph.UndoEndRecordStateMachine();

            StateMachineStyle.Apply(_graph);

            Assert.IsTrue(fallback.IsDashed);
            Assert.IsFalse(conditional.IsDashed);
        }

        [Test]
        public void AStatesOwnDefaultColor_IsLeftAlone()
        {
            _graph.UndoBeginRecordStateMachine("Build");
            var custom = new NamedState();
            _graph.AddState(custom);
            _graph.UndoEndRecordStateMachine();
            custom.DefaultColor = Color.magenta;

            StateMachineStyle.Apply(_graph);

            Assert.AreEqual(Color.magenta, custom.DefaultColor, "A game's own color for its state wins over the package's.");
        }
    }
}
