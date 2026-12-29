"""Create the per-user NSIS installer from the tested portable ZIP."""
import argparse
import json
import os
from pathlib import Path, PureWindowsPath
import re
import shutil
import struct
import subprocess
import tempfile
from zipfile import ZipFile


def check_machine(path, architecture):
    with path.open('rb') as binary:
        if binary.read(2) != b'MZ':
            raise ValueError(f'Not a Windows executable: {path.name}')
        binary.seek(60)
        binary.seek(struct.unpack('<I', binary.read(4))[0])
        if binary.read(4) != b'PE\0\0' or binary.read(2) != struct.pack('<H', {'arm64': 0xaa64, 'x64': 0x8664}[architecture]):
            raise ValueError(f'Expected {architecture} binary: {path.name}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--arch', choices=('x64', 'arm64'), default='x64')
    parser.add_argument('--archive', type=Path, help='Use a verified portable ZIP')
    parser.add_argument('--output-dir', type=Path, help='Keep staged installers separate from local packages')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--export-uninstaller', type=Path, help='Only create the standalone uninstaller for signing')
    mode.add_argument('--embed-uninstaller', type=Path, help='Embed a previously verified uninstaller')
    args = parser.parse_args()
    scripts = Path(__file__).resolve().parent
    artifacts = scripts.parent / 'artifacts'
    version = (scripts.parents[1] / 'VERSION').read_text().strip()
    if not re.fullmatch(r'\d+\.\d+\.\d+', version):
        raise ValueError('Expected a three-part VERSION')
    filename = f'PicoPeg-v{version}-Windows-{args.arch}-Setup.exe'
    compiler = shutil.which(os.environ.get('MAKENSIS', 'makensis'))
    if not compiler:
        raise SystemExit('Install NSIS 3 or set MAKENSIS to its compiler path.')

    with tempfile.TemporaryDirectory(dir=artifacts) as temp:
        stage = Path(temp)
        payload = stage / 'payload'
        with ZipFile(args.archive or artifacts / f'PicoPeg-win-{args.arch}.zip') as archive:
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

        if not deps['runtimeTarget']['name'].endswith('/win-' + args.arch):
            raise ValueError('Wrong portable runtime identifier')
        check_machine(payload / 'PicoPeg.exe', args.arch)
        check_machine(payload / 'coreclr.dll', args.arch)
        check_machine(payload / 'RecordingWorker/ScreenMark.Recording.Worker.exe', 'x64')
        if (payload / 'Uninstall.exe').exists():
            raise ValueError('Unexpected embedded uninstaller in portable ZIP')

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
        defines = [flag+'DVERSION='+version, flag+'DARCH='+args.arch, flag+'DSIZE_KB='+str(size_kb)]
        if os.name == 'nt':
            defines.append(flag+'DWINDOWS_COMPILER')
        if args.export_uninstaller:
            defines.append(flag+'DEXPORT_UNINSTALLER')
        elif args.embed_uninstaller:
            shutil.copyfile(args.embed_uninstaller, stage / 'verified-uninstaller.exe')
            defines.append(flag+'DEMBED_UNINSTALLER')
        subprocess.run([compiler, flag+'V3', *defines, 'PicoPeg.nsi'], cwd=stage, check=True)
        if args.export_uninstaller:
            args.export_uninstaller.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(stage / 'unsigned-uninstaller.exe', args.export_uninstaller)
            print(args.export_uninstaller)
        else:
            target = (args.output_dir or artifacts) / filename
            (stage / filename).replace(target)
            print(target)


if __name__ == '__main__':
    main()
