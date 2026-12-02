import React from "react";
import clsx from "clsx";
import Translate from '@docusaurus/Translate';
import { FaSitemap, FaBolt, FaCog, FaSearch, FaEye, FaPuzzlePiece } from "react-icons/fa";
import styles from './styles.module.css';

const features = [
  {
    title: <Translate id="homepage.feature.tick.title">The nodes the toolkit leaves out</Translate>,
    description: <Translate id="homepage.feature.tick.text">Entry picks the first state, Any State interrupts from every state, When Done leaves a state when it's finished, and sub-machines group states under one box.</Translate>,
    icon: FaSitemap,
  },
  {
    title: <Translate id="homepage.feature.cost.title">Allocation-free</Translate>,
    description: <Translate id="homepage.feature.cost.text">Everything heavy lives in the shared asset. A thousand machines tick in 0.13 ms and allocate nothing.</Translate>,
    icon: FaBolt,
  },
  {
    title: <Translate id="homepage.feature.driver.title">A driver that installs itself</Translate>,
    description: <Translate id="homepage.feature.driver.text">Machines tick right after scripts' FixedUpdate and before physics, and present right after Update, all from one loop.</Translate>,
    icon: FaCog,
  },
  {
    title: <Translate id="homepage.feature.diagnostics.title">Diagnostics that name the problem</Translate>,
    description: <Translate id="homepage.feature.diagnostics.text">Graph markers for anything the importer would skip, and a warning naming both transitions when two of them overlap.</Translate>,
    icon: FaSearch,
  },
  {
    title: <Translate id="homepage.feature.live.title">Live highlighting</Translate>,
    description: <Translate id="homepage.feature.live.text">In play mode, the selected object's graph marks its active state and its progress, the transition just taken and where it just was, and follows it across the canvas.</Translate>,
    icon: FaEye,
  },
  {
    title: <Translate id="homepage.feature.fixedinput.title">fixed-input, if you want it</Translate>,
    description: <Translate id="homepage.feature.fixedinput.text">When fixed-input is installed, ticks come from its clock automatically. Without it, nothing extra is compiled.</Translate>,
    icon: FaPuzzlePiece,
  },
];

export default function Features() {
  return (
    <section>
      <div className="container">
        <div className="row">
          {features.map((feature, idx) => (
            <div key={idx} className={clsx("col col--4 margin-vert--md")}>
              <feature.icon size={34} className={styles.featureIcon} />
              <h3 className={styles.featureTitle}>{feature.title}</h3>
              <p className={styles.featureText}>{feature.description}</p>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
