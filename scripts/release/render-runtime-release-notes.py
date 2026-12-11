#!/usr/bin/env python3
import argparse
from pathlib import Path
import re
import xml.etree.ElementTree as ET


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('commit')
    parser.add_argument('repository')
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    if not re.fullmatch(r'[0-9a-f]{40}(?:[0-9a-f]{24})?', args.commit):
        parser.error('expected an immutable source commit')
    if not re.fullmatch(r'[\w.-]+/[\w.-]+', args.repository):
        parser.error('expected owner/repository')
    root = Path(__file__).resolve().parents[2]
    floor = ET.parse(root / 'src/Miningcore/RuntimeDependencyPolicy.props').findtext('.//MiningcoreRuntimeMinimum')
    if not floor or not re.fullmatch(r'10\.0\.\d+', floor):
        parser.error('invalid .NET runtime policy')
    url = f'https://github.com/{args.repository}/blob/{args.commit}'
    args.output.write_text(
        'Use the Linux x64 archive matching your host: Ubuntu 26.04 (primary) or Ubuntu 22.04 '
        '(compatibility). Ubuntu 24.04 is a source-build target.\n\n'
        f'Install both .NET and ASP.NET Core {floor} or later within .NET 10. '
        'Before stopping the pool, change into the extracted release directory. Set `DOTNET_HOST` '
        'to the absolute dotnet path in the effective systemd ExecStart (normally `/usr/bin/dotnet`). '
        'Run this check as the service account, which needs read access to the release and search '
        'access to every parent directory:\n\n'
        '```sh\n./scripts/release/check-runtime.sh . "$DOTNET_HOST"\n```\n\n'
        'If Ubuntu packages fall below the required versions, defer deployment or follow the '
        f'[private runtime and systemd override procedure]({url}/docs/dependency-security.md#deployment-when-distribution-packages-lag). '
        'Read the packaged `INSTALL.md` and complete the applicable database steps before startup.\n\n'
        f'[Installation and upgrade guide for this build]({url}/docs/releases.md)\n', encoding='utf-8')
