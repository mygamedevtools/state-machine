# Contribution Guide

Thank you for considering contributing to My State Machine! Whether you're fixing a bug, adding a feature, or improving the documentation, your contributions are greatly appreciated and help make the tool better for everyone.

## How to Contribute

There are several ways you can contribute to My State Machine:

### 1. Reporting Issues

If you encounter any bugs or have feedback on features, please report them by opening an issue. When reporting an issue, please provide as much detail as possible, including:

- Steps to reproduce the bug (if applicable)
- What behavior you expected and what actually happened
- Any relevant error messages or logs, including the package's own `[StateMachine]` diagnostics and any markers the graph window shows

### 2. Submitting Code Changes

If you'd like to submit code to fix an issue or add a feature, please follow these steps:

#### Fork the Repository

- Navigate to the repository on GitHub.
- Click the Fork button in the upper-right corner to create a copy of the repository under your GitHub account.

#### Clone Your Fork

Clone your forked repository to your local machine:

```bash
git clone https://github.com/<your-username>/state-machine.git
```

#### Create a New Branch

Create a new branch for your feature or bug fix:

```bash
git checkout -b feature-name-or-bugfix
```

#### Make Your Changes

Make your changes to the code or documentation. When working on code:

- Follow the existing coding style and conventions.
- Make sure to write unit tests for new features or bug fixes if applicable.

#### Write Conventional Commit Messages

Releases are versioned from commit messages with [semantic-release](https://github.com/semantic-release/semantic-release), using the [Angular convention](https://github.com/angular/angular/blob/main/CONTRIBUTING.md#commit). A `fix:` commit releases a patch, a `feat:` commit releases a minor version, and a `BREAKING CHANGE:` footer releases a major version. Other types, such as `docs:`, `test:`, `ci:` or `chore:`, release nothing.

```bash
git commit -m "fix: keep a stopped machine out of the driver"
```

#### Create a Pull Request

Open a pull request from your fork to the main repository against the `main` branch. In the PR description, provide a clear explanation of what you've done, the issue it addresses, and any relevant details.

### 3. Improving Documentation

We welcome any improvements to the documentation as well. If you spot a typo or think something could be explained better, feel free to submit a pull request with the suggested changes!

### 4. Feature Requests

If you have an idea for a new feature, open an issue and describe the feature in detail. Be sure to explain why you think it would be valuable for other users. If you plan to implement the feature yourself, let us know in the issue before you start so we can discuss the approach.

## Development Setup

The host project stores binary assets (models, images, audio) with [Git LFS](https://git-lfs.com), as `.gitattributes` lists. The package folder and the README images are the exceptions: they stay in plain git, binaries included, because releases publish the package from a split of its folder that leaves `.gitattributes` behind, and anything rendering the README from raw files can't follow an LFS pointer. Keep new binaries in the package small. Unity's text assets, animation clips included, stay in plain git.

Tests run in CI on every pull request that changes the project or the package, on the latest Unity 6000.7 release. Run them in the Editor before submitting a change.

This repository is a Unity project that hosts the package, so the tests have somewhere to run. Open the repository root in Unity 6000.7 or newer: the package needs the Graph Toolkit state machine API, which starts there.

| Path | |
|---|---|
| `Packages/com.mygamedevtools.state-machine` | the package itself |
| `Packages/com.mygamedevtools.state-machine/Runtime` | the runtime: no Graph Toolkit reference, ever |
| `Packages/com.mygamedevtools.state-machine/Editor` | Graph Toolkit authoring, the importer and validation |
| `Packages/com.mygamedevtools.state-machine/FixedInput` | the optional fixed-input bridge, compiled only when fixed-input is installed |
| `Packages/com.mygamedevtools.state-machine/Tests` | edit mode and play mode tests |
| `docs/img` | the README banner, rendered with the design system's `npm run banner` |
| `Assets`, `ProjectSettings` | the host project |

Before changing behaviour, read the contract in the [package README](Packages/com.mygamedevtools.state-machine/README.md#the-contract), and update the README in the same change when a rule moves.

`com.mygamedevtools.fixed-input` is a development dependency of the host project, not of the package. It is there so the optional fixed-input bridge and the sample are compiled and tested; a consumer without fixed-input installs nothing extra and compiles nothing extra. Before submitting a change that touches `FixedInput/`, also check that the package still compiles with fixed-input removed from `Packages/manifest.json`.

Unity 6000.7 adds analyzers for static state and lifecycle methods: types with static fields need `[AutoStaticsCleanup]` or `[NoAutoStaticsCleanup]`, and methods such as `[OnExitingPlayMode]` must live in a `partial` type. Keep the package free of their warnings.

Run the tests from `Window > General > Test Runner`, in both `EditMode` and `PlayMode`. `PerformanceTests` measures a thousand machines and logs the cost per tick; it fails only on an order-of-magnitude regression.

## Code of Conduct

By contributing to this project, you agree to adhere to our [Code of Conduct](https://github.com/mygamedevtools/.github/blob/main/CODE_OF_CONDUCT.md). Please treat everyone with respect and kindness.

## License

By submitting a pull request, you agree that your contributions will be licensed under the same license as the rest of the project ([MIT License](./LICENSE)).
