# Code signing policy

**PicoPeg v1.2.8 for Windows is unsigned.** Check the release tag, download source and [SHA-256 manifest](https://github.com/ricardo0wu/PicoPeg/releases/download/v1.2.8/SHA256SUMS.txt). A checksum verifies file integrity against the manifest. It does not establish a publisher identity.

**PicoPeg v1.2.8 Windows 版尚未签名。** 请从[项目发布页](https://github.com/ricardo0wu/PicoPeg/releases/tag/v1.2.8)下载对应架构的文件，核对校验值。Windows 可能显示“未知发布者”。无需安装任何根证书或关闭系统防护。

## Release controls

[ricardo0wu](https://github.com/ricardo0wu) maintains the [repository](https://github.com/ricardo0wu/PicoPeg). The proposed signing team assigns authorship, review of external contributions and signing approval to the repository owner. No public signing authority has been activated for this release. Team members must use multi-factor authentication on GitHub and SignPath. An approver must review source changes, dependencies, build instructions and the exact release tag before approving each request.

The [manual Windows workflow](https://github.com/ricardo0wu/PicoPeg/blob/main/.github/workflows/windows-signing.yml) accepts a version tag on the main branch history. It builds on GitHub-hosted Windows, signs PicoPeg's own executables and libraries including the uninstaller, verifies their publisher and timestamps, then builds and signs the installer separately. Third-party binaries remain as distributed by their authors. Only verified packages qualify for publication as signed downloads.

The proposed provider is [SignPath Foundation](https://signpath.org). For releases approved and signed under that program, the applicable credit is “Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)”. No sponsorship or certificate is claimed for unsigned builds.

## Windows privacy

PicoPeg processes screenshots, pins, annotations, recordings and barcode recognition locally. Text recognition uses Windows OCR and a temporary image, which the app removes after processing. The app keeps the last closed pin in memory for recovery. Files explicitly saved, auto-saved or added to the clothesline persist on disk. Recordings can include the system sound or microphone when the user enables those options. The app does not send captures or telemetry to a PicoPeg server. Windows settings, clipboard sync, shared folders, cloud storage and other apps selected to open or receive a file can affect where it goes.

PicoPeg stores settings and media under the current user's local application data or a directory the user selects. The per-user installer creates a Start menu shortcut and an uninstall entry. Launch at login is optional. Use Windows Installed apps to uninstall. Removing the app leaves user media and preferences intact.

See the [Windows guide](https://github.com/ricardo0wu/PicoPeg/blob/main/windows/docs/README.md) and [third-party notices](https://github.com/ricardo0wu/PicoPeg/blob/main/windows/licenses/THIRD-PARTY.md).
