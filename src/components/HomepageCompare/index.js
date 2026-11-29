import React from "react";
import Translate from "@docusaurus/Translate";
import CodeBlock from "@theme/CodeBlock";
import StateGraph, { canvasClassName } from "@site/src/components/StateGraph";
import styles from "./styles.module.css";

const NODES = [
  { id: "any", label: "Any State", x: 16, y: 16, w: 100, h: 34, kind: "any" },
  { id: "hurt", label: "Hurt", x: 420, y: 13, w: 112, h: 40 },
  { id: "attacking", label: "Attacking", x: 16, y: 128, w: 124, h: 40 },
  { id: "combo", label: "Combo", x: 420, y: 92, w: 112, h: 40 },
  { id: "moving", label: "Moving", x: 420, y: 168, w: 112, h: 40 },
];

const EDGES = [
  { id: "any-hurt", from: "any", to: "hurt", label: "Was Hit", labelDy: -13 },
  { id: "attacking-combo", from: "attacking", to: "combo", label: "Attack Pressed AND Ticks ≥ 8", labelDy: -15 },
  { id: "attacking-moving", from: "attacking", to: "moving", label: "Attack Pressed AND Ticks < 8", labelDy: 15 },
];

export default function Compare() {
  return (
    <section>
      <div className="container">
        <h2 className="text--center">
          <Translate id="homepage.compare.title">A graph instead of a switch</Translate>
        </h2>
        <p className={`text--center ${styles.lead}`}>
          <Translate id="homepage.compare.lead">
            The rules are drawn where designers can see them, and run by a runtime that decides the same way every step.
          </Translate>
        </p>
        <div className={styles.layout}>
          <div className={styles.column}>
            <p className={styles.caption}>
              <Translate id="homepage.compare.graph">Draw the transitions and their conditions in Graph Toolkit:</Translate>
            </p>
            <div className={canvasClassName}>
              <StateGraph
                width={548}
                height={222}
                nodes={NODES}
                edges={EDGES}
                active="attacking"
                title="Attacking leads to Combo on Attack Pressed with Ticks In State of at least 8, or to Moving on Attack Pressed with fewer than 8. Any State leads to Hurt on Was Hit."
              />
            </div>
          </div>
          <div className={styles.column}>
            <p className={styles.caption}>
              <Translate id="homepage.compare.code">Instead of writing them by hand:</Translate>
            </p>
            <CodeBlock language="cs">
              {`void FixedUpdate()
{
    if (_wasHit) { _wasHit = false; _state = State.Hurt; }
    switch (_state)
    {
        case State.Attacking:
            // Eats the press even outside the window...
            if (ConsumeAttack() && _timeInState > 0.16f)
                _state = State.Combo;
            // ...so this never sees it.
            else if (ConsumeAttack())
                _state = State.Moving;
            break;
        // ...one case per state, per character
    }
    _timeInState += Time.fixedDeltaTime;
}`}
            </CodeBlock>
          </div>
        </div>
        <ul className={styles.points}>
          <li>
            <b><Translate id="homepage.compare.order.title">One transition per step</Translate></b>
            <Translate id="homepage.compare.order.text">Any State first, then the state's own rules in the order you created them, then Always.</Translate>
          </li>
          <li>
            <b><Translate id="homepage.compare.consume.title">Testing doesn't use up input</Translate></b>
            <Translate id="homepage.compare.consume.text">Both transitions test the same press. Only the one that fires consumes it.</Translate>
          </li>
          <li>
            <b><Translate id="homepage.compare.ticks.title">Measured in ticks</Translate></b>
            <Translate id="homepage.compare.ticks.text">Ticks In State counts fixed steps, so a combo window is the same at 30 and at 144 frames per second.</Translate>
          </li>
        </ul>
      </div>
    </section>
  );
}
