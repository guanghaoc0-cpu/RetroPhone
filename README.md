# RetroPhone

将模拟有线电话接入 Windows，通过复古听筒使用 ChatGPT。初版在 Yeastar TA100、Windows 10 x64（19045）和中文新版 ChatGPT 桌面客户端上实测。

| 拨号 | 摘机后的动作 | 挂机后的动作 |
| --- | --- | --- |
| 1 | 新建普通 ChatGPT 聊天并从听筒实时语音对话 | 结束实时语音，恢复 ChatGPT 的音频输出 |
| 2 | 打开 Chat酱（Dot）并通过听筒双向对话 | 自动挂断 Dot，恢复 ChatGPT 的音频输出 |
| 01–09 | 按侧栏当前顺序打开置顶聊天，清除目标输入框内的文字并开启听写 | 发送听写内容 |

按 0 后，挂机前都可输入第二位。置顶拨号会清除目标输入框的草稿，使用前请先保存需要保留的文字。01–09 会自动发送，切换目标对话或客户端控件状态不明确时可能停止发送。初版依赖中文可访问性控件和 MicroSIP 的 DTMF 日志，客户端更新后可能需要调整。

## 硬件与网络

电话 LINE 用 RJ11 接 TA100 的 FXS，TA100 LAN 用 RJ45 接 PC 的独立 USB 网卡。TA100 单独供电。DATA 接口留空。

实测直连使用 PC `192.168.173.50/24`、TA100 `192.168.173.51/24`。专用网卡留空网关和 DNS。TA100 的 FXS 热线号码为 `*96192*168*173*50*5060`，延迟为 0。改用其他地址时同步替换热线号码和防火墙范围。在专用网卡上将 MicroSIP 的 UDP `5060` 和 `40000–40019` 入站限制为 TA100 的地址。保存 TA100 和 Windows 网卡原始参数后再改。 [TA100 官方手册](https://help.yeastar.com/download/docs/ta100-ta200-user-manual-en.pdf)

## 在 Windows 构建

准备 VB-CABLE 和 Steam Streaming Microphone 的播放、录音端点，运行 `Build.ps1`。脚本使用 64 位 .NET Framework 自带编译器，在 `dist/runtime` 下生成本机对应的程序。再次构建可用 `-OutputDirectory` 指定新目录。NAudio 1.10.0 从 NuGet 下载，或用 `-NAudioDll` 指向现有的 net35 DLL。 [VB-CABLE](https://vb-audio.com/Cable/) · [NAudio 1.10.0](https://www.nuget.org/packages/NAudio/1.10.0)

```powershell
powershell.exe -NoProfile -File .\Build.ps1
```

将 [官方 MicroSIP Lite 便携版](https://www.microsip.org/downloads) 解压到输出目录的 `tools/MicroSIP-Lite`，用与下表对应的设置配置客户端。首次修改 INI 时退出 MicroSIP 并保留副本。INI 的绝对路径和音频端点名称按本机填写。

| MicroSIP 设置 | 初版使用的值 |
| --- | --- |
| 本地账户、SIP 和 RTP | 本地账户启用，SIP 5060，RTP 40000–40019，PCMA/PCMU |
| 自动接听 | 启用，限制到 TA100 的 SIP 主叫号码。测试设备为 1319 |
| 播放设备 | CABLE Input |
| 录音设备 | Steam Streaming Microphone 的录音端，软件输入音量 45% |
| 软件独立音量、日志 | 均启用 |
| `cmdCallStart` / `cmdCallEnd` | 输出目录中 `tools/PhoneConsole/CallStart.exe` 和 `CallEnd.exe` 的绝对路径 |

将 Steam 虚拟播放和录音端都设为 **48 kHz 双声道**。播放、录音端的格式不同会让听筒回传慢放。发布源码带有原型使用的 `Switch.exe`、`Match.exe` 和 `Tone.exe` 对应源码，构建脚本也会一起编译。如需使用这些工具，在输出目录的 `tools/KeyOne` 中运行。 `Switch.exe on` 启用 Steam 录音端，`Match.exe mic` 保存原格式并将录音端对齐到播放端，`Tone.exe` 测试 500 Hz 回传。恢复时先运行 `Match.exe restore`，再按启用前的状态决定是否使用 `Switch.exe off`。Dot 的单应用输出路由使用 Windows 10 的音频策略接口，其他 Windows 版本尚未验证。

启动 MicroSIP 和 `tools/PhoneConsole/PhoneConsole.exe`，在「呼叫与按键」页启用按键助手。保持 MicroSIP 运行。控制台的「音频调试」页显示输入输出电平，可手动监听或把电话录音保存到运行目录的 `test`。电话外放默认关闭。按 1 或 2 会临时路由 ChatGPT 的音频输出，挂机后恢复。关闭控制台前可以在「呼叫与按键」页停用按键。

建议依次验证摘挂机切换麦克风、电话录音、按 1 实时语音、按 2 双向通话及自动挂机、最后验证置顶对话的路由。初版仓库及发布包包含项目源码和构建说明。硬件备份、通话数据库、录音、日志、凭据和第三方安装包留在本机。初版未授予公开分发许可。

## 测试响铃

在「呼叫与按键」页选择「测试响铃」。初版测试目标为本地 TA100 的 `1319@192.168.173.51`，可在运行目录 `tools/PhoneConsole/ring-target.txt` 中写入其他私有 IPv4 局域网目标。程序通过 MicroSIP 发起 SIP 呼叫，最多等待 12 秒。「停止响铃」只取消正在拨号的呼叫，接听后请放回听筒结束测试。「TA100 已报告振铃」来自 SIP 180。实际铃声由电话发出。

## 个人版主动来电

保持个人版控制台、MicroSIP 和按键助手运行。控制台的「来电接 ChatGPT」「来电接 Chat酱」可手动发起来电。命令行入口为 tools/PhoneConsole/PhoneCall.exe。

```powershell
& .\tools\PhoneConsole\PhoneCall.exe call chatgpt
& .\tools\PhoneConsole\PhoneCall.exe call dot
& .\tools\PhoneConsole\PhoneCall.exe status
```

摘机直接启动客户端实时语音。无人接听时沿用 12 秒振铃超时。返回 submitted 代表请求已提交，status 可查看随后状态。电话忙时本次请求不排队重拨。

将 skills/retro-phone-call 作为本机 Skill 使用。ChatGPT 定时任务需选择本地运行。Dot 需在它的 Computers 设置里取得这台电脑的本地访问权限。PC 保持在线并登录桌面会话。接听后进入所选客户端语音会话。
