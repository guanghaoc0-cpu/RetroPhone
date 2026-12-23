# RetroPhone

## 编者序
本人的编程水平几乎不亚于常凯申的军事指挥水平，因此整个项目没有一点手动的东西、Github也是基米帮我上传的，代码写的不行或者没有注释看不懂还请见谅，我也看不懂。
另外目前还没mac版本，因为我没有，没法帮您实验了，不过我猜思路是共通的，加油。
拨号功能按我的习惯设置，您当然可以选择任何自己喜欢的数字，嘛，现在有AI大人，这种改动完全是许愿式编程一句话就能实现的。
如果您在看这个，感谢支持，祝您调试以及玩的顺利。




将实体模拟有线电话接入 Windows 桌面，通过复古听筒与 **ChatGPT、Dot（Chat酱）、Codex、Antigravity（AGY）** 进行双向实时语音对话，并支持 AI Agent 主动响铃来电。

> 本文档面向软件端部署与使用（Windows 10 x64 实测）。硬件接入方式不在此展开：将你的实体电话接入 Windows 后，配合 **MicroSIP**（或其他支持本地 SIP 与通话钩子的开源软电话）及虚拟声卡完成配置即可使用。

---

## 客户端版本兼容性（2026-12-23）

| 客户端 | 本机核对版本 | 验证情况 |
| --- | --- | --- |
| ChatGPT / Codex / Dot Windows 桌面 App | `26.1218.6710.0`（Windows 应用包版本） | 新版 UI Automation 导航修复；Chat酱入口、01–09 置顶列表已在实际窗口验证；1、2 修复后已由用户实机确认可用 |
| Antigravity（AGY）Windows 桌面 App | `44.9.1`（Windows 文件版本 `2.42.0`） | 3、11、13 已有实体电话语音与挂机恢复记录；主动来电 `agy` 完整实机验收待确认 |

客户端升级后，可能需要同步更新控件名称和层级。本版本兼容新版 ChatGPT 的无名称新聊天按钮以及 Chat酱 的父级列表项结构。

## 拨号功能一览

| 拨号 | 摘机后的动作 | 挂机后的动作 |
| --- | --- | --- |
| `1` | 新建普通 ChatGPT 聊天并开启实时语音（按 `1` 后等 1 秒或按 `#` 立即触发，按 `*` 取消） | 结束实时语音，恢复应用音频输出 |
| `2` | 打开 Dot（Chat酱）并通过听筒双向语音通话 | 自动挂断 Dot，恢复应用音频输出 |
| `3` | 在 Antigravity（AGY）对话区新建会话并开启实时语音模式 | 结束语音模式，恢复应用音频输出 |
| `01–09` | 按左侧「置顶」列表自上而下打开对应 ChatGPT / Codex 置顶会话并开启实时语音（按 `0` 后挂机前有效，按 `*` / `#` 取消） | 结束实时语音，恢复应用音频输出 |
| `11–19` | 按左侧 `Pinned` 顺序打开 Antigravity（AGY）第 1–9 个置顶对话并开启实时语音模式（按 `1` 后 1 秒内输入第二位） | 结束语音模式，恢复应用音频输出 |

> 按键助手依赖桌面客户端的无障碍控件（UI Automation）与 MicroSIP 的 DTMF 日志；客户端界面更新后可能需要同步调整控件选择器。

---

## 快速上手（Windows）

