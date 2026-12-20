# gpt账号管理

Windows 上的 Codex 账号和额度管理器。独立模式支持在浏览器登录、查看额度和切换个人或团队工作空间。也可以连接 Microsoft Store 版 Codex 桌面端。

[Code signing policy](#code-signing-policy) · [隐私说明 / Privacy policy](PRIVACY.md) · [Apache-2.0](LICENSE)

**[下载 Windows x64 独立版](https://github.com/TianWen6654/gpt-account-manager/releases/latest/download/gpt-account-manager-v1.2.0-windows-x64.zip)** · [查看版本记录与 SHA-256 校验文件](https://github.com/TianWen6654/gpt-account-manager/releases)

## 开始使用

1. 下载 Releases 中名称以 `windows-x64.zip` 结尾的文件，完整解压到本地文件夹。请保留旁边的 `runtime` 文件夹。GitHub 自动生成的 Source code 压缩包只包含源码。
2. 双击 **gpt账号管理.exe**。独立版默认勾选“独立模式”，无需安装 Codex 桌面端、Node.js 或 Git。运行环境为 Windows 10/11 x64 和 .NET Framework 4.8 或以上，需要联网。程序未做代码签名。
3. 默认入口沿用本机 Codex 登录。未登录时点“浏览器登录”，在 OpenAI 页面完成授权。点“添加账号”为另一个登录创建单独的本机配置，工作空间 ID 通常留空。
4. 点“切换额度”，选择个人额度或有权限的工作空间并确认。程序重新读取所选空间和额度。仅显示该登录返回的空间，已停用、需要额外认证或限定了空间 ID 的入口不能直接切换。
5. 使用桌面端时，先等待运行中的任务结束，再切换空间。发送新任务前请核对桌面端个人资料菜单，必要时重新打开桌面端。切换不会迁移聊天、运行中的任务或点数。

## 模式与提醒

| 操作 | 独立模式 | 桌面模式 |
| --- | --- | --- |
| 登录 | 在默认浏览器完成官方授权 | 打开已安装的桌面应用 |
| 下一个账号 / Ctrl + → | 定位并高亮下一个已登录账号的卡片 | 请求打开相应账号的桌面窗口 |
| 额度与空间 | 使用随包附带的官方组件 | 使用桌面端附带的组件 |

独立模式管理账号和用量，不提供聊天界面。取消勾选“独立模式”可使用桌面模式。独立窗口功能依赖 Microsoft Store 应用包的具体版本，打开后请核对账号。

- 按 F5 立即刷新，程序每 5 分钟检查一次。勾选提醒后最小化仍会检查，关闭后停止。
- 每个账号只查询当前空间。10%、5% 和耗尽提醒按空间记录，持续处在同一档时不会重复通知。跨档时只提示最低一档。重启后通知记录重置。
- 进度条显示服务端返回的剩余比例，重置时间为本地时间。工作空间的可见点数可能与团队总余额不同。消费由工作空间的套餐和管理员设置决定。
- 收起账号会暂停查询并保留登录。独立模式的“退出”会请求注销对应 Codex 登录，使用同一配置的其他客户端也可能需要重新登录。

## 隐私与限制

默认入口通常使用 `%USERPROFILE%\.codex`，也会读取用户或系统配置的 `CODEX_HOME`。新增入口保存在 `%USERPROFILE%\.gpt-account-desk`，其中包含登录数据。请勿分享或上传这些目录。系统通知可能显示本地备注和空间名称。

程序调用本机 Codex app-server 的登录、账号、空间和额度接口。浏览器授权需要能访问 OpenAI 登录服务并允许本机回调。空间接口为实验性功能，网络、权限和客户端版本均可能影响结果。程序不会自动更换账号、购买点数或调整计费设置。

## 从源码构建

在 Windows PowerShell 中进入项目目录，使用系统的 .NET Framework 4.8 编译器和 WPF。

```powershell
.\build.ps1
.\package.ps1
```

第一条命令只编译管理器。第二条命令会重新构建，从 [OpenAI Codex 官方发布页](https://github.com/openai/codex/releases/tag/rust-v0.179.0) 下载固定版本的 Windows x64 app-server，校验 SHA-256，并在 `dist` 目录生成独立版压缩包和校验文件。管理器在使用独立组件前也会核对其文件哈希。

本项目为非官方工具，与 OpenAI 无隶属关系。独立包中的 `runtime/codex-app-server.exe` 来自 OpenAI Codex 0.179.0，仅重命名。随附的 [LICENSE](https://github.com/TianWen6654/gpt-account-manager/blob/main/third-party/codex/LICENSE) 和 [NOTICE](https://github.com/TianWen6654/gpt-account-manager/blob/main/third-party/codex/NOTICE) 适用于该第三方组件。

## Code signing policy

**当前状态**　v1.2.0 管理器为未签名版本。项目正在准备 SignPath Foundation 申请，尚未获得批准。下载后可使用发布页的 SHA-256 校验文件核对压缩包。

The v1.2.0 manager is unsigned. The project has not been approved by SignPath Foundation. The following attribution will apply only to future releases actually signed under that program.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

- Author, committer, reviewer and release signing approver — [TianWen6654](https://github.com/TianWen6654). External changes require maintainer review. Signing requires manual approval and multi-factor authentication for source control and SignPath access.
- Only the project's own `gpt账号管理.exe` built from reviewed source by [GitHub Actions](https://github.com/TianWen6654/gpt-account-manager/actions/workflows/build.yml) is in scope. The upstream OpenAI executable retains its own signature.
- [Privacy policy](https://github.com/TianWen6654/gpt-account-manager/blob/main/PRIVACY.md) covers background requests, local storage, notifications and third-party services.

## 卸载

如需注销，请先在对应入口退出登录。关闭管理器后删除解压的文件夹和快捷方式即可。新增账号的本地资料会保留，详见[隐私说明](PRIVACY.md)。请保留与其他 Codex 客户端共用的默认配置。

## 许可证

Copyright 2026 TianWen6654. 本项目的管理器源码和构建脚本采用 [Apache License 2.0](LICENSE)。第三方组件遵循各自的许可和声明。
