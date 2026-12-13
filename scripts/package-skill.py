#!/usr/bin/env python3
"""Package the install-qiklog skill for qiklog.com.

    python3 scripts/package-skill.py DIR      write the downloads, from a claude-plugin checkout
    python3 scripts/package-skill.py --check  fail if the ZIP does not match the page (CI)

The skill lives in its own public repository, https://github.com/qiklog-com/claude-plugin.
Output: www/public/skills. To release a change, raise the version in SKILL.md and
plugin.json there first. Older versions are kept.
"""
import io
import json
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
NAME = "install-qiklog"
OUT = ROOT / "www/public/skills"


def outputs(skill: Path) -> dict[Path, bytes]:
    files = {p.relative_to(skill).as_posix(): p.read_bytes() for p in sorted(skill.rglob("*.md"))}
    version = re.search(r'^  version: "(\d+\.\d+\.\d+)"$', files["SKILL.md"].decode(), re.M).group(1)
    manifest = skill.parent.parent / ".claude-plugin/plugin.json"
    if manifest.is_file() and (plugin := json.loads(manifest.read_text())["version"]) != version:
        sys.exit(f"SKILL.md is {version} but plugin.json is {plugin}.")

    # Stored, with a fixed date, so the same source always gives the same bytes.
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_STORED) as archive:
        for name, data in files.items():
            entry = zipfile.ZipInfo(f"{NAME}/{name}", (2026, 1, 1, 0, 0, 0))
            entry.create_system = 3
            entry.external_attr = 0o644 << 16
            archive.writestr(entry, data)

    result = {OUT / NAME / name: data for name, data in files.items()}
    for extension in ("zip", "skill"):
        result[OUT / f"{NAME}-v{version}.{extension}"] = buffer.getvalue()
    return result


def main() -> None:
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    check = sys.argv[1] == "--check"
    source = OUT / NAME if check else Path(sys.argv[1]) / "plugins/qiklog/skills" / NAME
    if not (source / "SKILL.md").is_file():
        sys.exit(f"No skill in {source}")

    expected = outputs(source)
    copies = {p for p in (OUT / NAME).rglob("*") if p.is_file()}
    stale = [p for p, data in expected.items() if not p.is_file() or p.read_bytes() != data]
    extra = copies - expected.keys()

    if check:
        if stale or extra:
            names = "\n  ".join(str(p.relative_to(ROOT)) for p in [*stale, *extra])
            sys.exit(f"Run scripts/package-skill.py. Out of date:\n  {names}")
        return

    for path in extra:
        path.unlink()
    for path in stale:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(expected[path])
        print(path.relative_to(ROOT))


if __name__ == "__main__":
    main()
