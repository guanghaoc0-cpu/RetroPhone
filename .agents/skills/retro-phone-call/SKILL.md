---
name: retro-phone-call
description: Call the user's physical RetroPhone once from local AGY (Antigravity), Dot (Chat酱), or Codex, connect live voice on pickup, or look up a RetroPhone call.
---

# RetroPhone 来电

在连接 TA100 的 Windows 电脑上执行。Dot 通过已授权的电脑启动本地任务，并在任务中使用 RetroPhone 项目；AGY 或 Codex 使用本地项目会话。若当前环境只有云端工具或无法访问该电脑，说明缺少的本机能力后停止。

按用户指定选择接听语音。Dot 或「Chat酱」用 `dot`，普通 ChatGPT 用 `chatgpt`，Antigravity（AGY）用 `agy`（默认自动带上当前 `ANTIGRAVITY_CONVERSATION_ID`，摘机后**始终接通发起本次来电的对应 AGY 对话**的实时语音模式；未提供 ID 时则在对话区新建会话）。用户未指定时，Dot 发起默认接 Chat酱，AGY 发起默认接 Antigravity（`agy`），Codex 发起默认接 ChatGPT，并告知用户接入哪一个语音。摘机后直接进入所选语音，无需拨号。

使用本技能目录里的 [PowerShell 入口](scripts/Invoke-RetroPhone.ps1)。在命令中用该脚本的本机绝对路径。个人版项目根目录为 `D:\文档\CodeXProjects\RetroPhone`。

- 检查或准备时传 `-ProjectRoot $root -Action Check`。检查只读取进程和标记。仅在 `ready` 为真时继续来电；否则报告缺少的组件或活动标记。
- 用户明确授权实际来电后，传 `-ProjectRoot $root -Action Call -Voice dot`、`-Voice chatgpt` 或 `-Voice agy`。每次授权只提交一次。若用户说暂不执行，停在准备阶段。忙线、超时、提交结果不明时结束本次操作。听筒端是否听见双方原声由用户确认。
- 保存返回的 `requestId`，查同一次通话时传 `-ProjectRoot $root -Action Status -RequestId $id`。可有限轮询，收到失败或挂机就停止。超过客户端启动等待时间时，报告最后一条已确认的状态。状态存于本机，后续可用同一个 ID 查。

`submitted` 表示请求已提交，`dialing` 表示开始拨号；只有相应 SIP 180 证实设备报告振铃。`answered` 表示已摘机，`voice_started` 表示实时语音已启动，`phone_ended` 表示电话已挂断。查看 `events` 可确认同一请求经历过的阶段。出现 `not_recorded` 时该 ID 尚无状态记录。需要验收恢复时，检查原录音端和应用输出，并确认对话已结束。