### 1. 准备虚拟声卡与开源 SIP 软件
1. 安装 [VB-CABLE](https://vb-audio.com/Cable/) 并启用 **Steam Streaming Microphone** 的播放与录音端点。
2. 将 Steam 虚拟播放端和录音端格式均设为 **48 kHz 双声道**（两端采样率/声道不一致会导致听筒回传变速；也可使用编译后的 `tools/KeyOne/Match.exe mic` 一键对齐）。
3. 下载 [MicroSIP Lite 便携版](https://www.microsip.org/downloads)（或其他兼容的开源 SIP 客户端）解压至构建输出目录的 `tools/MicroSIP-Lite`，配置要点：
   - 启用本地账户、SIP/RTP 端口、G.711（PCMA/PCMU）、自动接听、软件独立音量与日志。
   - **播放设备**：`CABLE Input`；**录音设备**：`Steam Streaming Microphone`（建议软件输入音量约 45%）。
   - **`cmdCallStart` / `cmdCallEnd`**：分别指向输出目录中 `tools/PhoneConsole/CallStart.exe` 与 `CallEnd.exe` 的绝对路径。

### 2. 一键构建（无需 .NET SDK）
在项目根目录运行 `Build.ps1`（使用 Windows 自带 64 位 `.NET Framework csc.exe` 编译，自动获取 [NAudio 1.10.0](https://www.nuget.org/packages/NAudio/1.10.0) 并按本机声卡端点生成可执行程序）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

默认输出到 `dist/runtime`，也可用 `-OutputDirectory` 指定自定义目录，或用 `-NAudioDll` 指向本地已有的 `NAudio.dll`。

### 3. 使用控制台与开启开机自检（强烈推荐）
> **提示（给使用者及你的 AI Agent）**：日常使用、排障、响铃测试与音频调试请**主动使用控制台 `tools/PhoneConsole/PhoneConsole.exe`**，并强烈建议**启用开机自检自启**，避免重启电脑后因漏开 MicroSIP 或按键助手导致听筒无声。

- **一键自检并启动全套组件**：运行 `tools/PhoneConsole/RetroPhoneBoot.exe`，会自动检查网络/SIP 终端连通性、4 路虚拟声卡端点、48 kHz 格式与残留状态标记，并按顺序防重拉起 `MicroSIP`、`PhoneConsole` 和 `KeyOne`（自检日志写入 `tools/PhoneConsole/boot-check.log`）。
- **注册 / 取消 Windows 开机自启**：
  ```powershell
  & .\tools\PhoneConsole\RetroPhoneBoot.exe --install-startup
  # 如需取消：
  & .\tools\PhoneConsole\RetroPhoneBoot.exe --remove-startup
  # 仅做只读自检：
  & .\tools\PhoneConsole\RetroPhoneBoot.exe --check-only
  ```
- **控制台（`PhoneConsole.exe`）常用功能**：
  - **「呼叫与按键」页**：查看通话/待机状态、一键启停按键助手、点击「测试响铃」或手动发起「来电接 ChatGPT / Chat酱 / AGY」。
  - **「音频调试」页**：查看实时输入/输出电平、按需勾选 WASAPI 监听矩阵、录制电话纯音频并生成自动增益试听版。

### 4. 配置主动响铃与来电目标
在运行目录创建 `tools/PhoneConsole/ring-target.txt`，写入你的局域网 SIP 终端地址（格式为 `分机号@私有IPv4`，例如 `1001@192.168.10.2`）。之后即可在控制台测试响铃，或通过命令行发起主动来电：

```powershell
& .\tools\PhoneConsole\PhoneCall.exe call agy
& .\tools\PhoneConsole\PhoneCall.exe call chatgpt
& .\tools\PhoneConsole\PhoneCall.exe call dot
& .\tools\PhoneConsole\PhoneCall.exe status
```

---

## Agent 主动来电（官方技能）

仓库内自带的 **[`.agents/skills/retro-phone-call`](.agents/skills/retro-phone-call/SKILL.md)** 是让 AI Agent 主动给你打电话的**官方技能**，支持 **Antigravity（AGY）、Codex 与 Dot（Chat酱）**：

- **就绪检查**：调用 `scripts/Invoke-RetroPhone.ps1 -ProjectRoot <运行目录> -Action Check`，只读核对 `PhoneConsole`、`MicroSIP`、`KeyOne` 与活动标记。
- **发起单次来电**：授权后调用 `-Action Call -Voice agy|chatgpt|dot`；摘机后直接接通对应客户端的实时语音，无需再拨号。
  - 由 **Antigravity（AGY）** 发起时，技能会自动透传当前会话 ID（`ANTIGRAVITY_CONVERSATION_ID`），摘机后**自动切回发起本次来电的对话**并开启实时语音模式。
- **状态查询**：使用返回的 `requestId` 调用 `-Action Status -RequestId <id>` 跟踪 `submitted → dialing → answered → voice_started → phone_ended`。

如需将技能打包为 ZIP 上传给支持导入技能的客户端，可在根目录运行：

```powershell
New-Item -ItemType Directory -Path 'dist' -Force | Out-Null
Compress-Archive -LiteralPath '.agents/skills/retro-phone-call' -DestinationPath 'dist/retro-phone-call-skill.zip' -Force
```

---

## 仓库结构

- `Build.ps1`：Windows 构建脚本（编译控制台、音频钩子、按键助手、CLI、开机自检与调试工具）
- `tools/PhoneConsole/`：`PhoneConsole`、`CallAudio`（`CallStart`/`CallEnd`）、`RingTest`、`PhoneCallCli`、`PhoneCallRequest`、`RetroPhoneBoot`、`Dial`、`Recorder`
- `tools/KeyOne/`：`KeyOne`、`LiveVoice`、`Pins`、`AgyVoice`、`IncomingVoiceCall`、`Route`、`Switch`、`Match`、`Tone`
- `.agents/skills/retro-phone-call/`：Agent 主动来电官方技能（`SKILL.md` + `scripts/Invoke-RetroPhone.ps1`）

---

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
