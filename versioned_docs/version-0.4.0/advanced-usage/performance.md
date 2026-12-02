---
sidebar_position: 10
description: What a machine costs, and where the heavy parts live.
---

# Performance

A thousand machines, each checking about six conditions per tick, cost **0.13 ms per tick** in the editor, under 1% of a 20 ms step, and **allocate nothing**.

That measurement includes the overlap checks, which compile out of release builds. It was taken with the package's performance test in the Unity `6000.7.0b9` editor on an Apple M5 Pro; player builds haven't been measured.

Sub-machines cost little: the same machine with every state two sub-machines deep, each with hooks, measured up to about a quarter slower than the flat one in the same session, and still allocates nothing. Each level of nesting adds one set of rules to check; a machine without sub-machines runs the same loops as before.

## Where the cost lives

Everything heavy lives in the **shared asset**: the compiled rules, the condition tree, the runtime states and conditions, and the context-value getters. Each machine costs one small runner, which holds only the asset, its context, the active state and the ticks it and its sub-machines were entered on.

| | Per graph | Per machine |
|---|---|---|
| States, conditions, rules | ✓ | |
| Context-value getters | ✓ | |
| Active state, entered tick | | ✓ |
| A `FixedUpdate` call | | none: one loop for every machine |

Reading a context value calls a getter shared by every machine, at about the cost of a condition class, with nothing copied into a per-machine store. `StateInfo` is passed with `in`, so passing it copies nothing.

## Keeping it allocation-free

The package allocates nothing per tick. Keep your own states and conditions the same way:

* Fetch components when the context is built, never per tick.
* Keep scratch buffers on the context, the way the sample keeps `Collider[] HitBuffer` for a swing's overlap query.
* Don't capture per-tick closures in `OnTick`.

## Past ten thousand machines

The answer there is ECS with Burst and unmanaged states: a different runtime, out of scope here.
