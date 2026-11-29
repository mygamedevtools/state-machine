namespace MyGameDevTools.StateMachine.Editor
{
    /// <summary>Implemented by a Graph Toolkit state to build its runtime counterpart when the graph is imported.</summary>
    /// <remarks>
    /// <c>Build</c> runs in the importer, on the authoring state the graph was loaded with, so it can read the state's
    /// options. The object it returns is stored in the compiled asset with <c>[SerializeReference]</c>, so its type
    /// must be <c>[Serializable]</c>.
    /// <code>
    /// [Serializable, State("Combat")]
    /// class DashingState : State, IStateBuilder&lt;CharacterContext&gt;
    /// {
    ///     protected override void OnDefineOptions(IOptionDefinitionContext context) =&gt;
    ///         context.AddOption&lt;float&gt;("Speed").WithDefaultValue(8f).Build();
    ///
    ///     public RuntimeState&lt;CharacterContext&gt; Build() =&gt; new Dashing(this.Option&lt;float&gt;("Speed"));
    /// }
    /// </code>
    /// </remarks>
    public interface IStateBuilder<TContext> where TContext : class
    {
        RuntimeState<TContext> Build();
    }

    /// <summary>Implemented by a Graph Toolkit condition to build its runtime counterpart when the graph is imported.</summary>
    /// <remarks>
    /// A <c>Condition&lt;T&gt;</c> passes its <c>Value</c>, and its <c>Comparison</c> when it shows the dropdown, to the
    /// runtime object it builds. The object is stored with <c>[SerializeReference]</c>, so its type must be <c>[Serializable]</c>.
    /// </remarks>
    public interface IConditionBuilder<TContext> where TContext : class
    {
        RuntimeCondition<TContext> Build();
    }
}
