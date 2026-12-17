---
name: retro-phone-call
description: Ring the user's physical RetroPhone on the connected Windows PC when requested, then open Chat酱 or ChatGPT live voice on pickup.
---

Use a local desktop task on the connected RetroPhone PC. Run the personal project's PhoneCall.exe with dot for Chat酱 or chatgpt for a new ChatGPT voice session. Pickup opens real-time voice.

Run one call per authorized event. A submitted response means the request has been queued. Use status for the latest progress and match the request identifier before reporting it. Follow the user's retry policy if the phone is busy or unanswered.

```powershell
& 'D:/文档/CodeXProjects/RetroPhone/tools/PhoneConsole/PhoneCall.exe' call dot
& 'D:/文档/CodeXProjects/RetroPhone/tools/PhoneConsole/PhoneCall.exe' status
```
