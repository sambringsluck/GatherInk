"""Build reproducible Linux archives with Python's standard library only."""
import gzip
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import tarfile

from core import VERSION

ROOT = Path(__file__).resolve().parent
TARGET = ROOT / 'dist'
NAME = f'GatherInk-{VERSION}-linux'
SCRIPTS = ['gatherink.py', 'core.py', 'x11.py', 'settings.py', 'bubble.py']
LAUNCHER = b'#!/bin/sh\nexec /usr/bin/python3 -B /usr/share/gatherink/gatherink.py "$@"\n'
CONTROL = f"""Package: gatherink
Version: {VERSION}
Section: utils
Priority: optional
Architecture: all
Maintainer: GatherInk contributors <255673018+sambringsluck@users.noreply.github.com>
Depends: python3 (>= 3.9), python3-gi, gir1.2-gtk-3.0 (>= 3.22), python3-xlib
Description: Temporary clipboard composer for Linux desktops
 Use a native floating editor and an explicit shortcut to combine text
 on X11, or use foreground clipboard controls on Wayland.
""".encode()


def bundle(files):
    buffer = BytesIO()
    with tarfile.open(mode='w', fileobj=buffer, format=tarfile.USTAR_FORMAT) as tar:
        for name, data in sorted(files.items()):
            info = tarfile.TarInfo(name)
            info.mode = 0o755 if data.startswith(b'#!') else 0o644
            info.size = len(data)
            info.uname = info.gname = 'root'
            tar.addfile(info, BytesIO(data))
    return gzip.compress(buffer.getvalue(), mtime=0)


def member(name, data):
    # Debian binary package v2, ar header in portable ASCII format.
    header = f'{name:<16}{0:<12}{0:<6}{0:<6}{"100644":<8}{len(data):<10}`\n'
    assert len(header) == 60
    return header.encode() + data + (b'\n' if len(data) % 2 else b'')


def build():
    scripts = {name: (ROOT / name).read_bytes() for name in SCRIPTS}
    license_text = (ROOT.parent / 'LICENSE').read_bytes()
    readme = (ROOT / 'README.md').read_bytes()
    portable = {f'{NAME}/{name}': data for name, data in scripts.items()}
    portable[f'{NAME}/README.md'] = readme
    portable[f'{NAME}/LICENSE'] = license_text
    installed = {f'./usr/share/gatherink/{name}': data for name, data in scripts.items()}
    installed['./usr/bin/gatherink'] = LAUNCHER
    installed['./usr/share/applications/gatherink.desktop'] = (ROOT / 'gatherink.desktop').read_bytes()
    installed['./usr/share/icons/hicolor/scalable/apps/gatherink.svg'] = (ROOT / 'gatherink.svg').read_bytes()
    installed['./usr/share/doc/gatherink/copyright'] = license_text
    installed['./usr/share/doc/gatherink/README.md'] = readme
    deb = (b'!<arch>\n' + member('debian-binary', b'2.0\n')
           + member('control.tar.gz', bundle({'./control': CONTROL}))
           + member('data.tar.gz', bundle(installed)))
    TARGET.mkdir(exist_ok=True)
    for name, data in [(f'{NAME}.tar.gz', bundle(portable)), (f'gatherink_{VERSION}_all.deb', deb)]:
        (TARGET / name).write_bytes(data)
        print(sha256(data).hexdigest(), name)


if __name__ == '__main__':
    build()
