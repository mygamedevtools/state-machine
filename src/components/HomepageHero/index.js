import React from "react";
import Link from "@docusaurus/Link";
import clsx from "clsx";
import Translate from '@docusaurus/Translate';
import StateGraph, { buildTimeline, canvasClassName, useTicks } from "@site/src/components/StateGraph";
import styles from "./styles.module.css";

/** A character's graph, close to the sample's Ellen: locomotion, a jump, a three-hit combo and a hit. */
const NODES = [
  { id: "entry", label: "Entry", x: 16, y: 128, w: 72, h: 34, kind: "entry" },
  { id: "loco", label: "Locomotion", x: 140, y: 125, w: 124, h: 40 },
  { id: "air", label: "Airborne", x: 140, y: 18, w: 124, h: 40 },
  { id: "land", label: "Landing", x: 330, y: 18, w: 100, h: 40 },
  { id: "c1", label: "Combo 1", x: 330, y: 125, w: 100, h: 40 },
  { id: "c2", label: "Combo 2", x: 490, y: 125, w: 100, h: 40 },
  { id: "c3", label: "Combo 3", x: 650, y: 125, w: 100, h: 40 },
  { id: "any", label: "Any State", x: 16, y: 246, w: 92, h: 34, kind: "any" },
  { id: "hurt", label: "Hurt", x: 330, y: 243, w: 100, h: 40 },
];

const EDGES = [
  { id: "entry-loco", from: "entry", to: "loco", label: "Always", labelDy: -16 },
  { id: "loco-air", from: "loco", to: "air", label: "Jump Pressed" },
  { id: "air-land", from: "air", to: "land", label: "IsGrounded", labelDy: -16 },
  { id: "land-loco", from: "land", to: "loco", label: "HasMoveInput" },
  { id: "loco-c1", from: "loco", to: "c1", label: "Attack Pressed", labelDy: -32 },
  { id: "c1-c2", from: "c1", to: "c2", label: "Attack · Ticks ≥ 8", labelDy: -32 },
  { id: "c2-c3", from: "c2", to: "c3", label: "Attack · Ticks ≥ 8", labelDy: -32 },
  { id: "c3-loco", from: "c3", to: "loco", label: "Ticks In State ≥ 14", bend: -78 },
  { id: "any-hurt", from: "any", to: "hurt", label: "Was Hit", labelDy: -14 },
  { id: "hurt-loco", from: "hurt", to: "loco", label: "Ticks In State ≥ 6" },
];

/**
 * The script the readout loops over: an attack, a combo that chains inside its window, the combo
 * timing out, a hit interrupting through Any State, then a jump and a landing.
 */
const CYCLE = 64;
const TRANSITIONS = [
  { at: 4, edge: "loco-c1", from: "Locomotion", to: "c1", rule: "Attack Pressed" },
  { at: 12, edge: "c1-c2", from: "Combo 1", to: "c2", rule: "Attack Pressed AND Ticks In State ≥ 8" },
  { at: 20, edge: "c2-c3", from: "Combo 2", to: "c3", rule: "Attack Pressed AND Ticks In State ≥ 8" },
  { at: 34, edge: "c3-loco", from: "Combo 3", to: "loco", rule: "Ticks In State ≥ 14" },
  { at: 40, edge: "any-hurt", from: "Any State", to: "hurt", rule: "Was Hit AND Health > 0" },
  { at: 46, edge: "hurt-loco", from: "Hurt", to: "loco", rule: "Ticks In State ≥ 6" },
  { at: 50, edge: "loco-air", from: "Locomotion", to: "air", rule: "Jump Pressed" },
  { at: 57, edge: "air-land", from: "Airborne", to: "land", rule: "IsGrounded = true" },
  { at: 61, edge: "land-loco", from: "Landing", to: "loco", rule: "HasMoveInput = true" },
];

const stepAt = buildTimeline(TRANSITIONS, CYCLE);
const LABEL = Object.fromEntries(NODES.map((n) => [n.id, n.label]));

/** Milliseconds per fixed step on screen; slowed down from 20 ms so the eye can follow it. */
const STEP_MS = 220;

/** Where the counter starts, and the frame anyone with reduced motion keeps: inside the combo. */
const REST = 4096 + 15;

export default function Hero() {
  const tick = useTicks(REST, STEP_MS);
  const step = stepAt(tick);

  return (
    // The hero always uses the dark tokens, like the editor's graph window it mirrors.
    // data-theme scopes the --mgt-* variables to it.
    <header className={clsx("hero", styles.hero)} data-theme="dark">
      <div className={styles.stripes} aria-hidden="true">
        <i />
        <i />
        <i />
      </div>

      <div className={clsx("container", styles.heroContent)}>
        <p className={styles.eyebrow}>
          <span className={styles.eyebrowBars} aria-hidden="true">
            <i />
            <i />
            <i />
          </span>
          <Translate id="homepage.heroEyebrow">Graph Toolkit state machines for Unity</Translate>
        </p>
        <h1 className={clsx("hero__title", styles.heroTitle)}>My State Machine</h1>
        <p className={clsx("hero__subtitle", styles.heroSubtitle)}>
          <Translate id="homepage.heroSubtitle">State machines you draw, run in fixed steps.</Translate>
        </p>
        <p className={styles.heroDescription}>
          <Translate id="homepage.heroDescription">
            A runtime and importer for Unity's Graph Toolkit state machines. Simulation in fixed steps, presentation every frame, no allocations.
          </Translate>
        </p>
        <div className={styles.indexCta}>
          <Link className={clsx("button button--primary button--lg", styles.buttonCta)} to="/docs/intro">
            <Translate id="homepage.callToAction.label">Get Started</Translate>
          </Link>
        </div>

        <div className={clsx(canvasClassName, styles.window)}>
          <div className={styles.windowBar} aria-hidden="true">
            <span className={styles.windowTitle}>Character.charfsm</span>
            <span className={styles.windowTick}>
              TICK <b>{tick}</b>
            </span>
          </div>
          <StateGraph
            width={768}
            height={292}
            nodes={NODES}
            edges={EDGES}
            active={step.state}
            ticks={step.ticksInState}
            last={step.last.edge}
            labels="last"
            title="A character's state machine graph, running: the active state is highlighted, and the transition it took last is drawn in green."
          />
          <div className={styles.status} aria-hidden="true">
            <span className={styles.statusTaken}>
              {step.last.from} → {LABEL[step.last.to]}
            </span>
            <span className={styles.statusRule}>{step.last.rule}</span>
          </div>
        </div>
      </div>
    </header>
  );
}
