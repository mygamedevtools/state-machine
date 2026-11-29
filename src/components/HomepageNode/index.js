import React from "react";
import Translate from "@docusaurus/Translate";
import CodeBlock from "@theme/CodeBlock";
import styles from "./styles.module.css";

/** Three nodes of one combo: the same state class, configured three ways. */
const COMBO = [
  { title: "Combo 1", options: [["Hit From", "3"], ["Hit Until", "10"], ["Damage", "1"]] },
  { title: "Combo 2", options: [["Hit From", "4"], ["Hit Until", "12"], ["Damage", "1"]], selected: true },
  { title: "Combo 3", options: [["Hit From", "6"], ["Hit Until", "16"], ["Damage", "2"]] },
];

const CODE = `// Editor: the node designers place, with its options.
[Serializable, State("Combat")]
class MeleeAttackNode : State, IStateBuilder<Context>
{
    protected override void OnDefineOptions(IOptionDefinitionContext c)
    {
        c.AddOption<int>(HitFrom).WithDefaultValue(3).Build();
        c.AddOption<int>(HitUntil).WithDefaultValue(10).Build();
        c.AddOption<int>(Damage).WithDefaultValue(1).Build();
    }

    public RuntimeState<Context> Build() => new MeleeAttack(
        this.Option<int>(HitFrom),
        this.Option<int>(HitUntil),
        this.Option<int>(Damage));
}

// Runtime: simulated in fixed steps, presented every frame.
[Serializable]
public sealed class MeleeAttack : RuntimeState<Context>
{
    // _hitFrom, _hitUntil, _damage: set by the constructor
    public override void OnTick(Context c, in StateInfo info)
    {
        uint t = info.TicksInState;
        if (t >= _hitFrom && t < _hitUntil)
            c.Combat.Strike(_damage);
    }

    public override void OnFrame(Context c, in StateInfo info) =>
        c.Presenter.Play("Attack", info);
}`;

export default function Node() {
  return (
    <section>
      <div className="container">
        <h2 className="text--center">
          <Translate id="homepage.node.title">Write a state once, configure it per node</Translate>
        </h2>
        <p className={`text--center ${styles.lead}`}>
          <Translate id="homepage.node.lead">
            Write the node and its runtime state once. Each copy in the graph gets its own options.
          </Translate>
        </p>
        <div className={styles.layout}>
          <div className={styles.nodes} aria-hidden="true">
            {COMBO.map((node) => (
              <div key={node.title} className={`${styles.node} ${node.selected ? styles.selected : ""}`}>
                <div className={styles.nodeHead}>
                  <span className={styles.nodeTitle}>{node.title}</span>
                  <span className={styles.nodeType}>Melee Attack</span>
                </div>
                {node.options.map(([name, value]) => (
                  <div key={name} className={styles.option}>
                    <span>{name}</span>
                    <span className={styles.optionValue}>{value}</span>
                  </div>
                ))}
              </div>
            ))}
          </div>
          <div className={styles.code}>
            <CodeBlock language="cs">{CODE}</CodeBlock>
          </div>
        </div>
      </div>
    </section>
  );
}
