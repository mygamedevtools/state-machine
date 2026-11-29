using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>D5's overlap report, and the bookkeeping live highlighting reads.</summary>
    public class DiagnosticsTests
    {
        StateMachineAssetBuilder _builder;
        StateMachineAsset _asset;
        RecordingContext _context;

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
                Object.DestroyImmediate(_asset);
        }

        RuntimeStateMachine<RecordingContext> Run()
        {
            _asset = _builder.Build("Overlap Test");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context) { Owner = "Player" };
            machine.Start(0);
            machine.Tick(0);
            return machine;
        }

        [Test]
        public void SiblingsThatBothPass_AreReportedByName_OncePerPair()
        {
            int attack = _builder.AddState("Attack", new RecordingState("Attack"));
            int combo = _builder.AddState("Combo", new RecordingState("Combo"));
            int again = _builder.AddState("Again", new RecordingState("Again"));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, attack);
            _builder.AddRule(attack, combo, _builder.And(_builder.Condition(new FlagCondition("attack"))));
            _builder.AddRule(attack, again, _builder.And(_builder.Condition(new FlagCondition("attack"))));
            _builder.AddRule(combo, attack, _builder.And(_builder.Condition(new FlagCondition("attack"))));
            _context.Flags.Add("attack");
            RuntimeStateMachine<RecordingContext> machine = Run();

            LogAssert.Expect(LogType.Warning, new Regex(
                @"'Overlap Test' on 'Player': 'Attack → Combo' and 'Attack → Again' both passed at tick 1; 'Attack → Combo' was taken because it was created first\."));
            machine.Tick(1); // Attack → Combo, reported
            machine.Tick(2); // Combo → Attack
            machine.Tick(3); // Attack → Combo again, already reported

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void RulesLeadingToTheSameState_DontOverlap()
        {
            int idle = _builder.AddState("Idle", new RecordingState("Idle"));
            int moving = _builder.AddState("Moving", new RecordingState("Moving"));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle);
            _builder.AddRule(idle, moving, _builder.And(_builder.Condition(new FlagCondition("go"))));
            _builder.AddRule(idle, moving, _builder.And(_builder.Condition(new FlagCondition("go"))));
            _context.Flags.Add("go");
            RuntimeStateMachine<RecordingContext> machine = Run();

            machine.Tick(1);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void AFallback_NeverOverlaps()
        {
            int skill = _builder.AddState("Skill", new RecordingState("Skill"));
            int dash = _builder.AddState("Dash", new RecordingState("Dash"));
            int stomp = _builder.AddState("Stomp", new RecordingState("Stomp"));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, skill);
            _builder.AddRule(skill, dash, _builder.And(_builder.Condition(new FlagCondition("dash"))));
            _builder.SetFallback(skill, stomp);
            _context.Flags.Add("dash");
            RuntimeStateMachine<RecordingContext> machine = Run();

            machine.Tick(1);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TheLastTransitionTaken_IsRecorded_ForRulesAndFallbacks()
        {
            var entryFallback = new Hash128(1, 0, 0, 0);
            var leaveRule = new Hash128(2, 0, 0, 0);
            var backFallback = new Hash128(3, 0, 0, 0);
            int idle = _builder.AddState("Idle", new RecordingState("Idle"));
            int moving = _builder.AddState("Moving", new RecordingState("Moving"));
            _builder.SetFallback(StateMachineAssetBuilder.Entry, idle, entryFallback);
            _builder.AddRule(idle, moving, _builder.And(_builder.Condition(new FlagCondition("go"))), transitionId: leaveRule);
            _builder.SetFallback(moving, idle, backFallback);
            _asset = _builder.Build("Transition Ids");
            var machine = new RuntimeStateMachine<RecordingContext>(_asset, _context);

            machine.Start(0);
            Assert.AreEqual(entryFallback, machine.LastTransitionId);

            machine.Tick(0);
            _context.Flags.Add("go");
            machine.Tick(1);
            Assert.AreEqual(leaveRule, machine.LastTransitionId);

            _context.Flags.Clear();
            machine.Tick(2);
            Assert.AreEqual(backFallback, machine.LastTransitionId);
        }
    }
}
