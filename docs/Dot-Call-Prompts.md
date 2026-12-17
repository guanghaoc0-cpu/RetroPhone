# Chat酱来电提示词

个人版已提供 PhoneCall.exe。本机命令负责让 TA100 振铃，并在摘机后启动对应语音。让 Chat酱通过其连接的 Windows 电脑执行该命令。

## 一次试拨

将下面这段发给 Chat酱。

> Chat酱，请现在用已连接的 Windows 电脑开启一个本地任务，打一次我的复古电话。若能使用 retro-phone-call Skill，就调用它。也可以直接运行下面的 PowerShell 命令。我摘机后直接启动你的实时语音。只拨一次，忙线或未接听就停止。如果本机工具不可用，请告诉我当前缺什么。

```powershell
& 'D:/文档/CodeXProjects/RetroPhone/tools/PhoneConsole/PhoneCall.exe' call dot
```

命令输出 submitted 表示提交成功。可用同一程序的 status 命令查询最近状态，核对回执里的请求 ID。看到 answered 表示接听，voice_started 表示已启动实时语音。

## 定时来电

填好时间和结束条件，再发给 Chat酱。

> Chat酱，请创建一个在我已连接的 Windows 电脑上本地运行的定时任务。使用北京时间，在【日期和时间，或重复频率】执行，直到【结束日期或次数】。届时调用 retro-phone-call 的 dot 模式，给我的复古电话打一次。接听后直接进入你的实时语音。电话忙线或未接听就结束当次任务。请先告诉我实际保存的执行时间和本机运行方式。

## 条件触发

把判断条件填写得可以从任务结果直接核实。

> Chat酱，当【我指定的任务】完成并且【可核验的条件】满足时，在我已连接的 Windows 电脑上调用 retro-phone-call 的 dot 模式。每次满足条件只打一次，接听后进入你的实时语音。电话忙线或无人接听时当次结束。

## 本机设置

在 Windows ChatGPT 桌面应用里，打开 Chat酱资料页 → Computers / 电脑 → 为这台电脑允许访问。保持 PC 在线、桌面登录、ChatGPT 和个人版控制台、MicroSIP、按键助手运行。

如果账号提供 Skills 上传入口，可在「插件 → Skills → 添加」上传 retro-phone-call-skill.zip。也可在试拨提示里直接给 Chat酱本机命令，让她在已连接电脑的本地任务里执行。程序支持 dot 和 chatgpt，两种模式均直接接入原生语音。

想手动试时，在个人版控制台点「来电接 Chat酱」。响铃后摘机，无需按 2。
