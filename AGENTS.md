# Divine Engine contributor instructions

These instructions apply throughout `f1ldas-server/divine-engine`.

## Start with the approved work

1. Check the branch, remote and working tree with `git status --short --branch` and `git remote -v`. Fetch from origin and compare the upstream history. Fast-forward only when safe. Preserve uncommitted changes and resolve overlapping work with the user before editing.
2. If direct Git access fails, use the authorized GitHub connector to inspect the branch tip and files at that exact commit. Verify the base before applying changes. Never assume a disconnected checkout is current.
3. Read [DEVELOPMENT.md](DEVELOPMENT.md) first for project status and [ROADMAP.md](ROADMAP.md) for scope. Match the user's explicit approval to one milestone in one phase. A listed next step does not grant approval.
4. Work only on that milestone. Ask before major irreversible design changes or removing existing behavior. Once the acceptance criteria are met, report the result and wait for explicit approval.

## Ownership and design

- Own the reusable C# engine, its tests, tools and benchmarks. Keep windowing, input, rendering, audio, assets, physics, the custom ECS, simulation, procedural generation and scripting infrastructure here.
- Keep the engine buildable and testable without Divine Syntax. Expose a public API. Universe rules, organisms, civilizations, gameplay and game assets belong in the game repository.
- Keep simulation time independent of rendering and camera updates. Separate physics from presentation. Support different levels of simulation detail while leaving the rules for simplifying a world to the game.
- Target .NET 10 and Visual Studio. Follow the planned library choices in DEVELOPMENT.md. Verify versions and API compatibility before adopting each dependency. Use semantic versioning starting at 0.1.0.

Read [ARCHITECTURE.md](ARCHITECTURE.md) when a change touches these boundaries. For approved changes affecting both projects, test, commit and publish the engine first. Document breaking changes and migration steps. Use an adjacent project reference during local integration. Update the game's exact engine revision, adapt callers and verify the pair before publishing the game. Record the tested versions in DEVELOPMENT.md.

## Make and verify a focused change

- Inspect relevant files, history and diffs. Avoid broad scans, repeated reads, speculative rewrites and unrelated formatting. Prefer a small working change with targeted tests. Supply complete files when sharing code in chat.
- Review the diff, including new files. Restore dependencies, compile affected projects and run relevant automated tests when available. Keep GPU checks separate from headless tests. Fix regressions. For documentation changes, check local links, milestone consistency and whitespace. State any checks that could not run.
- Update DEVELOPMENT.md with completed work, structure, decisions, dependencies, compatibility, known issues, test results and the exact next milestone. Keep the changelog and other affected documentation current.
- Stage only intended paths. Review `git diff --cached` and run `git diff --cached --check`. Exclude credentials, keys, private data, generated output and temporary files.
- Commit each coherent change with a descriptive message and push promptly. Use feature branches and pull requests for substantial changes. Verify the remote commit ID. With the connector, require the expected parent and a fast-forward update. Recheck the branch if it moved.
- Preserve local commits if publication fails and report the blocker. Never discard user work, rewrite shared history, delete unmerged branches or bypass branch protection. Never force-push without explicit approval.
- Reserve releases and tags for meaningful tested milestones. Include compatibility and limitations. Obtain approval before deployment or paid package publication.

## Finish and stop

Report the changes, affected files, checks and results, limitations, commit IDs, remote status, run or verification steps and next proposed milestone. Keep it brief. Wait for approval before continuing.
