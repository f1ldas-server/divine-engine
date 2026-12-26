# Divine Engine development

**Phase 1, Milestone 7 is complete.** Applications can opt into lifecycle logging. The desktop sample writes [session logs](README.md#find-a-session-log) and reports managed failures. Read [AGENTS.md](AGENTS.md) before making changes.

The [sample](README.md#configure-the-sample) uses the package-free .NET 10 configuration store. Existing applications need no changes. **Phase 2, Milestone 1 (shaders) awaits approval.**

## Repository contents

| Path | Purpose |
| --- | --- |
| [Divine.Engine.slnx](Divine.Engine.slnx) | Visual Studio and CLI solution |
| [global.json](global.json) | Stable .NET 10 SDK selection |
| [Engine project](src/Divine.Engine/Divine.Engine.csproj) | Class library with no package or game dependencies |
| [Configuration store](src/Divine.Engine/ConfigurationStore.cs) | JSON defaults, validation, diagnostics and explicit saves |
| [Configuration tests](tests/Divine.Engine.Tests/ConfigurationStoreTests.cs) | File preservation, failed writes and round trips |
| [Window configuration](samples/Divine.Window/WindowConfiguration.cs) | Startup settings and frame cap persistence |
| [EngineApplication](src/Divine.Engine/EngineApplication.cs) | Single-use run loop, stop requests and shutdown |
| [Frame clock](src/Divine.Engine/FrameClock.cs) | Presentation timestamps, frame count, delta, FPS and software limits |
| [Frame clock tests](tests/Divine.Engine.Tests/FrameClockTests.cs) | Deterministic timing, reset and pacing checks |
| [Engine logger](src/Divine.Engine/EngineLogger.cs) | Log levels, UTC events and independent output callbacks |
| [Logger tests](tests/Divine.Engine.Tests/EngineLoggerTests.cs) | Filtering, startup, cleanup, failure order and broken outputs |
| [Lifecycle tests](tests/Divine.Engine.Tests/EngineApplicationTests.cs) | Callback ordering, cancellation, reentry and failure handling |
| [Desktop project](src/Divine.Engine.Desktop/Divine.Engine.Desktop.csproj) | OpenTK dependencies and core project reference |
| [WindowApplication](src/Divine.Engine.Desktop/WindowApplication.cs) | Native events, framebuffer presentation and disposal |
| [Input state](src/Divine.Engine/Input/InputState.cs) and [codes](src/Divine.Engine/Input/Key.cs) | Per-update transitions, motion and wheel deltas |
| [Window input](src/Divine.Engine.Desktop/WindowInput.cs) | Native events, focus and cursor capture |
| [Moga White cursors](src/Divine.Engine.Desktop/Cursors/README.md) | Embedded artwork, source credit and distribution caveat |
| [Input tests](tests/Divine.Engine.Tests/InputStateTests.cs) | Headless state and focus checks |
| [Window sample](samples/Divine.Window/Program.cs) | Runnable launcher, frame rate modes and cursor controls |
| [Sample diagnostics](samples/Divine.Window/SampleDiagnostics.cs) | Local session files, standard error, exit code and Windows error dialog |
| [Window smoke check](.github/check_window.py) | Virtual-display integration check |
| [Test project](tests/Divine.Engine.Tests/Divine.Engine.Tests.csproj) | MSTest runner and project reference to the library |
| [Assembly tests](tests/Divine.Engine.Tests/EngineAssemblyTests.cs) | Load, target framework, output type and dependency checks |
| [AGENTS.md](AGENTS.md) | Scope, ownership, Git workflow, verification and reporting rules |
| [README.md](README.md) | Project scope and local checkout instructions |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Design decisions and integration contract |
| [ROADMAP.md](ROADMAP.md) | Ordered milestones and future phases |
| [CHANGELOG.md](CHANGELOG.md) | Unreleased history |
| [DEVELOPMENT.md](DEVELOPMENT.md) | Current state and resumption point |
| [CI workflow](.github/workflows/ci.yml) | GitHub Actions triggers, SDK setup and headless checks |
| [Documentation check](.github/check_docs.py) | Required files and local links in root Markdown documents |
| [.gitignore](.gitignore) | Local settings, build output, test artifacts and environment overrides |

## Dependencies and compatibility

The core library targets `net10.0` and sets its initial version to **0.1.0**. No release or compatible game revision exists yet. The SDK policy selects the latest stable .NET 10 feature band from 10.0.100 onward.

The desktop library targets `net10.0` and uses OpenTK.Windowing.Desktop and OpenTK.Graphics 4.9.4. The sample references the desktop library. From the repository root, run `dotnet run --project samples/Divine.Window --configuration Release` on a desktop with OpenGL 3.3 core support.

The test project uses Microsoft.NET.Test.Sdk 18.0.1 with MSTest.TestFramework and MSTest.TestAdapter 4.0.2. These packages stay in the test project. The following systems are planned.

| Area | Planned technology |
| --- | --- |
| Rendering | OpenTK and OpenGL |
| Physics | BepuPhysics v2 |
| Debug interface | ImGui.NET |
| Audio | OpenAL |
| Scripting | Roslyn C# scripting |
| Entity storage and queries | Custom ECS |

Verify package versions and API compatibility in the milestone that introduces each engine dependency. The engine must remain buildable without Divine Syntax.

## Continuous integration

CI runs on pushes and pull requests to `main`, and manually from the Actions tab. One Ubuntu job uses read-only repository access. The workflow pins checkout v7.0.1 and setup-dotnet v6.1.0 by commit.

Run `python3 .github/check_docs.py` from the repository root with Python 3.9 or newer. It checks seven required files and relative inline links in root Markdown files. External sites and section anchors are outside its scope.

CI restores [Divine.Engine.slnx](Divine.Engine.slnx), builds Release and runs VSTest without rebuilding. Keep all projects in the solution. Mark GPU-dependent tests with the `GPU` value for `Category` or `TestCategory` and run them separately on suitable hardware. See the [README](README.md) for local commands.

The separate desktop smoke step runs the built sample under Xvfb with Mesa software OpenGL. The check uses the Ubuntu system Python with python3-xlib and a 24-bit X11 display. See the [CI workflow](.github/workflows/ci.yml) for the exact command.

## Verification and limitations

- [Milestone 7 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51922485704) built Release with zero warnings and errors. All 39 headless tests passed. Xvfb verified that the F2 cap survives a restart and invalid settings remain untouched. Unavailable storage did not prevent clean exit. Native Windows behavior remains unverified.
- [Milestone 6 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51835328607) built Release with zero warnings and zero errors. All 29 headless tests passed. Xvfb verified session files, normal shutdown, input, cursor animation and frame timing. Unsupported OpenGL and missing display checks verified stack traces, standard error and exit code 1. A blocked log path still allowed normal window operation.
- The [desktop host](ARCHITECTURE.md#desktop-window) assumes sole ownership of the GLFW error callback. The Windows dialog needs a manual check on Windows. The sample keeps log files until manually removed.
- Software caps are upper bounds. The virtual display cannot verify physical VSync or laptop performance. See [frame timing](ARCHITECTURE.md#frame-timing) for the reset and sampling rules.
- No new packages or game changes. The engine uses physical key positions and client-area 32 × 32 cursors. The original Windows machine and high-DPI behavior remain unverified. Confirm the [artwork terms](src/Divine.Engine.Desktop/Cursors/README.md) before public distribution.
- Direct fetch in the cloud failed certificate validation. The GitHub connector supplied the branch, history and file IDs for comparison. Keep certificate verification enabled.

### Resume on Windows

If using a downloaded ZIP, extract the updated archive into a fresh folder and run the [sample](README.md#open-the-sample-window) from the directory containing Divine.Engine.slnx.

The original Windows Git checkout disconnected during Milestone 4. Before editing it, check `git status --short --branch` and `git remote -v`. Confirm that `origin` points to `https://github.com/f1ldas-server/divine-engine.git`. Fetch with `git fetch origin` and inspect `git log --oneline --left-right HEAD...origin/main`.

On a clean `main` with no local-only commits, run `git merge --ff-only origin/main`. Preserve any local work and investigate divergence before proceeding. Confirm that `git rev-parse HEAD origin/main` prints identical IDs, then run `git fsck --full --strict` and the documentation check above.
