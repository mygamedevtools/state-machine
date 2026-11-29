using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using FixedUpdatePhase = UnityEngine.PlayerLoop.FixedUpdate;
using UpdatePhase = UnityEngine.PlayerLoop.Update;

namespace MyGameDevTools.StateMachine
{
    /// <summary>Ticks every registered state machine from the player loop, in one pass per step.</summary>
    /// <remarks>
    /// <para>
    /// The driver installs itself, so there is no component to add and no script execution order to get right. It
    /// ticks machines right after scripts' <c>FixedUpdate</c> and before the physics step: whatever wrote input in
    /// <c>FixedUpdate</c> has run by the time a machine reads it, and whatever a state sets is simulated by physics
    /// in the same step. It calls <c>OnFrame</c> right after scripts' <c>Update</c>.
    /// </para>
    /// <para>
    /// One loop over every machine replaces a <c>FixedUpdate</c> per character. Registering and unregistering
    /// allocate nothing once the registry has grown to its working size, and the order machines tick in is
    /// unspecified.
    /// </para>
    /// </remarks>
    [NoAutoStaticsCleanup] // reset explicitly on entering play mode, below
    public static partial class StateMachineDriver
    {
        /// <summary>Identifies the driver's entry in the fixed-update phase.</summary>
        public struct StateMachineFixedTick { }

        /// <summary>Identifies the driver's entry in the update phase.</summary>
        public struct StateMachineFrame { }

        /// <summary>Identifies the default clock's increment at the end of the fixed-update phase.</summary>
        public struct StateMachineClockAdvance { }

        static readonly CountingClock s_countingClock = new CountingClock();
        static IStateMachineClock s_clock;

        static IDrivenStateMachine[] s_machines = new IDrivenStateMachine[64];
        static int s_count;
        static bool s_ticking;
        static bool s_needsCompaction;
        static uint s_lastTickedStep;

        /// <summary>The clock every tick is stamped with. Defaults to a <see cref="CountingClock"/>.</summary>
        public static IStateMachineClock Clock
        {
            get => s_clock ?? s_countingClock;
            set => s_clock = value;
        }

        /// <summary>Whether a clock other than the default is in place.</summary>
        public static bool HasCustomClock => s_clock != null;

        /// <summary>How many machines are registered.</summary>
        public static int Count => s_count;

        /// <summary>Whether the driver's entries are present in the player loop.</summary>
        public static bool IsInstalled => Find(PlayerLoop.GetCurrentPlayerLoop(), typeof(StateMachineFixedTick));

        /// <summary>Ticks a running machine every fixed step, until it is unregistered.</summary>
        public static void Register<TContext>(RuntimeStateMachine<TContext> machine) where TContext : class
            => Register((IDrivenStateMachine)(machine ?? throw new ArgumentNullException(nameof(machine))));

        /// <summary>Stops ticking a machine. Safe to call from a state callback, and for a machine that isn't registered.</summary>
        public static void Unregister<TContext>(RuntimeStateMachine<TContext> machine) where TContext : class
        {
            if (machine != null)
                Unregister((IDrivenStateMachine)machine);
        }

        /// <summary>Puts the driver's entries back into the current player loop, after another package removed them.</summary>
        public static void Reinstall() => Install();

        internal static void Register(IDrivenStateMachine machine)
        {
            if (machine.DriverSlot >= 0)
                return;

            if (s_count == s_machines.Length)
                Array.Resize(ref s_machines, s_machines.Length * 2);

            // Registered mid-tick: beyond the bound the running pass captured, so it starts on the next step.
            machine.DriverSlot = s_count;
            s_machines[s_count++] = machine;
        }

        internal static void Unregister(IDrivenStateMachine machine)
        {
            int slot = machine.DriverSlot;
            if (slot < 0 || slot >= s_count || s_machines[slot] != machine)
                return;

            machine.DriverSlot = -1;

            if (s_ticking)
            {
                // Leave a hole rather than moving machines the running pass hasn't reached yet.
                s_machines[slot] = null;
                s_needsCompaction = true;
                return;
            }

            int last = --s_count;
            if (slot != last)
            {
                s_machines[slot] = s_machines[last];
                s_machines[slot].DriverSlot = slot;
            }

            s_machines[last] = null;
        }

        /// <summary>One fixed step for every registered machine.</summary>
        internal static void TickAll(uint tick)
        {
            s_lastTickedStep = tick;
            s_ticking = true;
            try
            {
                int count = s_count;
                for (int i = 0; i < count; i++)
                {
                    IDrivenStateMachine machine = s_machines[i];
                    if (machine == null || !machine.IsRunning)
                        continue;

                    try
                    {
                        machine.Tick(tick);
                    }
                    catch (Exception exception)
                    {
                        // One broken state must not freeze every other character.
                        Debug.LogException(exception);
                    }
                }
            }
            finally
            {
                s_ticking = false;
                if (s_needsCompaction)
                    Compact();
            }
        }

