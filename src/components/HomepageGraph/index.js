import React from "react";
import Translate from "@docusaurus/Translate";
import { FaProjectDiagram, FaUsers, FaSlidersH } from "react-icons/fa";
import StateGraph, { buildTimeline, canvasClassName, useTicks } from "@site/src/components/StateGraph";
import styles from "./styles.module.css";

const NODES = [
  { id: "entry", label: "Entry", x: 12, y: 99, w: 72, h: 34, kind: "entry" },
  { id: "patrol", label: "Patrol", x: 126, y: 96, w: 112, h: 40 },
  { id: "chase", label: "Chase", x: 306, y: 96, w: 112, h: 40 },
  { id: "attack", label: "Attack", x: 486, y: 96, w: 112, h: 40 },
  { id: "any", label: "Any State", x: 12, y: 204, w: 92, h: 34, kind: "any" },
  { id: "stagger", label: "Stagger", x: 306, y: 201, w: 112, h: 40 },
];

const EDGES = [
  { id: "entry-patrol", from: "entry", to: "patrol", label: "Always", labelDy: -14 },
  { id: "patrol-chase", from: "patrol", to: "chase", label: "SeesPlayer", labelDy: 14 },
  { id: "chase-attack", from: "chase", to: "attack", label: "InRange", labelDy: 14 },
  { id: "attack-chase", from: "attack", to: "chase", label: "Ticks ≥ 30", bend: 52 },
  { id: "chase-patrol", from: "chase", to: "patrol", label: "LostPlayer", bend: 52 },
  { id: "any-stagger", from: "any", to: "stagger", label: "Was Hit", labelDy: -13 },
  { id: "stagger-chase", from: "stagger", to: "chase", label: "Ticks ≥ 12" },
];

/** One enemy's script. Every enemy runs it, each from its own point in the loop. */
const CYCLE = 96;
const stepAt = buildTimeline(
  [
    { at: 14, to: "chase" },
    { at: 26, to: "attack" },
    { at: 56, to: "chase" },
    { at: 62, to: "patrol" },
    { at: 70, to: "stagger" },
    { at: 82, to: "chase" },
    { at: 90, to: "patrol" },
  ],
  CYCLE
);

const ENEMIES = [
  { label: "A", color: "var(--mgt-color-stripe-1)", offset: 0 },
  { label: "B", color: "var(--mgt-color-stripe-2)", offset: 37 },
  { label: "C", color: "var(--mgt-color-stripe-3)", offset: 71 },
];

const LABEL = Object.fromEntries(NODES.map((n) => [n.id, n.label]));

const points = [
  {
    icon: FaProjectDiagram,
    title: <Translate id="homepage.graph.authoring.title">Programmers write, designers connect</Translate>,
    text: (
      <Translate id="homepage.graph.authoring.text">
        Programmers write the states and conditions. Designers connect them in Graph Toolkit, with its own nodes, options and Blackboard.
      </Translate>
    ),
  },
  {
    icon: FaUsers,
    title: <Translate id="homepage.graph.shared.title">Every object shares it</Translate>,
    text: (
      <Translate id="homepage.graph.shared.text">
        The importer compiles one asset per graph, and one loop runs every object that uses it.
      </Translate>
    ),
  },
  {
    icon: FaSlidersH,
    title: <Translate id="homepage.graph.context.title">Each object keeps its own data</Translate>,
    text: (
      <Translate id="homepage.graph.context.text">
        Health, targets and input live on the object's context, so three enemies can share one graph.
      </Translate>
    ),
  },
];

export default function Graph() {
  const tick = useTicks(4096 + 20, 160);
  const runs = ENEMIES.map((enemy) => ({ ...enemy, step: stepAt(tick + enemy.offset) }));

  return (
    <section>
      <div className="container">
        <h2 className="text--center">
          <Translate id="homepage.graph.title">One graph, many objects</Translate>
        </h2>
        <p className={`text--center ${styles.lead}`}>
          <Translate id="homepage.graph.lead">
            One compiled asset holds the graph. Every object that uses it has its own active state.
          </Translate>
        </p>
        <div className={styles.layout}>
          <div className={styles.code}>
            <div className={canvasClassName}>
              <StateGraph
                width={610}
                height={250}
                nodes={NODES}
                edges={EDGES}
                tokens={runs.map((run) => ({ node: run.step.state, color: run.color, label: run.label }))}
                title="An enemy graph shared by three enemies, A, B and C, each marked on the state it is in."
              />
              <ul className={styles.runners} aria-hidden="true">
                {runs.map((run) => (
                  <li key={run.label}>
                    <i style={{ background: run.color }}>{run.label}</i>
                    <span className={styles.runnerState}>{LABEL[run.step.state]}</span>
                    <span className={styles.runnerTicks}>{run.step.ticksInState}</span>
                  </li>
                ))}
              </ul>
            </div>
          </div>
          <ul className={styles.points}>
            {points.map((point, idx) => (
              <li key={idx} className={styles.point}>
                <point.icon size={20} className={styles.pointIcon} aria-hidden="true" />
                <div>
                  <h3 className={styles.pointTitle}>{point.title}</h3>
                  <p className={styles.pointText}>{point.text}</p>
                </div>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </section>
  );
}
