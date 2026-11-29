using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyGameDevTools.StateMachine.Tests
{
    /// <summary>The properties only a running player loop can prove.</summary>
    public class StateMachineDriverPlayModeTests
    {
        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
            {
                if (created != null)
                    Object.Destroy(created);
            }

            _created.Clear();
        }

        StateMachineAsset LogAsset()
        {
            var builder = new StateMachineAssetBuilder();
            builder.SetFallback(StateMachineAssetBuilder.Entry, builder.AddState("Log", new LogState()));
            StateMachineAsset asset = builder.Build("Play Mode Test");
            _created.Add(asset);
            return asset;
        }

        LogStateMachineHost SpawnHost(List<string> log)
        {
            var go = new GameObject("Host");
            _created.Add(go);
            go.SetActive(false);
            var host = go.AddComponent<LogStateMachineHost>();
            host.Log = log;
            host.StateMachine = LogAsset();
            go.SetActive(true);
            return host;
        }

        [Test]
        public void InstallsItself_WithNoSceneObject()
        {
            Assert.IsTrue(StateMachineDriver.IsInstalled);
        }

        [UnityTest]
        public IEnumerator DefaultClock_AdvancesOncePerFixedStep()
        {
            yield return new WaitForFixedUpdate();
            uint start = StateMachineDriver.Clock.Tick;

            for (int step = 1; step <= 5; step++)
            {
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(start + (uint)step, StateMachineDriver.Clock.Tick, $"After {step} fixed steps.");
            }
        }

        [UnityTest]
        public IEnumerator Machines_TickAfterScriptsFixedUpdate_InTheSameStep()
        {
            // Fixed-input rule 5: a writer in FixedUpdate runs before its readers in the same step.
            var log = new List<string>();
            var writer = new GameObject("Writer").AddComponent<FixedStepWriter>();
            _created.Add(writer.gameObject);
            writer.Log = log;
            SpawnHost(log);

            for (int i = 0; i < 6; i++)
                yield return new WaitForFixedUpdate();

            int checkedSteps = 0;
            for (int i = 0; i < log.Count; i++)
            {
                if (!log[i].StartsWith("machine "))
                    continue;

                string tick = log[i].Substring("machine ".Length);
                int writerIndex = log.IndexOf($"writer {tick}");
                Assert.GreaterOrEqual(writerIndex, 0, $"The writer saw no step {tick}. Log: {string.Join(", ", log)}");
                Assert.Less(writerIndex, i, $"Step {tick}: the machine ran before the writer. Log: {string.Join(", ", log)}");
                checkedSteps++;
            }

            Assert.GreaterOrEqual(checkedSteps, 4);
        }

        [UnityTest]
        public IEnumerator Host_StartsWhileEnabled_AndExitsWhenDisabled()
        {
            var log = new List<string>();
            LogStateMachineHost host = SpawnHost(log);

            Assert.IsTrue(host.Machine.IsRunning);
            Assert.IsTrue(host.Machine.IsRegistered);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(log.Exists(entry => entry.StartsWith("machine ")));

            host.enabled = false;

            Assert.AreEqual("exit next -1", log[log.Count - 1]);
            Assert.IsFalse(host.Machine.IsRunning);
            Assert.IsFalse(host.Machine.IsRegistered);
        }
    }
}
