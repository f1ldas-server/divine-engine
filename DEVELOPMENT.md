# Divine Engine development

**Phase 0, Milestone 6** adds GitHub Actions CI for documentation and future headless .NET checks. Follow [AGENTS.md](AGENTS.md) before making changes.

**Phase 0, Milestone 7 requires approval.** Verify the initial project structure, commit history and synchronization with GitHub in both repositories. Check the original Windows working trees before syncing them. Stop before Phase 1.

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

- Milestone 6 local checks passed for workflow YAML, Bash syntax, valid documentation, broken links and missing or empty files. A simulated CLI verified target selection and failure propagation for restore, build and test. No solution or project exists yet, so actual .NET compilation and tests remain unverified.

- Milestone 5 checks covered Markdown links, milestone consistency and Git diff whitespace. The cloud workspace matched the GitHub history. The original Windows checkout disconnected during Milestone 4 and still needs a sync check before local edits.
- Git for Windows 2.56.1 passed local integrity checks. Ignore checks covered seven generated or private paths and eight paths that should remain trackable, including source, assets and dependency lockfiles.
- For a local check, run `git fsck --full`, then `git diff --check HEAD~1 HEAD`. Use `git check-ignore -v src/App/obj/project.assets.json` to confirm that the build output rule matches.
- Direct Git operations in the initial workspace could not resolve github.com. The empty repositories were initialized locally. The GitHub connector can inspect remote branches and publish commits. Compare the remote branch tip with `git rev-parse HEAD` before editing if direct fetch remains unavailable.
