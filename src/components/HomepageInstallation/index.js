import React from "react";
import Translate from '@docusaurus/Translate';
import Link from "@docusaurus/Link";
import styles from "./styles.module.css"

export default function Installation() {
  return (
    <section>
      <div className="container">
        <h2 className="text--center"><Translate id="homepage.installation.title">Install it</Translate></h2>
        <p className="text--center"><Translate id="homepage.installation.text">Choose your preferred installation method.</Translate></p>
        <div className={styles.installationButtons}>
          <Link to="/docs/getting-started/installation#git" className="button button--lg margin--sm">
            Git
          </Link>
          <Link to="/docs/getting-started/installation#tarball" className="button button--lg margin--sm">
            Tarball
          </Link>
        </div>
        <p className={`text--center ${styles.note}`}>
          <Translate id="homepage.installation.signing">Tarball is signed; Git is unsigned.</Translate>
        </p>
        <p className={`text--center ${styles.sample}`}>
          <Translate
            id="homepage.installation.sample"
            values={{
              sample: (
                <Link to="/docs/samples/ellen-state-machine">
                  <Translate id="homepage.installation.sample.link">Ellen State Machine</Translate>
                </Link>
              ),
            }}
          >
            {"Then import the {sample} sample: locomotion, a four-hit combo, hits, death and breakable boxes. It needs fixed-input and the Input System."}
          </Translate>
        </p>
      </div>
    </section>
  );
};
