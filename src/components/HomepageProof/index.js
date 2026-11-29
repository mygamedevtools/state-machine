import React from "react";
import Translate from "@docusaurus/Translate";
import styles from "./styles.module.css";

const facts = [
  { label: <Translate id="homepage.proof.license">License</Translate>, value: "MIT" },
  {
    label: <Translate id="homepage.proof.unity">Unity</Translate>,
    value: <Translate id="homepage.proof.unity.value">6.7+ (beta)</Translate>,
  },
  {
    label: <Translate id="homepage.proof.dependencies">Dependencies</Translate>,
    value: <Translate id="homepage.proof.dependencies.value">None</Translate>,
  },
  {
    label: <Translate id="homepage.proof.authoring">Authoring</Translate>,
    value: "Graph Toolkit",
  },
  {
    label: <Translate id="homepage.proof.cost">1,000 machines</Translate>,
    value: <Translate id="homepage.proof.cost.value">0.13 ms per tick* · 0 B</Translate>,
  },
];

export default function Proof() {
  return (
    <section className={styles.section}>
      <div className="container">
        <div className={styles.strip}>
          {facts.map((fact, idx) => (
            <div key={idx} className={styles.fact}>
              <span className={styles.label}>{fact.label}</span>
              <span className={styles.value}>{fact.value}</span>
            </div>
          ))}
        </div>
        <p className={styles.footnote}>
          <Translate id="homepage.proof.footnote">
            *Measured in the Unity 6000.7.0b9 editor on an Apple M5 Pro, about six conditions per machine. Player builds not measured.
          </Translate>
        </p>
      </div>
    </section>
  );
}
