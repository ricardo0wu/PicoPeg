# PicoPeg Windows 开源签名申请与打包

[申请入口](https://signpath.org/apply) · [基金会条件](https://signpath.org/terms) · [Code signing policy](../docs/CODE_SIGNING.md) · [官方 GitHub 构建指南](https://docs.signpath.io/trusted-build-systems/github)

v1.2.8 提供常规未签名安装包和便携包。下面是可直接用于申请的项目资料。提交人用本人的真实姓名和联系邮箱，确认自己有权代表仓库，并据实确认 GitHub 和 SignPath 多因素验证。项目资料不包含个人凭据。基金会单独审核申请，批准前不使用其证书或声称已获支持。

## Application text

| Field | Project information |
| --- | --- |
| Project | PicoPeg (小木夹) |
| Repository and project home | https://github.com/ricardo0wu/PicoPeg |
| License | [MIT](https://github.com/ricardo0wu/PicoPeg/blob/main/LICENSE) |
| Maintainer account | [ricardo0wu](https://github.com/ricardo0wu) |
| Windows downloads | https://github.com/ricardo0wu/PicoPeg/releases/tag/v1.2.8 |
| Windows documentation | https://github.com/ricardo0wu/PicoPeg/tree/main/windows/docs |
| Code signing policy and privacy | https://github.com/ricardo0wu/PicoPeg/blob/main/windows/docs/CODE_SIGNING.md |
| Source and build | [C# and WPF, .NET 10](https://github.com/ricardo0wu/PicoPeg/tree/main/windows), GitHub-hosted Windows runner, NSIS |
| Build definition | https://github.com/ricardo0wu/PicoPeg/blob/main/.github/workflows/windows-signing.yml |
| Requested service | SignPath Foundation free open-source code signing for Windows Authenticode |

> PicoPeg is an MIT-licensed screen annotation and capture utility for Windows and macOS. Users can mark a region in place, keep floating screenshots, arrange captures on a virtual clothesline, record an area, and use presentation tools. The Windows app supports English and Simplified Chinese. Its published Windows downloads include per-user installers and portable ZIPs.
>
> We are applying for Windows code signing so users can verify the publisher and the origin of the binaries they install. Our release workflow builds from a reviewed GitHub tag. The first request covers the PicoPeg host, our managed components, our recording worker and our generated uninstaller. The second request covers the final installer. The .NET runtime, ZXing.Net and ScreenRecorderLib are distributed unchanged and excluded from our signing allowlist. The proposed approver is the repository owner. Each signing request requires manual review. The macOS distribution is outside this application.

## 启用与发布

1. 项目获批后，在 SignPath 选择 GitHub.com 作为可信构建系统，限定到本仓库、受保护的版本标签和指定工作流。仅为此仓库安装官方连接所需的 GitHub App。把 [windows-app.xml](windows-app.xml) 和 [windows-setup.xml](windows-setup.xml) 分别设为同名配置，名称不含扩展名。保留人工批准，配置受限的提交身份。产品名固定为 PicoPeg，版本由仓库根目录的 VERSION 传入。
2. 在 GitHub 建立名为 `windows-signing` 的受保护环境。只允许受保护的发行标签部署，指定审批人。按下表配置。服务令牌只放环境密钥，不放进源码或日志。
3. 在 GitHub Actions 选择 **Sign Windows release**。从已经合入 main 的版本标签手动启动，分别选择 x64 或 arm64。审核两次签名请求所对应的提交和上传文件。每次最多等待一小时。缺少配置、审批超时、文件不匹配、时间戳缺失、签名无效或发布者不符都会中止。
4. 从成功运行的最终产物中取出带版本号的安装程序、便携 ZIP 和 SHA256SUMS.txt。核对安装、卸载和便携包。合并不同架构和 Mac 的校验值，再作为新版本发布。工作流没有写入 Release 的权限。不要把临时的 request-app 或 request-setup 作为发行文件。
5. 已签名的发布页应链接 [Code signing policy](../docs/CODE_SIGNING.md)，标出实际发布者，并按基金会要求注明 “Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)”。本次未签名包保留原始版本记录。

| 环境设置 | 类型 | 取值来源 |
| --- | --- | --- |
| SIGNPATH_API_TOKEN | Secret | 获批项目的提交身份令牌，不能批准签名 |
| SIGNPATH_ORGANIZATION_ID | Variable | SignPath 组织 ID |
| SIGNPATH_PROJECT_SLUG | Variable | SignPath 项目标识 |
| SIGNPATH_POLICY_SLUG | Variable | 使用人工批准的正式签名策略标识 |
| SIGNPATH_SIGNER_SUBJECT | Variable | 经基金会确认的发布证书完整 Subject，与 Windows 返回的格式完全一致 |

## 无证书时的本机验证

在仓库根目录执行以下命令。macOS 使用 shell 脚本，Windows 使用 PowerShell 脚本。安装程序需要 NSIS 3 和 Python 3。默认架构为 x64。

    python3 windows/signing/test_contract.py
    bash windows/scripts/package.sh arm64
    python3 windows/scripts/build-installer.py --arch arm64
    python3 windows/scripts/build-installer.py --arch arm64 --export-uninstaller windows/artifacts/Uninstall.exe

    ./windows/scripts/package.ps1 -Architecture x64
    python windows/scripts/build-installer.py --arch x64

Windows 上可使用 Get-AuthenticodeSignature 查看主程序、卸载程序和安装程序的签名。未签名构建会返回 NotSigned。正式流程在 [Verify.ps1](Verify.ps1) 中严格核对文件清单、元数据、签名、时间戳和证书主体。使用 [SignPath 官方 XSD](https://app.signpath.io/Web/artifact-configuration/v1.xsd) 校验配置时，建议使用 .NET XmlSchemaSet。
