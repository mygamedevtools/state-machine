---
sidebar_position: 2
description: Unity versions and packages compatible with My State Machine.
---

# Compatibility

## Unity Version

The minimum supported Unity Version is `6000.7`, the first release with Graph Toolkit's state machine API.

:::info[Graph Toolkit]
Graph Toolkit's state machine editor is new in `6000.7`, and a few of its rough edges show through. They are in the toolkit, not in this package. See [Known issues](../troubleshooting.md#known-issues-in-graph-toolkit).
:::

:::info[Package Signing]
Release tarballs are signed with [UPM package signing](https://docs.unity3d.com/6000.3/Documentation/Manual/upm-signature.html), which the **Package Manager** verifies.
Unity 6.7 also blocks packages from other organizations by default, so the tarball needs a project setting changed first.
Check the [installation guide](./installation.mdx) to see which installation methods are signed, and how to allow them.
:::

## Versioning

Releases follow [semantic versioning](https://semver.org/). Before `1.0.0`, a minor release may still change the public API; the [changelog](https://github.com/mygamedevtools/state-machine/blob/main/CHANGELOG.md) says what each release changed.

## Packages

This package has **no dependencies**. Graph Toolkit ships with the Editor, and the package's runtime never touches Graph Toolkit: the compiled asset and the runner work in a player build without it.

It is compatible with:

* `com.mygamedevtools.fixed-input` — when it is installed, an extra assembly compiles itself in and points the driver's clock at `MyFixedTick`, so conditions peek intents for the same step they were stamped with. Without it, nothing extra is compiled. See [With fixed-input](../advanced-usage/fixed-input.md).

## Assemblies

A machine spans two assemblies, because Graph Toolkit is editor-only:

| Assembly | Holds | References |
|---|---|---|
| Runtime | The context, runtime states and conditions, context values, the host component | `MyGameDevTools.StateMachine` |
| Editor (Editor platform only) | Authoring states and conditions, the graph type, the importer | `MyGameDevTools.StateMachine`, `MyGameDevTools.StateMachine.Editor`, and your runtime assembly |

Graph Toolkit is part of the Editor itself, so the editor assembly needs no reference to it.

## Samples

The [Ellen State Machine](../samples/ellen-state-machine.md) sample has requirements of its own, which the package does not:

| Requires | Why |
|---|---|
| `com.mygamedevtools.fixed-input` | Ellen's input surface is made of fixed-input intents. The sample's scripts compile only when it is installed. |
| `com.unity.inputsystem` | The keyboard writer reads the Input System. |

The sample's materials use the built-in Standard shader. Import it into a **URP** or **HDRP** project and it offers to upgrade them.
