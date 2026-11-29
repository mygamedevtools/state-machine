using System;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>Value leaves: Blackboard variable comparisons evaluated through the context's declared getters.</summary>
    public class ContextValueTests
    {
        StateMachineAssetBuilder _builder;
        StateMachineAsset _asset;
        RecordingContext _context;
        int _idle;
        int _next;

        [SetUp]
        public void SetUp()
        {
            _builder = new StateMachineAssetBuilder { Values = new RecordingValues() };
            _context = new RecordingContext();
            _idle = _builder.AddState("Idle", new RecordingState("Idle"));
            _next = _builder.AddState("Next", new RecordingState("Next"));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, _idle);
        }

        [TearDown]
        public void TearDown()
        {
            if (_asset != null)
                UnityEngine.Object.DestroyImmediate(_asset);
        }

        /// <summary>Whether a rule made of this one leaf fires.</summary>
        bool Fires(int leaf)
        {
            _builder.AddRule(_idle, _next, _builder.And(leaf));
            _asset = _builder.Build("Values");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);
            machine.Start(0);
            machine.Tick(0);
            machine.Tick(1);
            return machine.ActiveState == _next;
        }

        [TestCase((int)ValueComparison.Equal, true, true)]
        [TestCase((int)ValueComparison.Equal, false, false)]
        [TestCase((int)ValueComparison.NotEqual, false, true)]
        public void Bool(int comparison, bool operand, bool expected)
        {
            _context.Flags.Add("attacking");
            Assert.AreEqual(expected, Fires(_builder.Value("IsAttacking", ContextValueKind.Bool, (ValueComparison)comparison, intOperand: operand ? 1 : 0)));
        }

        [TestCase((int)ValueComparison.Equal, 10, true)]
        [TestCase((int)ValueComparison.NotEqual, 10, false)]
        [TestCase((int)ValueComparison.Less, 11, true)]
        [TestCase((int)ValueComparison.LessOrEqual, 10, true)]
        [TestCase((int)ValueComparison.Greater, 9, true)]
        [TestCase((int)ValueComparison.GreaterOrEqual, 11, false)]
        public void Int(int comparison, int operand, bool expected)
        {
            Assert.AreEqual(expected, Fires(_builder.Value("Health", ContextValueKind.Int, (ValueComparison)comparison, intOperand: operand)));
        }

        [TestCase((int)ValueComparison.Greater, 2.5f, true)]
        [TestCase((int)ValueComparison.Less, 2.5f, false)]
        public void Float(int comparison, float operand, bool expected)
        {
            _context.Speed = 3f;
            Assert.AreEqual(expected, Fires(_builder.Value("Speed", ContextValueKind.Float, (ValueComparison)comparison, floatOperand: operand)));
        }

        [Test]
        public void Enum_IsComparedByItsUnderlyingInteger()
        {
            _context.Stance = TestStance.Lunge;
            Assert.IsTrue(Fires(_builder.Value("Stance", ContextValueKind.Int, ValueComparison.Equal, intOperand: 7)));
        }

        [Test]
        public void AValueWithNoDeclaration_FailsWhenTheMachineIsCreated_NamingIt()
        {
            _builder.AddRule(_idle, _next, _builder.And(_builder.Value("Mana", ContextValueKind.Int, ValueComparison.Equal)));
            _asset = _builder.Build("Missing Value");

            var exception = Assert.Throws<InvalidOperationException>(() => new RuntimeStateMachine<RecordingContext>(_asset, _context));
            StringAssert.Contains("'Mana'", exception.Message);
        }

        [Test]
        public void AValueOfTheWrongKind_FailsWhenTheMachineIsCreated()
        {
            _builder.AddRule(_idle, _next, _builder.And(_builder.Value("Health", ContextValueKind.Float, ValueComparison.Equal)));
            _asset = _builder.Build("Wrong Kind");

            Assert.Throws<InvalidOperationException>(() => new RuntimeStateMachine<RecordingContext>(_asset, _context));
        }

        [Test]
        public void ValueLeavesWithoutContextValues_FailWhenTheMachineIsCreated()
        {
            _builder.Values = null;
            _builder.AddRule(_idle, _next, _builder.And(_builder.Value("Health", ContextValueKind.Int, ValueComparison.Equal)));
            _asset = _builder.Build("No Values");

            var exception = Assert.Throws<InvalidOperationException>(() => new RuntimeStateMachine<RecordingContext>(_asset, _context));
            StringAssert.Contains("ContextValues<RecordingContext>", exception.Message);
        }

        [Test]
        public void ValueLeaves_AllocateNothing()
        {
            _builder = new StateMachineAssetBuilder { Values = new RecordingValues() };
            _idle = _builder.AddState("Idle", new QuietState());
            _next = _builder.AddState("Next", new QuietState());
            _builder.SetFallback(StateMachineAssetBuilder.Entry, _idle);
            _builder.AddRule(_idle, _next, _builder.And(
                _builder.Value("Health", ContextValueKind.Int, ValueComparison.Less, intOperand: 0),
                _builder.Value("Speed", ContextValueKind.Float, ValueComparison.Greater, floatOperand: 1f),
                _builder.Value("Stance", ContextValueKind.Int, ValueComparison.Equal, intOperand: 1),
                _builder.Value("IsAttacking", ContextValueKind.Bool, ValueComparison.Equal, intOperand: 1)));
            _builder.AddRule(_next, _idle, _builder.And(_builder.Value("Health", ContextValueKind.Int, ValueComparison.Less, intOperand: 0))); // back and forth every tick
            _context.Health = -1;
            _context.Speed = 2f;
            _context.Stance = TestStance.Guard;
            _context.Flags.Add("attacking");
            _asset = _builder.Build("Allocation");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);
            machine.Start(0);
            machine.Tick(0);
            uint tick = 1;

            Assert.That(() =>
            {
                for (int i = 0; i < 50; i++)
                    machine.Tick(tick++);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void DuplicateValueNames_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => _ = new DuplicateValues().Definitions);
        }

        [Serializable]
        sealed class QuietState : RuntimeState<RecordingContext> { }

        [Serializable]
        sealed class DuplicateValues : ContextValues<OtherContext> // not RecordingContext: graphs expect exactly one values class per context
        {
            protected override void Define(Builder b)
            {
                b.Int("Health", c => 1);
                b.Int("Health", c => 2);
            }
        }
    }
}
