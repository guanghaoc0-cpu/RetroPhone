# Chat酱来电提示词

让 Chat酱在已连接的 Windows 电脑上用 [retro-phone-call 技能](../.agents/skills/retro-phone-call/SKILL.md)。技能复用个人版 PhoneCall.exe，摘机后启动 Chat酱实时语音。

## 一次试拨

将下面这段发给 Chat酱。

> Chat酱，请现在用已连接的 Windows 电脑，在 RetroPhone 项目中开启本地任务，使用 retro-phone-call 技能的 dot 模式打一次我的复古电话。我摘机后直接启动你的实时语音。只拨一次，忙线或未接听就停止。如果本机工具不可用，请告诉我当前缺什么。

技能返回 `submitted` 和请求 ID。用同一 ID 查 `Status`。`answered` 表示已摘机，`voice_started` 表示已启动实时语音。

## 定时来电

填好时间和结束条件，再发给 Chat酱。

> Chat酱，请创建一个在我已连接的 Windows 电脑上本地运行的定时任务。使用北京时间，在【日期和时间，或重复频率】执行，直到【结束日期或次数】。届时调用 retro-phone-call 的 dot 模式，给我的复古电话打一次。接听后直接进入你的实时语音。电话忙线或未接听就结束当次任务。请先告诉我实际保存的执行时间和本机运行方式。

## 条件触发

把判断条件填写得可以从任务结果直接核实。

> Chat酱，当【我指定的任务】完成并且【可核验的条件】满足时，在我已连接的 Windows 电脑上调用 retro-phone-call 的 dot 模式。每次满足条件只打一次，接听后进入你的实时语音。电话忙线或无人接听时当次结束。

## 本机设置

在 Windows ChatGPT 桌面应用里，打开 Chat酱资料页 → Computers / 电脑 → 为这台电脑允许访问。保持 PC 在线、桌面登录、ChatGPT 和个人版控制台、MicroSIP、按键助手运行。

本地任务可直接读取本项目的技能。账号提供 Skills 上传入口时，也可在「插件 → Skills → 添加」选择 `retro-phone-call-skill.zip`。上传后实际拨号仍需在这台 Windows 电脑上执行。打包命令见 [README](../README.md#个人版主动来电)。

想手动试时，在个人版控制台点「来电接 Chat酱」。响铃后摘机，无需按 2。
