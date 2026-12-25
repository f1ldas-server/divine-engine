"""Check required project documents and relative inline links without network access."""

import re
import sys
from pathlib import Path
from urllib.parse import unquote, urlsplit

ROOT = Path(__file__).resolve().parents[1]
REQUIRED = {"AGENTS.md", "ARCHITECTURE.md", "CHANGELOG.md", "DEVELOPMENT.md",
            "README.md", "ROADMAP.md", ".gitignore"}
errors = []
links = 0

for name in sorted(REQUIRED):
    path = ROOT / name
    if not path.is_file() or not path.read_text(encoding="utf-8").strip():
        errors.append(f"{name} is missing or empty")

for doc in sorted(ROOT.glob("*.md")):
    for number, line in enumerate(doc.read_text(encoding="utf-8").splitlines(), 1):
        for target in re.findall(r"\]\(([^)\s]+)", line):
            url = urlsplit(target)
            if url.scheme or url.netloc or not url.path:
                continue
            path = (doc.parent / unquote(url.path)).resolve()
            if not path.is_relative_to(ROOT) or not path.exists():
                errors.append(f"{doc.name}:{number} missing local target {target}")
            links += 1

if errors:
    sys.exit("\n".join(errors))
print(f"Verified {len(REQUIRED)} required files and {links} local links.")
