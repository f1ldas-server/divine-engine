# Divine Engine development

**Phase 0, Milestone 7** verified the initial repository structure and history against GitHub from the cloud checkout. The original Windows checkout still needs verification. Read [AGENTS.md](AGENTS.md) before making changes.

**Next, pending approval** — Engine Phase 1, Milestone 1. Create the .NET 10 solution and project structure. Leave the application lifecycle and window for later milestones.

## Repository contents

| Path | Purpose |
| --- | --- |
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

The target is C# on .NET 10 with Visual Studio. The first planned engine version is **0.1.0** under semantic versioning. There is no release or compatible game revision yet.

| Area | Planned technology |
| --- | --- |
| Window, input and rendering | OpenTK and OpenGL |
| Physics | BepuPhysics v2 |
| Debug interface | ImGui.NET |
| Audio | OpenAL |
| Scripting | Roslyn C# scripting |
| Entity storage and queries | Custom ECS |

No packages have been installed or pinned. Verify concrete versions and API compatibility in the milestone that introduces each dependency. The engine must remain buildable without Divine Syntax.

## Continuous integration

CI runs on pushes and pull requests to `main`, and manually from the Actions tab. One Ubuntu job uses read-only repository access. The workflow pins checkout v7.0.1 and setup-dotnet v6.1.0 by commit.

Run `python3 .github/check_docs.py` from the repository root with Python 3.9 or newer. It checks seven required files and relative inline links in root Markdown files. External sites and section anchors are outside its scope.

With a C# project present, CI installs the .NET 10 SDK, restores each tracked solution, builds Release and runs VSTest without rebuilding. Include all projects in the solution. Without a solution, CI targets each tracked C# project. Mark GPU-dependent tests with the `GPU` value for `Category` or `TestCategory` and run them separately on suitable hardware.

## Verification and limitations

- The cloud checkout and private GitHub branch `main` agreed on all nine tracked files and the four commits through `f222b79` before the milestone report. The working tree was clean. Git integrity and documentation checks passed. [GitHub Actions](https://github.com/f1ldas-server/divine-engine/actions/runs/51826759120) passed and skipped the .NET steps because there are no C# projects.
- Earlier checks covered ignore rules, broken documentation links, missing files, workflow syntax and simulated .NET command failures. Compilation and runtime behavior remain untested.
- Direct fetch in the cloud failed certificate validation. The GitHub connector supplied the branch, history and file IDs for comparison. Keep certificate verification enabled.

### Resume on Windows

The original Windows checkout disconnected during Milestone 4. Before editing it, check `git status --short --branch` and `git remote -v`. Confirm that `origin` points to `https://github.com/f1ldas-server/divine-engine.git`. Fetch with `git fetch origin` and inspect `git log --oneline --left-right HEAD...origin/main`.

On a clean `main` with no local-only commits, run `git merge --ff-only origin/main`. Preserve any local work and investigate divergence before proceeding. Confirm that `git rev-parse HEAD origin/main` prints identical IDs, then run `git fsck --full --strict` and the documentation check above.
