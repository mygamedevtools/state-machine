using System.Linq;
using MyGameDevTools.StateMachine.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The host inspector's play-mode readout: which values it finds, and what it reads from a context.</summary>
    public class StateMachineReadoutTests
    {
        [Test]
        public void Values_AreTheContextsDeclaredValues_InDeclarationOrder()
        {
            string[] names = StateMachineReadout.Values(typeof(RecordingContext)).Select(value => value.Name).ToArray();

            Assert.That(names, Is.EqualTo(new[] { "IsAttacking", "Health", "Speed", "Stance" }));
        }

        sealed class ContextWithoutValues { }

        [Test]
        public void Values_AreEmpty_ForAContextWithoutValues()
        {
            Assert.That(StateMachineReadout.Values(typeof(ContextWithoutValues)), Is.Empty);
        }

        [Test]
        public void Values_AreEmpty_WhenTheDeclarationsAreInvalid()
        {
            // The test project declares OtherContext's values with a duplicate name. The graph reports it; the
            // inspector shows nothing rather than throw on every refresh.
            Assert.That(StateMachineReadout.Values(typeof(OtherContext)), Is.Empty);
        }

        [Test]
        public void Read_ReturnsEachValueAsItsDeclaredType()
        {
            var context = new RecordingContext { Health = 4, Speed = 2.5f, Stance = TestStance.Lunge };
            context.Flags.Add("attacking");
            var values = StateMachineReadout.Values(typeof(RecordingContext)).ToDictionary(value => value.Name);

            Assert.That(StateMachineReadout.Read(values["IsAttacking"], context), Is.EqualTo(true));
            Assert.That(StateMachineReadout.Read(values["Health"], context), Is.EqualTo(4));
            Assert.That(StateMachineReadout.Read(values["Speed"], context), Is.EqualTo(2.5f));
            Assert.That(StateMachineReadout.Read(values["Stance"], context), Is.EqualTo(TestStance.Lunge), "enums come back as their member, not the stored integer");
        }

        [Test]
        public void Read_SeesChangesToTheContext()
        {
            var context = new RecordingContext { Health = 10 };
            var health = StateMachineReadout.Values(typeof(RecordingContext)).First(value => value.Name == "Health");

            context.Health = 3;

            Assert.That(StateMachineReadout.Read(health, context), Is.EqualTo(3));
        }

        [Test]
        public void EveryHost_GetsTheReadoutInspector()
        {
            var gameObject = new GameObject("Host");
            gameObject.SetActive(false); // no Awake, so no graph is needed
            try
            {
                var host = gameObject.AddComponent<RecordingStateMachineHost>();
                var editor = UnityEditor.Editor.CreateEditor(host);
                try
                {
                    Assert.That(editor, Is.TypeOf<StateMachineHostEditor>());
                }
                finally
                {
                    Object.DestroyImmediate(editor);
                }
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }
    }
}
