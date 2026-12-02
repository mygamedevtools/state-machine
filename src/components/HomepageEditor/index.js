import React from "react";
import Translate, { translate } from "@docusaurus/Translate";
import useBaseUrl from "@docusaurus/useBaseUrl";
import styles from "./styles.module.css";

/** A real capture from the Ellen sample, paused mid-combo: the game, and the graph following it. */
export default function Editor() {
  const game = useBaseUrl("/img/editor/ellen-game-combo2.jpg");
  const graph = useBaseUrl("/img/editor/ellen-graph-live.png");

  return (
    <section>
      <div className="container">
        <h2 className="text--center">
          <Translate id="homepage.editor.title">Live in the Graph Toolkit window</Translate>
        </h2>
        <p className={`text--center ${styles.lead}`}>
          <Translate id="homepage.editor.lead">
            The Ellen sample, paused mid-combo. In play mode, the selected object's graph shows its active state and the transition it took last.
          </Translate>
        </p>
        <div className={styles.shots}>
          <figure className={styles.shot}>
            <a href={game} target="_blank" rel="noopener">
              <img
                src={game}
                width="1920"
                height="1008"
                loading="lazy"
                alt={translate({
                  id: "homepage.editor.game.alt",
                  message: "The Ellen sample's game view: Ellen mid-swing among stone boxes, with a readout showing Combo 2, 7 ticks.",
                })}
              />
            </a>
            <figcaption>
              <Translate id="homepage.editor.game.caption">The game: Ellen in Combo 2, seven ticks in.</Translate>
            </figcaption>
          </figure>
          <figure className={styles.shot}>
            <a href={graph} target="_blank" rel="noopener">
              <img
                src={graph}
                width="2412"
                height="1189"
                loading="lazy"
                alt={translate({
                  id: "homepage.editor.graph.alt",
                  message: "Ellen's graph in the Graph Toolkit window: Combo 2 is active, outlined in amber with the transition from Combo 1, while Combo 1 and the transition into it fade out in tomato.",
                })}
              />
            </a>
            <figcaption>
              <Translate id="homepage.editor.graph.caption">Her graph: Combo 2 active in amber, and Combo 1 fading out in tomato.</Translate>
            </figcaption>
          </figure>
        </div>
      </div>
    </section>
  );
}
