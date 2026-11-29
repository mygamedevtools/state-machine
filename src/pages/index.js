import React from "react";
import Layout from "@theme/Layout";

import Hero from "@site/src/components/HomepageHero"
import Proof from "@site/src/components/HomepageProof"
import Editor from "@site/src/components/HomepageEditor"
import Compare from "@site/src/components/HomepageCompare"
import Node from "@site/src/components/HomepageNode"
import Graph from "@site/src/components/HomepageGraph"
import Features from "@site/src/components/HomepageFeatures"
import Installation from "@site/src/components/HomepageInstallation"

export default function Home() {
  return (
    <Layout description="Deterministic state machines for Unity, authored in Graph Toolkit and run once per fixed step by a small, allocation-free runtime.">
      <Hero />
      <main>
        {/* The argument runs claim -> proof -> detail -> ask. A real capture of the editor proves
            the drawings, so it comes right after the facts; the graph next to the switch it
            replaces is the most convincing argument, so it follows; then how a node
            becomes runtime code, then one graph shared by many characters. Installation goes
            last, because asking for the install while an argument is still pending loses both. */}
        <Proof />
        <Editor />
        <Compare />
        <Node />
        <Graph />
        <Features />
        <Installation />
      </main>
    </Layout>
  );
}
