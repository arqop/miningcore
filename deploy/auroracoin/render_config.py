#!/usr/bin/env python3
"""Render Miningcore runtime config from .env without executing shell code."""

from __future__ import annotations

import json
import os
import re
import stat
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
ENV_FILE = ROOT / ".env"
TEMPLATE_FILE = ROOT / "config.template.json"
OUTPUT_DIR = ROOT / "config"
OUTPUT_FILE = OUTPUT_DIR / "config.json"
TOKEN = re.compile(r"\$\{([A-Z0-9_]+)\}")


def read_env_file(path: Path) -> dict[str, str]:
    values: dict[str, str] = {}
    for line_number, raw_line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        key, separator, value = line.partition("=")
        if not separator or not key.strip():
            raise ValueError(f"Invalid .env entry on line {line_number}")
        key = key.strip()
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1]:
            if value[0] == "'":
                value = value[1:-1].replace("\\'", "'").replace("\\\\", "\\")
            elif value[0] == '"':
                value = json.loads(value)
        if "\n" in value or "\r" in value:
            raise ValueError(f"Newlines are not supported in .env value {key}")
        values[key] = value
    return values


def render_value(value: object, env: dict[str, str]) -> object:
    if isinstance(value, str):
        def replace(match: re.Match[str]) -> str:
            key = match.group(1)
            if key not in env or not env[key]:
                raise ValueError(f"Missing {key} in .env")
            if "CHANGE_ME" in env[key]:
                raise ValueError(f"Replace placeholder value for {key}")
            return env[key]
        return TOKEN.sub(replace, value)
    if isinstance(value, list):
        return [render_value(item, env) for item in value]
    if isinstance(value, dict):
        return {key: render_value(item, env) for key, item in value.items()}
    return value


def main() -> int:
    if os.geteuid() != 0:
        print("Run as root so config can be owned by root:10001.", file=sys.stderr)
        return 1
    try:
        env = read_env_file(ENV_FILE)
        if not env.get("POSTGRES_PASSWORD") or "CHANGE_ME" in env["POSTGRES_PASSWORD"]:
            raise ValueError("Set POSTGRES_PASSWORD in .env")
        if not env.get("POOL_UI_SOURCE"):
            raise ValueError("Set POOL_UI_SOURCE in .env")
        template = json.loads(TEMPLATE_FILE.read_text(encoding="utf-8"))
        required = set(TOKEN.findall(json.dumps(template)))
        missing = sorted(key for key in required if not env.get(key) or "CHANGE_ME" in env[key])
        if missing:
            raise ValueError("Set required .env values: " + ", ".join(missing))
        rendered = render_value(template, env)
        OUTPUT_DIR.mkdir(mode=0o750, parents=True, exist_ok=True)
        os.chmod(OUTPUT_DIR, 0o750)
        os.chown(OUTPUT_DIR, 0, 10001)
        temporary = OUTPUT_DIR / "config.json.tmp"
        try:
            temporary.write_text(json.dumps(rendered, indent=2) + "\n", encoding="utf-8")
            os.chmod(temporary, 0o640)
            os.chown(temporary, 0, 10001)
            os.replace(temporary, OUTPUT_FILE)
        finally:
            temporary.unlink(missing_ok=True)
        os.chmod(ENV_FILE, stat.S_IRUSR | stat.S_IWUSR)
        os.chown(ENV_FILE, 0, 0)
    except (OSError, ValueError, json.JSONDecodeError) as error:
        print(f"Cannot render Miningcore config: {error}", file=sys.stderr)
        return 1
    print(f"Rendered {len(rendered['pools'])} pools to config/config.json (root:10001, mode 0640).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
