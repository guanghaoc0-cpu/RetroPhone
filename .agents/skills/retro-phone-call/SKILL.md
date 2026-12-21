---
name: retro-phone-call
description: Official RetroPhone skill to call the user's physical RetroPhone once from local Antigravity (AGY), Dot (Chat酱), or Codex, connect live voice on pickup, or check call status.
---

# RetroPhone 来电（官方技能）

在已连接实体电话与本地 SIP 客户端的 Windows 电脑上执行。Dot 通过已授权的电脑启动本地任务，并在任务中使用 RetroPhone 运行目录；Antigravity（AGY）或 Codex 使用本地项目会话。若当前环境无法访问本机，说明缺少的本机能力后停止。

按用户指定选择接听语音：
- `agy`：Antigravity（默认自动带上当前 `ANTIGRAVITY_CONVERSATION_ID`，摘机后**始终接通发起本次来电的对应 AGY 对话**的实时语音模式；未提供 ID 时在对话区新建会话）
- `chatgpt`：普通 ChatGPT 实时语音
- `dot`：Dot（Chat酱）实时通话

用户未指定时，AGY 发起默认接 `agy`，Dot 发起默认接 `dot`，Codex 发起默认接 `chatgpt`，并告知用户接入哪一个语音。摘机后直接进入所选语音，无需拨号。

使用本技能目录里的 [PowerShell 入口](scripts/Invoke-RetroPhone.ps1)（传入本机 RetroPhone 根目录作为 `-ProjectRoot`）：

- **检查就绪状态**：`-ProjectRoot $root -Action Check`。检查只读取进程和标记；仅在 `ready` 为真时继续来电，否则报告缺少的组件或活动标记（可先运行 `tools/PhoneConsole/RetroPhoneBoot.exe` 自检并启动组件）。
- **发起单次来电**：用户明确授权后，传 `-ProjectRoot $root -Action Call -Voice agy|chatgpt|dot`。每次授权只提交一次；忙线、超时或提交结果不明时直接结束。
- **查询来电状态**：保存返回的 `requestId`，传 `-ProjectRoot $root -Action Status -RequestId $id`。

状态说明：`submitted` 已提交，`dialing` 开始拨号（SIP 180 证实远端振铃），`answered` 已摘机，`voice_started` 实时语音已启动，`phone_ended` 电话已挂断。
