<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/img/banner-dark.png">
    <img src="docs/img/banner-light.png" alt="My State Machine" width="100%">
  </picture>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6000.7%2B-29A19C?logo=unity" alt="Unity 6000.7+">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/mygamedevtools/state-machine?color=29A19C" alt="License"></a>
  <a href="https://github.com/mygamedevtools/state-machine/releases/latest"><img src="https://img.shields.io/github/v/release/mygamedevtools/state-machine?color=29A19C&amp;sort=semver" alt="Latest release"></a>
</p>

<p align="center">
  <a href="https://github.com/mygamedevtools/state-machine/actions/workflows/test.yml"><img src="https://github.com/mygamedevtools/state-machine/actions/workflows/test.yml/badge.svg" alt="Tests"></a>
  <a href="https://github.com/mygamedevtools/state-machine/actions/workflows/release.yml"><img src="https://github.com/mygamedevtools/state-machine/actions/workflows/release.yml/badge.svg" alt="Release"></a>
  <a href="https://github.com/semantic-release/semantic-release"><img src="https://img.shields.io/badge/semantic--release-angular-e10079?logo=semantic-release" alt="semantic-release"></a>
</p>

## ⚡ Overview

**My State Machine** is a Unity package for deterministic state machines. You author them in Unity's Graph Toolkit
state machine editor, and a small, allocation-free runtime runs them, one tick per fixed step:

```cs
public sealed class AttackPressed : RuntimeCondition<CharacterContext>
{
    public override bool Evaluate(CharacterContext c, in StateInfo info) => c.Input.Attack.Peek(info.Tick);
    public override void OnTaken(CharacterContext c, in StateInfo info) => c.Input.Attack.TryConsume(info.Tick);
}
```

A condition peeks while it's tested and consumes only when its transition actually fires, so two transitions can
test the same press without one eating it from the other. At most one transition fires per step, Any State
interrupts come first, and an `Always` fallback is checked last whatever order it was drawn in. None of that
depends on script execution order or frame rate.

## 🚀 Features

- **Authored in Graph Toolkit**: Designers see the toolkit's own states, conditions and Blackboard. The package adds
  only what the toolkit leaves out: a runtime, an importer, Entry, Any State and the Always fallback.
- **One Shared Asset, One Small Runner Per Machine**: A thousand machines cost 0.13 ms per tick and allocate
  nothing (measured in the Unity 6000.7.0b9 editor on an Apple M5 Pro).
- **Peek, Then Consume**: `Evaluate` tests, `OnTaken` consumes, so input is used up exactly when it causes a
  transition.
- **Context Values**: Plain reads like "is attacking" or "health" become Blackboard variables bound to getters,
  with no condition class each.
- **A Driver That Installs Itself**: Machines tick right after scripts' `FixedUpdate` and before physics, from one
  loop, with no component per machine.
- **Diagnostics That Name The Problem**: Graph markers for anything the importer would skip, and a warning naming
  both transitions when two of them overlap.
- **Sub-Machines**: Graph Toolkit's subgraph states, with their own Entry, Any State and named Exits. A transition
  drawn once on the box applies to every state inside, and a custom Entry runs code as the sub-machine is entered,
  ticked and left.
- **Live Highlighting**: In play mode, the selected object's graph shows its active state and the transition it
  took last.
- **Works With fixed-input, Without Depending On It**: When
  [fixed-input](https://github.com/mygamedevtools/fixed-input) is installed, ticks come from its clock
  automatically.

## 📦 Installation

Install the package from a **Tarball** or from **Git**. It needs Unity 6000.7 or newer, for the Graph Toolkit state
machine API, and no other packages.

#### Tarball (UPM Signed)

1. Choose the [release](https://github.com/mygamedevtools/state-machine/releases) you want to install and download the `com.mygamedevtools.state-machine-<release>.tgz` asset.
2. Open `Window/Package Manager`.
3. Click <kbd>+</kbd>.
4. Select `Install package from tarball...`.
5. Select the `com.mygamedevtools.state-machine-<release>.tgz` file you downloaded.

#### Git (UPM Unsigned)

1. Open `Window/Package Manager`.
2. Click <kbd>+</kbd>.
3. Select `Install package from git URL...`.
4. Paste `https://github.com/mygamedevtools/state-machine.git#upm` into url.
5. Click `Add`.

To pin a version, use its tag instead of the branch: `https://github.com/mygamedevtools/state-machine.git#upm/<version>`.

> [!IMPORTANT]
> Unity 6.7 only accepts packages from Unity, the Asset Store and your own organizations by default, so the Package Manager window blocks the tarball install above, even though it is signed. To allow it, open the `Package Manager` page of the project settings, enable `Advanced` under `Security`, set `Allow packages that have` to `Valid Signatures`, and click `Apply`.

> [!NOTE]
> The sample, including its 3D Game Kit art, is not imported with the package. Import **Ellen State Machine** from
> the package's `Samples` tab in the Package Manager when you want it. It requires
> [fixed-input](https://github.com/mygamedevtools/fixed-input).

## 📚 Documentation

The detailed documentation, including setting up a machine, the contract, what happens in one tick, simulation and
presentation, context values, the driver and the clock, diagnostics and a walkthrough of the sample, is available in
the [official documentation](https://state-machine.mygamedevtools.com/).

Start with [Basic Usage](https://state-machine.mygamedevtools.com/docs/getting-started/basic-usage) to set up a
machine, or [The Contract](https://state-machine.mygamedevtools.com/docs/advanced-usage/the-contract) for the six
rules every state and condition follows.

## 🤝 Contributing

We welcome contributions! Please check our [contribution guidelines](./CONTRIBUTING.md).

The documentation site lives on the [`docs`](https://github.com/mygamedevtools/state-machine/tree/docs) branch, so
open documentation pull requests against it rather than `main`.

## 🎮 Sample

**Ellen State Machine** rebuilds the 3D Game Kit's Ellen around a graph: locomotion, a jump and landing, a four-hit
combo with Ticks In State windows, hits and death through Any State, and respawn. It requires fixed-input, and the
[documentation](https://state-machine.mygamedevtools.com/docs/samples/ellen-state-machine) walks through the graph.

## 📄 License

This project is licensed under the [MIT License](./LICENSE).

The sample's character and environment art is from Unity's 3D Game Kit and is licensed separately, under the Unity
Companion License. See [3D Game Kit License.md](<Packages/com.mygamedevtools.state-machine/Samples/EllenStateMachine/3D Game Kit License.md>)
and [Third Party Notices.md](<Packages/com.mygamedevtools.state-machine/Third Party Notices.md>).
