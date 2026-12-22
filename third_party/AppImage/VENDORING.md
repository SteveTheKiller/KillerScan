# AppImage starter

The program at the front of `KillerScan-x86_64.AppImage` mounts the files behind it and runs them. It is not kept in git: `Linux/Package/build-packages.sh` downloads it on every build and refuses any file whose SHA-256 differs.

- Source: https://github.com/AppImage/type2-runtime, release `20251108`, unmodified
- File: https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64
- SHA-256: `2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d`

To update it, change the release and hash here and in `Linux/Package/build-packages.sh`. Its license is `LICENSE.txt`, which the AppImage carries in `usr/share/doc/killerscan`.