        /// <summary>Presentation for every registered machine, stamped with the last step simulated.</summary>
        internal static void FrameAll()
        {
            uint tick = s_lastTickedStep;
            s_ticking = true;
            try
            {
                int count = s_count;
                for (int i = 0; i < count; i++)
                {
                    IDrivenStateMachine machine = s_machines[i];
                    if (machine == null || !machine.IsRunning)
                        continue;

                    try
                    {
                        machine.Frame(tick);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
            finally
            {
                s_ticking = false;
                if (s_needsCompaction)
                    Compact();
            }
        }

        static void Compact()
        {
            int kept = 0;
            for (int i = 0; i < s_count; i++)
            {
                IDrivenStateMachine machine = s_machines[i];
                if (machine == null)
                    continue;

                machine.DriverSlot = kept;
                s_machines[kept++] = machine;
            }

            Array.Clear(s_machines, kept, s_count - kept);
            s_count = kept;
            s_needsCompaction = false;
        }

        /// <summary>Forgets every machine and the custom clock. Used on entering play mode and by tests.</summary>
        internal static void ResetState()
        {
            for (int i = 0; i < s_count; i++)
            {
                if (s_machines[i] != null)
                    s_machines[i].DriverSlot = -1;
            }

            Array.Clear(s_machines, 0, s_machines.Length);
            s_count = 0;
            s_ticking = false;
            s_needsCompaction = false;
            s_lastTickedStep = 0;
            s_clock = null;
            s_countingClock.Reset();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OnEnteringPlayMode()
        {
            // Statics survive when Enter Play Mode skips the domain reload, so a previous session's machines and
            // clock would otherwise carry over.
            ResetState();
            Install();
        }

        [OnExitingPlayMode]
        static void OnExitingPlayMode() => Uninstall();

        static void OnFixedTick() => TickAll(Clock.Tick);

        static void OnClockAdvance() => s_countingClock.Advance();

        internal static void Install()
        {
            // Always the current loop, never the default one, or another package's systems would be dropped.
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            RemoveOurs(ref loop);

            bool installed =
                InsertAfter(ref loop, typeof(FixedUpdatePhase), typeof(FixedUpdatePhase.ScriptRunBehaviourFixedUpdate),
                    new PlayerLoopSystem { type = typeof(StateMachineFixedTick), updateDelegate = OnFixedTick })
                && InsertAfter(ref loop, typeof(FixedUpdatePhase), null,
                    new PlayerLoopSystem { type = typeof(StateMachineClockAdvance), updateDelegate = OnClockAdvance })
                && InsertAfter(ref loop, typeof(UpdatePhase), typeof(UpdatePhase.ScriptRunBehaviourUpdate),
                    new PlayerLoopSystem { type = typeof(StateMachineFrame), updateDelegate = FrameAll });

            if (!installed)
            {
                Debug.LogError($"[{nameof(StateMachineDriver)}] The player loop has no FixedUpdate or Update phase, so state machines can't be ticked. Tick them with RuntimeStateMachine.Tick from a loop this project controls.");
                return;
            }

            PlayerLoop.SetPlayerLoop(loop);
        }

        internal static void Uninstall()
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();

            // Only write back if something was removed, so this can't undo another package's change.
            if (RemoveOurs(ref loop))
                PlayerLoop.SetPlayerLoop(loop);
        }

        /// <summary>Inserts <paramref name="system"/> into <paramref name="phase"/>, right after <paramref name="after"/>, or last when it is null or missing.</summary>
        static bool InsertAfter(ref PlayerLoopSystem node, Type phase, Type after, PlayerLoopSystem system)
        {
            if (node.subSystemList == null)
                return false;

            for (int i = 0; i < node.subSystemList.Length; i++)
            {
                ref PlayerLoopSystem child = ref node.subSystemList[i];
                if (child.type == phase)
                {
                    var children = child.subSystemList == null
                        ? new List<PlayerLoopSystem>(1)
                        : new List<PlayerLoopSystem>(child.subSystemList);

                    int index = after == null ? -1 : children.FindIndex(s => s.type == after);
                    children.Insert(index < 0 ? children.Count : index + 1, system);
                    child.subSystemList = children.ToArray();
                    return true;
                }

                if (InsertAfter(ref child, phase, after, system))
                    return true;
            }

            return false;
        }

        static bool RemoveOurs(ref PlayerLoopSystem node)
        {
            if (node.subSystemList == null)
                return false;

            bool removed = false;
            var kept = new List<PlayerLoopSystem>(node.subSystemList.Length);
            foreach (PlayerLoopSystem original in node.subSystemList)
            {
                if (original.type == typeof(StateMachineFixedTick) || original.type == typeof(StateMachineFrame) || original.type == typeof(StateMachineClockAdvance))
                {
                    removed = true;
                    continue;
                }

                PlayerLoopSystem child = original;
                if (RemoveOurs(ref child))
                    removed = true;
                kept.Add(child);
            }

            if (removed)
                node.subSystemList = kept.ToArray();
            return removed;
        }

        internal static bool Find(PlayerLoopSystem node, Type type)
        {
            if (node.subSystemList == null)
                return false;

            foreach (PlayerLoopSystem child in node.subSystemList)
            {
                if (child.type == type || Find(child, type))
                    return true;
            }

            return false;
        }
    }
}
