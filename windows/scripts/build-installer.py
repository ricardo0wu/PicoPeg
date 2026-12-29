"""Create the per-user NSIS installer from the tested portable ZIP."""
import json
import os
from pathlib import Path, PureWindowsPath
import re
import shutil
import subprocess
import tempfile
from zipfile import ZipFile


def main():
    scripts = Path(__file__).resolve().parent
    artifacts = scripts.parent / 'artifacts'
    version = (scripts.parents[1] / 'VERSION').read_text().strip()
    if not re.fullmatch(r'\d+\.\d+\.\d+', version):
        raise ValueError('Expected a three-part VERSION')
    filename = f'PicoPeg-v{version}-Windows-x64-Setup.exe'
    compiler = shutil.which(os.environ.get('MAKENSIS', 'makensis'))
    if not compiler:
        raise SystemExit('Install NSIS 3 or set MAKENSIS to its compiler path.')

    with tempfile.TemporaryDirectory(dir=artifacts) as temp:
        stage = Path(temp)
        payload = stage / 'payload'
        with ZipFile(artifacts / 'PicoPeg-win-x64.zip') as archive:
            seen = set()
            for entry in archive.infolist():
                name = entry.filename
                path = PureWindowsPath(name)
                if (path.anchor or '..' in path.parts or name.casefold() in seen
                        or any(c in name for c in '"$\\:\r\n*?<>|')
                        or path.suffix.lower() in {'.pdb', '.user', '.key', '.pem'}
                        or path.name == '.DS_Store'):
                    raise ValueError(f'Unexpected ZIP entry {name!r}')
                seen.add(name.casefold())
            archive.extractall(payload)

        deps = json.loads((payload / 'PicoPeg.deps.json').read_text(encoding='utf-8-sig'))
        if f'PicoPeg/{version}' not in deps['libraries'] or not (payload / 'PicoPeg.exe').is_file():
            raise ValueError('The portable app does not match VERSION. Rebuild the ZIP first.')

        files = sorted(p for p in payload.rglob('*') if p.is_file())
        dirs = sorted((p for p in payload.rglob('*') if p.is_dir()), reverse=True)
        size_kb = (sum(p.stat().st_size for p in files) + 1023) // 1024
        # Remove only shipped files and empty directories, never a user's whole folder.
        with (stage / 'remove-files.nsh').open('w', encoding='utf-8') as manifest:
            for command, paths in [('Delete', files), ('RMDir', dirs)]:
                for p in paths:
                    item = PureWindowsPath(p.relative_to(payload))
                    print(f'    {command} "$INSTDIR\\{item}"', file=manifest)

        shutil.copyfile(scripts.parent / 'ScreenMark.App/Assets/PicoPeg.ico', stage / 'PicoPeg.ico')
        shutil.copyfile(scripts / 'PicoPeg.nsi', stage / 'PicoPeg.nsi')
        flag = '/' if os.name == 'nt' else '-'
        subprocess.run([compiler, flag+'V3', flag+'DVERSION='+version,
                        flag+'DSIZE_KB='+str(size_kb), 'PicoPeg.nsi'], cwd=stage, check=True)
        (stage / filename).replace(artifacts / filename)
        print(artifacts / filename)


if __name__ == '__main__':
    main()
