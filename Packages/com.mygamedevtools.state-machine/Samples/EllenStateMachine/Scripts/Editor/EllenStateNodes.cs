using System;
using MyGameDevTools.StateMachine.Editor;
using Unity.GraphToolkit.Editor;

namespace MyGameDevTools.StateMachine.Samples.Editor
{
    // Graph Toolkit states, written the toolkit's way: options in OnDefineOptions, and Build() turns them into the
    // runtime state the compiled asset stores. Each option name is a const shared by both.

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Locomotion", StateMachineStyle.PlainState)]
    public sealed class LocomotionNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";
        public const string SpeedOption = "Speed";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Locomotion").Build();
            context.AddOption<float>(SpeedOption).WithDefaultValue(4f).WithTooltip("Run speed, in units per second.").Build();
        }

        public RuntimeState<EllenContext> Build() => new Locomotion(this.Option<string>(AnimatorStateOption), this.Option<float>(SpeedOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Airborne", StateMachineStyle.PlainState)]
    public sealed class AirborneNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";
        public const string LaunchSpeedOption = "Launch Speed";
        public const string AirSpeedOption = "Air Speed";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Airborne").Build();
            context.AddOption<float>(LaunchSpeedOption).WithDefaultValue(6f).WithTooltip("Upward speed when entered from the ground. Zero for a plain fall.").Build();
            context.AddOption<float>(AirSpeedOption).WithDefaultValue(3f).WithTooltip("Horizontal speed while steering in the air.").Build();
        }

        public RuntimeState<EllenContext> Build() =>
            new Airborne(this.Option<string>(AnimatorStateOption), this.Option<float>(LaunchSpeedOption), this.Option<float>(AirSpeedOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Landing", StateMachineStyle.PlainState)]
    public sealed class LandingNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Landing").Build();

        public RuntimeState<EllenContext> Build() => new Landing(this.Option<string>(AnimatorStateOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Melee Attack", StateMachineStyle.PlainState)]
    public sealed class MeleeAttackNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";
        public const string LungeTicksOption = "Lunge Ticks";
        public const string LungeSpeedOption = "Lunge Speed";
        public const string HitFromOption = "Hit From";
        public const string HitUntilOption = "Hit Until";
        public const string ReachOption = "Reach";
        public const string DamageOption = "Damage";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Combo1").WithTooltip("Which hit of the combo this node plays.").Build();
            context.AddOption<int>(LungeTicksOption).WithDefaultValue(8).WithTooltip("How many fixed steps the step forward lasts.").Build();
            context.AddOption<float>(LungeSpeedOption).WithDefaultValue(2f).WithTooltip("Forward speed during the lunge.").Build();
            context.AddOption<int>(HitFromOption).WithDefaultValue(3).WithTooltip("The tick in this state the staff starts to connect.").Build();
            context.AddOption<int>(HitUntilOption).WithDefaultValue(10).WithTooltip("The tick in this state it stops connecting.").Build();
            context.AddOption<float>(ReachOption).WithDefaultValue(1.6f).WithTooltip("How far in front of her a swing reaches.").Build();
            context.AddOption<int>(DamageOption).WithDefaultValue(1).WithTooltip("Health a swing takes from what it hits.").Build();
        }

        public RuntimeState<EllenContext> Build() => new MeleeAttack(
            this.Option<string>(AnimatorStateOption), this.Option<int>(LungeTicksOption), this.Option<float>(LungeSpeedOption),
            this.Option<int>(HitFromOption), this.Option<int>(HitUntilOption), this.Option<float>(ReachOption), this.Option<int>(DamageOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Hurt", StateMachineStyle.PlainState)]
    public sealed class HurtNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";
        public const string DamageOption = "Damage";
        public const string KnockbackTicksOption = "Knockback Ticks";
        public const string KnockbackSpeedOption = "Knockback Speed";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Hurt").Build();
            context.AddOption<int>(DamageOption).WithDefaultValue(1).WithTooltip("Health a hit takes away.").Build();
            context.AddOption<int>(KnockbackTicksOption).WithDefaultValue(10).Build();
            context.AddOption<float>(KnockbackSpeedOption).WithDefaultValue(3f).Build();
        }

        public RuntimeState<EllenContext> Build() => new Hurt(
            this.Option<string>(AnimatorStateOption), this.Option<int>(DamageOption),
            this.Option<int>(KnockbackTicksOption), this.Option<float>(KnockbackSpeedOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Death", StateMachineStyle.PlainState)]
    public sealed class DeathNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Death").Build();

        public RuntimeState<EllenContext> Build() => new Death(this.Option<string>(AnimatorStateOption));
    }

    [Serializable, UseWithStateMachine(typeof(EllenGraph)), State("Ellen", null, "Respawn", StateMachineStyle.PlainState)]
    public sealed class RespawnNode : State, IStateBuilder<EllenContext>
    {
        public const string AnimatorStateOption = "Animator State";

        protected override void OnDefineOptions(IOptionDefinitionContext context) =>
            context.AddOption<string>(AnimatorStateOption).WithDefaultValue("Respawn").Build();

        public RuntimeState<EllenContext> Build() => new Respawn(this.Option<string>(AnimatorStateOption));
    }
}
