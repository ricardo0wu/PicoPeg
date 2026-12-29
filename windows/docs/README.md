# PicoPeg 小木夹 · Windows

[Code signing policy](CODE_SIGNING.md) · [v1.2.8 下载与校验值 / Downloads](https://github.com/ricardo0wu/PicoPeg/releases/tag/v1.2.8)

## 开始使用 / Getting started

PicoPeg 沿用 ScreenMark 的设置和晾衣架目录。升级前请从托盘退出旧版。如果启用了登录时启动，请先在旧版中关闭，再在新版中重新启用。

PicoPeg keeps your ScreenMark preferences and clothesline. Quit the old app from the tray before upgrading. If you use Launch at login, turn it off in the old app and enable it again in PicoPeg.

Intel 和 AMD 电脑使用 x64 包，支持 Windows 10 22H2 和 Windows 11。苹果芯片 Mac 上的 Parallels 虚拟机和其他 Windows 11 ARM64 设备请选择 ARM64 包。完整解压后，以普通用户启动 PicoPeg.exe，保留所有子目录。工具条首次显示在当前工作区底部居中。拖动左端手柄可保存位置。点击画笔、箭头或文字即可在桌面上标注。颜色和笔宽在同一条工具栏上。点「…」使用放大镜、聚光灯和按键显示。

Choose x64 for Windows 10 22H2 or Windows 11 on Intel and AMD. Choose ARM64 for Windows 11 on Arm, including Parallels on Apple silicon. Extract the entire archive and run PicoPeg.exe as a standard user. Keep all subdirectories. A new toolbar starts at the bottom center of the work area. Drag its left grip to save a position. Choose a pen, arrow or text tool to draw on the desktop. Colors and width stay on the same toolbar. Use the More menu for the magnifier, spotlight and keystrokes.

- 选择文字工具（`T`）后点击画布，按 `Ctrl+A` 全选、`Ctrl+X` 剪切、`Ctrl+C` 复制、`Ctrl+V` 粘贴。粘贴会替换选中内容并保留换行。`Ctrl+Z` 撤销，`Ctrl+Y` 或 `Ctrl+Shift+Z` 重做。调整颜色或笔宽后，这些快捷键仍作用于打开的文字框。按 `Enter` 提交，`Shift+Enter` 换行。
- Select Text (`T`) and click the canvas. Use `Ctrl+A` to select all, `Ctrl+X` to cut, `Ctrl+C` to copy and `Ctrl+V` to paste. Pasting preserves line breaks and replaces selected text. Use `Ctrl+Z` to undo and `Ctrl+Y` or `Ctrl+Shift+Z` to redo. These shortcuts still work on the open annotation after you change a color or stroke width. Press `Enter` to finish or `Shift+Enter` for a new line.
- 区域截图用浮条、托盘“区域截图”或默认 Ctrl+Alt+2。拖动框选，单击或右键选窗口，Esc 取消。托盘“全桌面截图”会立即截取整个虚拟桌面。
- Use the toolbar, the tray’s Region capture command or the default Ctrl+Alt+2. Drag a region, click or right-click a window, or press Escape to cancel. Capture entire desktop immediately captures all screens.
- 松开鼠标即可在原选区直接标注。点绿色对勾或按 Enter 复制，Ctrl+S 保存，图钉贴图，金色衣架悬挂。双击贴图原位编辑，对勾应用修改，Esc 保留原图。关闭内容窗口后可从浮条或托盘继续操作，完全退出请用托盘“退出”。
- Annotate the selected area in place. Press Enter or click the green checkmark to copy, Ctrl+S to save, the pin to float, or the gold hanger to add it to the clothesline. Double-click a pin to edit it. Confirm to update the same pin or press Esc to keep the original.
- 桌面标注获得焦点时，Ctrl+F10 显隐绘制工具，Ctrl+F11 切换锁定穿透。启用按住 Shift 临时穿透后，失焦时会等当前鼠标点击松开再恢复绘制。
- With drawing focused, Ctrl+F10 toggles tools and Ctrl+F11 toggles locked click-through. When temporary Shift click-through is enabled, a click that transfers focus stays with the receiving window until release.
- 晾衣架保留顺序和内容。拖出可复制文件，“复制全部”会写入系统剪贴板。收衣可将受管文件移入回收站。录制成功后加入晾衣架，是否复制文件由偏好设置控制。
- The clothesline keeps items in order across launches. Drag out to copy files. Copy all replaces the system clipboard with an ordered file list. Removing managed files can send them to the Recycle Bin. Completed recordings are added to the clothesline. Automatic file copying is configurable.

## Interface

![Windows 悬浮工具条 / Drawing toolbar](images/toolbar-active.png)

![Windows 框选标注 / Annotate in place](images/in-place-zh.png)

[英文版截图 / English capture](images/in-place-en.png) · [中文偏好设置](images/preferences-zh.png) · [Preferences in English](images/preferences-en.png)

## 构建与验证 / Build and verification

从仓库根目录使用 .NET SDK 10.0.405 执行 `DOTNET=/absolute/path/dotnet bash windows/scripts/package.sh`。脚本执行跨平台回归，按锁文件还原并打包实际 Studio 和 Recording 项目。以包内 SOURCE-COMMIT.txt 和包外 SHA256SUMS.txt 识别具体交付。

Run the command above from the repository root with .NET SDK 10.0.405. The package script runs portable checks, restores locked dependencies and builds the integrated Studio and Recording implementations. Match SOURCE-COMMIT.txt to the external checksum manifest.

**历史实测 60db27e / Tested baseline 60db27e** — 本机 Parallels Windows 11 ARM64 普通用户运行 x64 包。中文无参数启动、拖选后贴图与挂架、贴图编辑后悬挂、失焦取消、关闭再用和重启保留均经过外部鼠标键盘操作。该构建默认位置可能遮挡绘制第二排或恢复按钮，Ctrl+F10 可找回绘制工具，拖动浮条可让开。后续构建的验收以对应 ZIP 外部报告为准。

On the Windows 11 ARM64 VM, an ordinary user ran the x64 package from revision 60db27e. External mouse and keyboard checks covered region selection, Pin, Hang, editing a pin and hanging the result, focus loss, closing and reusing windows, and restart persistence. Its toolbar could overlap a second row or recovery controls. Ctrl+F10 restored the tools and dragging the toolbar cleared the overlap. Use the matching external report for later revisions.

上述基线的独立主包自检和 Windows STA 测试分别输出 13、73 条 PASS，两个进程均以 0 退出。内部测试、实点结果与其他版本分开记录。未由此验证所有多屏 DPI 组合、原生 x64 机器、系统和麦克风音频、真实登录启动或用户剪贴板。

The baseline host self-test and Windows STA suite reported 13 and 73 PASS lines respectively, both with exit code 0. These checks are separate from external interaction tests. They do not establish mixed-DPI coverage, native x64 results, system or microphone audio, actual sign-in startup or use of the user's clipboard.

## Runtime prerequisites / 运行前置条件

The ZIP includes .NET 10 for the selected host architecture. Both packages use an x64 recording worker, which runs under x64 emulation on Windows 11 on Arm. Recording runs in RecordingWorker/ScreenMark.Recording.Worker.exe (.NET Framework 4.8, built into the supported Windows versions) with its configuration, ScreenRecorderLib.dll and MIT license. The mixed-mode DLL is deliberately excluded from the .NET 10 process.

ZIP 内含与主程序架构匹配的 .NET 10 运行时。两种安装包均使用独立的 x64 录屏进程，在 Windows 11 ARM64 上通过系统的 x64 兼容层运行。录屏后端需要 Windows 自带 .NET Framework 4.8、Media Foundation，以及 Microsoft Visual C++ x64 运行库。未捆绑、复制或安装任何 VC++ 组件。缺件会显示明确录屏错误，其他功能仍可使用；不能将此包称为无需前置组件的全新机器录屏认证包。

If dependencies are missing, use Microsoft's [official Visual C++ runtime guidance](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/) and [official x64 installer](https://aka.ms/vc14/vc_redist.x64.exe). Installing it is a separate user/admin action; PicoPeg does not elevate or install it. Windows N/KN may also require the official Media Feature Pack. No prerequisites were installed or changed during this task.

## Isolated self-check / 隔离自检

`PicoPeg.exe --self-test C:\unique\temporary\evidence` bypasses normal tray settings and hotkeys, renders only its own WPF content (including shelf and selection test windows), probes the worker using EXIT only, writes PNG/text evidence, and exits. It never sends START, records audio, reads clipboard, or takes a desktop screenshot. Check the actual process exit code, require the expected final PASS markers in self-test.txt and reject any FAIL entry. The exit code alone cannot establish success.

Separate Studio STA tests use injected image/pointer input. RecordingHarness `--isolated-self-check` verifies a process-owned HWND with audio and pointer capture disabled and no desktop fallback. Neither these checks nor ARM64 x64 emulation results certify mixed-DPI multi-monitor selection, native x64 hardware capture, screen-region panning, or microphone/system audio.

## 登录启动与数据目录 / Launch at login and data folders

把整个 ZIP 解压到长期保留的固定目录，运行其中的 `PicoPeg.exe`，不要在压缩包或临时目录内启动。打开齿轮或托盘的「快捷键设置」，勾选「登录时启动」并保存。下次当前用户登录时，Windows 会按 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `ScreenMark` 字符串启动带双引号的完整程序路径。取消勾选并保存会移除该值。移动或删除程序前请先关闭此开关，移动后从新路径重新启用。开关核对当前可执行文件的注册路径，Windows 启动应用禁用状态或组织策略仍可能阻止实际启动。

Extract the full ZIP to a permanent folder. In Preferences, enable Launch at login and save. This registers the quoted absolute path of this copy of PicoPeg.exe in the current user's Run key. Disable and save before moving or removing it, then enable from its new location. Windows startup restrictions may still apply.

普通模式继续使用 `%LOCALAPPDATA%\ScreenMark` 下的 `Media`、`studio.json` 和 `Recording`。测试时只给子进程指定 `SCREENMARK_DATA_ROOT` 到新的独立目录。该目录直接存放主设置、晾衣架索引、默认媒体及 `studio.json`，其 `Recording` 子目录存放录制偏好和诊断日志。自动截图和录制输出目录须位于此根内。此模式使用根内的 `login-startup.json` 模拟登录项，不读写真实 Run 项，也不会在登录时启动。隔离目录不会隔离系统剪贴板、截图范围或快捷键。测试前请在根内预设 `settings.json` 为 `{"Shortcuts":{},"RecordingAutoCopy":false}`，仅在专用场景使用截图和录屏功能。

## Building the installer

From the repository root, run `bash windows/scripts/package.sh` on macOS or `./windows/scripts/package.ps1` in PowerShell with the .NET SDK specified in `windows/global.json`. Both scripts run the portable tests and produce `windows/artifacts/PicoPeg-win-x64.zip` by default. To produce `PicoPeg-win-arm64.zip`, pass `arm64` on macOS or `-Architecture arm64` in PowerShell.

With Python 3 and NSIS 3 installed, run `python3 windows/scripts/build-installer.py` or `python3 windows/scripts/build-installer.py --arch arm64` for Windows on Arm. Set `MAKENSIS` if the NSIS compiler is outside your PATH. The script builds the per-user installer from that ZIP and generates an uninstall list for the files it contains.
