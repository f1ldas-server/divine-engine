# Divine Engine

Divine Engine is a custom C# engine for large-scale 3D simulations. Its first application is [Divine Syntax](https://github.com/f1ldas-server/divine-syntax). The engine will own reusable systems such as rendering, physics and scheduling. Game rules belong in the game repository.

The target is .NET 10 in Visual Studio on Windows 11. The reference laptop has a Core i5-13420H, an RTX 2050 with 4 GB of VRAM, 16 GB of RAM and a 1920 × 1080 display at 144 Hz.

## Working with this checkout

Keep `divine-engine` and `divine-syntax` as siblings under the same parent directory. Open a terminal at this repository's root and run `git status --short --branch` to check the branch and local changes. Use `git log -2 --oneline` to inspect recent work.

Run `python3 .github/check_docs.py` from the repository root with Python 3.9 or later to check required files and local documentation links. On Windows, use `py -3 .github/check_docs.py`. [GitHub Actions](.github/workflows/ci.yml) runs this check on pushes and pull requests to `main`. There is no .NET solution or executable yet.

- [Development status](DEVELOPMENT.md) records verification results, limitations and the next milestone.
- [Architecture](ARCHITECTURE.md) defines ownership and dependency boundaries.
- [Roadmap](ROADMAP.md) lists the planned phases.
- [Changelog](CHANGELOG.md) tracks unreleased changes.
