# 隐私说明 / Privacy policy

适用范围为 gpt账号管理（gpt-account-manager）的 Windows 客户端。

## 本地数据

程序读取 Codex 返回的登录状态、邮箱、套餐、工作空间、额度及重置时间。账号列表会遮挡部分邮箱字符。系统通知可能显示账号备注、空间名称和剩余额度。可以取消勾选提醒。

默认入口使用本机 Codex 配置。新入口的备注、工作空间设置和登录资料保存在当前 Windows 用户目录的 `.gpt-account-desk` 下。官方组件可能在该目录中保存含敏感登录凭据的文件。请勿上传这些目录、授权链接或未遮挡的截图。管理器不要求用户把密码输入管理器。

## 网络与第三方服务

启动时、手动刷新及每五分钟的定时刷新会通过本地 Codex 组件向所配置的服务查询账号和额度。打开浏览器登录、切换工作空间和退出登录也可能联网。勾选提醒后最小化仍会查询。收起新增入口会停止其定时查询，关闭管理器会停止管理器的轮询。

管理器没有自建的数据收集服务或广告分析功能。使用 OpenAI 登录及 Codex 服务时适用 [OpenAI 隐私政策](https://openai.com/policies/privacy-policy/)。使用自定义服务、组织登录或通过 GitHub 下载程序时，请同时参阅对应服务的政策，包括 [GitHub 隐私声明](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)。

## 清理与反馈

“收起”会保留登录。如需清理新增入口，先退出对应账号并关闭相关客户端。删除用户目录下的 `.gpt-account-desk` 会清除**所有新增入口**、关联文件及本地历史，请先确认不再需要。卸载管理器无需删除默认 Codex 目录。请在 [GitHub Issues](https://github.com/TianWen6654/gpt-account-manager/issues) 反馈一般问题，不要发布个人资料或凭据。

## English summary

The Windows manager shows account, workspace and usage data returned by the local Codex component. The default profile shares the existing Codex configuration. Additional profiles store settings and potentially sensitive authentication data under the Windows user's `.gpt-account-desk` folder. Local notifications may show profile and workspace names.

The manager requests account and usage data on startup, on refresh and every five minutes while active. Polling continues when minimized if alerts are enabled. Close the manager to stop its polling. Login, workspace changes and logout may also contact the configured services. The manager has no developer-operated analytics service. See the linked OpenAI and GitHub policies and the policies of any configured providers. Sign out before removing additional profile data.
