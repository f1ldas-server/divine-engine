# Divine Engine development

**Phase 0, Milestone 5 is complete.** The private repository now has baseline documentation, Git ignore rules and [persistent contributor instructions](AGENTS.md). Follow those instructions before making changes.

**Phase 0, Milestone 6 requires approval.** Configure basic GitHub Actions CI for this repository. Cover the current documentation and plan for restore, build and headless tests once projects exist. Keep GPU-dependent checks separate. Stop before Milestone 7.

## Repository contents

| Path | Purpose |
| --- | --- |
| [AGENTS.md](AGENTS.md) | Scope, ownership, Git workflow, verification and reporting rules |
| [README.md](README.md) | Project scope and local checkout instructions |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Design decisions and integration contract |
| [ROADMAP.md](ROADMAP.md) | Ordered milestones and future phases |
| [CHANGELOG.md](CHANGELOG.md) | Unreleased history |
| [DEVELOPMENT.md](DEVELOPMENT.md) | Current state and resumption point |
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

## Verification and limitations

- Milestone 5 checks covered Markdown links, milestone consistency and Git diff whitespace. The cloud workspace matched the GitHub history. The original Windows checkout disconnected during Milestone 4 and still needs a sync check before local edits.
- Git for Windows 2.56.1 passed local integrity checks. Ignore checks covered seven generated or private paths and eight paths that should remain trackable, including source, assets and dependency lockfiles.
- For a local check, run `git fsck --full`, then `git diff --check HEAD~1 HEAD`. Use `git check-ignore -v src/App/obj/project.assets.json` to confirm that the build output rule matches.
- Direct Git operations in the initial workspace could not resolve github.com. The empty repositories were initialized locally. The GitHub connector can inspect remote branches and publish commits. Compare the remote branch tip with `git rev-parse HEAD` before editing if direct fetch remains unavailable.
- Build and tests are inapplicable at this stage. No source, solution, test project or CI workflow exists. Runtime behavior remains untested.
