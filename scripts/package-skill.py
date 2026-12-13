#!/usr/bin/env python3
"""Package the install-qiklog skill for qiklog.com.

    python3 scripts/package-skill.py          write the downloads
    python3 scripts/package-skill.py --check  fail if they do not match the source (CI)

Source: plugins/qiklog/skills/install-qiklog. Output: www/public/skills. To release a
change, raise the version in SKILL.md and plugin.json first. Older versions are kept.
"""
import io
import json
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLUGIN = ROOT / "plugins/qiklog"
SKILL = PLUGIN / "skills/install-qiklog"
OUT = ROOT / "www/public/skills"


def outputs() -> dict[Path, bytes]:
    files = {p.relative_to(SKILL).as_posix(): p.read_bytes() for p in sorted(SKILL.rglob("*.md"))}
    version = re.search(r'^  version: "(\d+\.\d+\.\d+)"$', files["SKILL.md"].decode(), re.M).group(1)
    plugin_version = json.loads((PLUGIN / ".claude-plugin/plugin.json").read_text())["version"]
    if plugin_version != version:
        sys.exit(f"SKILL.md is {version} but plugin.json is {plugin_version}.")

    # Stored, with a fixed date, so the same source always gives the same bytes.
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_STORED) as archive:
        for name, data in files.items():
            entry = zipfile.ZipInfo(f"{SKILL.name}/{name}", (2026, 1, 1, 0, 0, 0))
            entry.create_system = 3
            entry.external_attr = 0o644 << 16
            archive.writestr(entry, data)

    result = {OUT / SKILL.name / name: data for name, data in files.items()}
    for extension in ("zip", "skill"):
        result[OUT / f"{SKILL.name}-v{version}.{extension}"] = buffer.getvalue()
    return result


def main() -> None:
    expected = outputs()
    copies = {p for p in (OUT / SKILL.name).rglob("*") if p.is_file()}
    stale = [p for p, data in expected.items() if not p.is_file() or p.read_bytes() != data]
    extra = copies - expected.keys()

    if "--check" in sys.argv:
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
