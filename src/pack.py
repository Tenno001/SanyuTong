"""Offline build helper. Only ship the pinned runtime and explicit file list."""
from contextlib import ExitStack
from pathlib import Path, PurePosixPath
from hashlib import sha256
import shutil
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[1]
BINARIES = ['Sanyu.exe', 'Sanyu64.dll', 'Sanyu32.dll']
RUNTIME = {name: h for h, name in (line.split(' ', 1) for line in
    (ROOT / 'Runtime.sha256').read_text('utf-8-sig').splitlines())}
DATA = (ROOT / 'PackageFiles.txt').read_text('utf-8-sig').splitlines()
FILES = sorted([*RUNTIME, *DATA, *BINARIES])


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(file):
    h = sha256()
    with file.open('rb') as r:
        for chunk in iter(lambda: r.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest().upper()


def prepare(stage, runtime):
    # Accept an existing Files directory or the single-file distribution itself.
    # Never execute downloaded binaries to obtain the runtime.
    with ExitStack() as stack:
        archive = None if runtime.is_dir() else stack.enter_context(zipfile.ZipFile(runtime))
        for name, expected in RUNTIME.items():
            target = stage / name
            target.parent.mkdir(exist_ok=True, parents=True)
            with (archive.open(name) if archive else (runtime / name).open('rb')) as r, target.open('xb') as w:
                shutil.copyfileobj(r, w, 1024 * 1024)
            require(digest(target) == expected, 'Runtime SHA-256 mismatch: ' + name)
    for name in DATA:
        target = stage / name
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / name, target)
    print('Verified runtime:', len(RUNTIME), 'files. Included data:', len(DATA))


def manifest(stage, output):
    with output.open('x', encoding='ascii', newline='\n') as w:
        for name in FILES:
            if name in RUNTIME:
                require(digest(stage / name) == RUNTIME[name], 'Runtime modified: ' + name)
            w.write(digest(stage / name) + ' ' + name + '\n')


def pack(stage, stub, output):
    require(not output.exists(), 'Refusing to overwrite an existing installer')
    tmp = output.with_suffix('.partial')
    with stub.open('rb') as r, tmp.open('xb') as w:
        shutil.copyfileobj(r, w)
    # ZipFile append mode stores absolute file offsets for the .NET reader.
    with zipfile.ZipFile(tmp, 'a', zipfile.ZIP_DEFLATED, compresslevel=2) as z:
        for name in FILES:
            z.write(stage / name, name, compress_type=zipfile.ZIP_STORED if name.endswith(".gguf") else zipfile.ZIP_DEFLATED)
    tmp.rename(output)
    print('Embedded payload:', len(FILES), 'files')


def portable(stage, output):
    """Create a standalone translation window, without TIPs or test programs."""
    require(not output.exists(), 'Refusing to overwrite an existing archive')
    files = sorted([*RUNTIME, *DATA, 'Sanyu.exe'])
    suffix = '-portable-win-x64.zip'
    require(output.name.endswith(suffix), 'Unexpected archive name')
    prefix = output.name.removesuffix(suffix) + '/'
    tmp = output.with_suffix('.partial')
    with zipfile.ZipFile(tmp, 'x', zipfile.ZIP_DEFLATED, compresslevel=2) as archive:
        for name in files:
            method = zipfile.ZIP_STORED if name.endswith('.gguf') else zipfile.ZIP_DEFLATED
            archive.write(stage / name, prefix + name, compress_type=method)
    with zipfile.ZipFile(tmp) as archive:
        require(archive.namelist() == [prefix + name for name in files], 'Unexpected portable files')
        for name in files:
            h = sha256()
            with archive.open(prefix + name) as reader:
                for chunk in iter(lambda: reader.read(1024 * 1024), b''):
                    h.update(chunk)
            expected = RUNTIME[name] if name in RUNTIME else digest(stage / name)
            require(h.hexdigest().upper() == expected, 'Portable file mismatch: ' + name)
    tmp.rename(output)
    print('Verified portable archive:', len(files), 'files')


if __name__ == '__main__':
    require(len({name.lower() for name in FILES}) == len(FILES), 'Duplicate paths')
    for name in FILES:
        require(name and not PurePosixPath(name).is_absolute() and '..' not in PurePosixPath(name).parts
                and ':' not in name and '\\' not in name, 'Invalid path: ' + name)
    {'prepare': prepare, 'manifest': manifest, 'pack': pack, 'portable': portable}[sys.argv[1]](*map(Path, sys.argv[2:]))
