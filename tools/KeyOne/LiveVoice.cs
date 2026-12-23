using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using A = System.Windows.Automation.AutomationElement;

partial class KeyOne {
    private static bool regularVoice;

    private static readonly string[] voiceStartNames = {
        "开始语音", "开启语音聊天", "开始语音聊天", "Start Voice", "Start voice mode", "开始语音模式", "开启语音模式", "开始语音对话", "开始实时语音", "Start voice chat", "Start new voice chat", "开始新的语音聊天"
    };

    private static readonly string[] voiceEndNames = {
        "停止语音聊天", "关闭语音聊天", "结束语音", "结束语音模式", "结束语音聊天", "停止语音", "停止语音模式", "停止语音对话", "停止实时语音", "退出语音模式",
        "退出语音", "结束语音对话", "结束语音通话", "结束通话", "挂断", "离开通话",
        "退出实时语音", "结束实时语音", "离开语音", "结束对话", "Stop voice chat", "Close voice chat", "End conversation", "End voice", "End voice mode", "Exit voice mode", "End call", "Leave call", "Disconnect"
    };

    private static A VoiceExit(A[] buttons) {
        if (buttons.Any(x => x.Current.Name == "拖动通话控件" ||
                             x.Current.Name.StartsWith("Chat酱 正在通话") ||
                             x.Current.Name.StartsWith("Dot 正在通话")))
            return null;

        var named = buttons.Where(x => voiceEndNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (named.Length == 1) return named[0];
        if (named.Length != 0 || !buttons.Any(x => new[] {
            "将麦克风静音", "取消麦克风静音", "静音麦克风", "取消静音麦克风",
            "静音", "取消静音", "Mute microphone", "Unmute microphone", "Mute", "Unmute"
        }.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase))) return null;

        var generic = buttons.Where(x => x.Current.Name == "退出" || x.Current.Name == "Exit" || x.Current.Name == "结束").ToArray();
        return generic.Length == 1 ? generic[0] : null;
    }

    private static bool ChatMode(A[] buttons) {
        return buttons.Any(x => x.Current.Name == "切换模式，当前模式：ChatGPT" ||
                                x.Current.Name == "切换模式，当前模式：聊天" ||
                                x.Current.Name == "切换模式，当前模式：Chat" ||
                                x.Current.Name == "Switch mode, current mode: ChatGPT");
    }

    private static string CurrentDocumentTitle() {
        var document = A.FromHandle(win).FindFirst(TreeScope.Descendants,
            new PropertyCondition(A.ControlTypeProperty, ControlType.Document));
        return document == null ? null : document.Current.Name;
    }

    private static bool NewChatReady(A[] buttons, string previousTitle) {
        if (!ChatMode(buttons) || buttons.Any(x => x.Current.Name.StartsWith("跳转到用户消息"))) return false;
        string title = CurrentDocumentTitle();
        if (title == null) return false;
        return !string.Equals(title, previousTitle, StringComparison.Ordinal) ||
            new[] { "", "ChatGPT", "新聊天", "New chat" }.Contains(title, StringComparer.OrdinalIgnoreCase);
    }

    private static bool CodexMode(A[] buttons) { return buttons.Any(x => x.Current.Name == "切换模式，当前模式：Codex" || x.Current.Name == "Switch mode, current mode: Codex"); }
    private static void StartRegularVoice(A[] buttons, bool pinned = false) {
        if (pinned ? !Same() : !ChatMode(buttons)) throw new InvalidOperationException("未确认目标模式");
        if (VoiceExit(buttons) != null || buttons.Any(x => x.Current.Name.Contains("Chat酱 正在通话")))
            throw new InvalidOperationException("请先结束已有语音通话");

        // The desktop client remembers the last Chat or Work tab.
        string previousTitle = null;
        if (!pinned) { var chatTab = buttons.FirstOrDefault(x => x.Current.Name == "聊天" || x.Current.Name == "Chat");
        if (chatTab != null) {
            object pattern;
            if (chatTab.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) {
                Press(chatTab);
            } else if (chatTab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) {
                Ready();
                ((SelectionItemPattern)pattern).Select();
            }
            Thread.Sleep(350);
            buttons = Buttons();
        }

        previousTitle = CurrentDocumentTitle();
        var newChats = buttons.Where(x => (x.Current.Name == "新聊天" || x.Current.Name == "New chat") &&
            x.Current.BoundingRectangle.Width > 100).ToArray();
        if (newChats.Length == 1) Press(newChats[0]);
        else {
            Ready();
            if (GetForegroundWindow() != win) {
                SetForegroundWindow(win);
                Thread.Sleep(180);
            }
            if (GetForegroundWindow() != win) throw new InvalidOperationException("ChatGPT 未处于前台，无法安全新建聊天");
            System.Windows.Forms.SendKeys.SendWait("^n");
        }
        Note("已请求新建普通 ChatGPT 聊天"); }

        for (int attempt = 0; attempt < 24; attempt++) {
            Thread.Sleep(300);
            Ready();
            try {
                buttons = Buttons();
                if (pinned ? !Same() : !NewChatReady(buttons, previousTitle))
                    continue;

                var starts = buttons.Where(x => voiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
                if (starts.Length != 1) continue;
            } catch (ElementNotAvailableException) {
                continue;
            }

            int existingAudio = FindAudioProcess(true);
            if (existingAudio == 0) existingAudio = FindAudioProcess(false);
            if (existingAudio != 0) ConnectVoiceOutput(existingAudio);
            else Note("等待语音启动后绑定音频会话");
            // The audio switch may refresh the UI, so reacquire the control before invoking it.
            buttons = Buttons();
            if ((pinned ? !Same() : !NewChatReady(buttons, previousTitle)) || VoiceExit(buttons) != null)
                throw new InvalidOperationException("语音页面已变化");
            var startsNow = buttons.Where(x => voiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
            if (startsNow.Length != 1) throw new InvalidOperationException("语音切换后实时语音入口不明确");
            var start = startsNow[0];
            Press(start);
            ours = true;
            Note("已请求启动 ChatGPT 实时语音");

            bool voiceConfirmed = false, audioConfirmed = false;
            int preBoundPid = audioPid, sameHits = 0;
            for (int i = 0; i < 45 && File.Exists(state); i++) {
                Thread.Sleep(220);
                if (!audioConfirmed) {
                    int actualAudio = FindAudioProcess(true);
                    if (actualAudio != 0 && File.Exists(state)) {
                        if (actualAudio != audioPid) {
                            ConnectVoiceOutput(actualAudio);
                            audioConfirmed = (audioPid == actualAudio);
                        } else if (preBoundPid == 0 || ++sameHits >= 4) {
                            audioConfirmed = true;
                        }
                    }
                }
                A exit;
                try { exit = VoiceExit(Buttons()); }
                catch (ElementNotAvailableException) { continue; }
                if (!voiceConfirmed && exit != null) {
                    voiceConfirmed = true;
                    Note("已确认 ChatGPT 实时语音控件");
                }
                if (voiceConfirmed && audioConfirmed) return;
            }
            if (File.Exists(state) && audioPid == 0) Note("语音已请求启动，未找到可回传的音频会话");
            else if (File.Exists(state) && !audioConfirmed) Note("语音已请求启动，沿用预绑定音频 " + audioPid + "，未观察到活跃会话");
            if (File.Exists(state) && !voiceConfirmed) Note("未确认语音通话状态，请查看客户端");
            return;
        }

        throw new InvalidOperationException(pinned ? "所选置顶会话未显示实时语音入口" : "未找到普通 ChatGPT 新聊天的实时语音按钮");
    }

    internal static void ConnectVoiceOutput(int pid) {
        Ready();
        if (audioPid == pid) return;
        if (audioPid != 0) {
            int previous = audioPid;
            audioPid = 0;
            try { Route.Apply(previous, "end"); }
            catch (Exception ex) {
                if (File.Exists(Route.file)) audioPid = previous;
                Note("恢复旧音频 " + previous + " 失败: " + ex.Message);
                if (audioPid != 0) return;
            }
        }
        try {
            Route.Apply(pid, "start");
            audioPid = pid;
            Note("应用音频 " + pid + " 已切换到听筒");
        } catch {
            if (File.Exists(Route.file)) audioPid = pid;
            throw;
        }
    }

    private static void EndRegularVoice() {
        using (var process = Process.GetProcessById(owner)) {
            process.Refresh();
            if (process.MainWindowHandle == IntPtr.Zero) {
                Note("ChatGPT 窗口已关闭");
                return;
            }
            win = process.MainWindowHandle;
        }
        if (IsIconic(win)) ShowWindow(win, 9);
        if (GetForegroundWindow() != win) {
            SetForegroundWindow(win);
            Thread.Sleep(250);
        }

        int idleObservations = 0;
        for (int attempt = 0; attempt < 15; attempt++) {
            if (File.Exists(state) && !File.Exists("stop.flag")) return;
            A exit;
            try {
                var buttons = Buttons();
                exit = VoiceExit(buttons);
                bool idle = exit == null && (ChatMode(buttons) || CodexMode(buttons)) && buttons.Any(x =>
                    voiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase));
                idleObservations = idle ? idleObservations + 1 : 0;
                if (idleObservations >= 3) {
                    Note("已确认 ChatGPT 语音空闲");
                    return;
                }
            } catch (ElementNotAvailableException) {
                idleObservations = 0;
                Thread.Sleep(220);
                continue;
            }
            if (exit == null) { Thread.Sleep(220); continue; }
            object pattern;
            if (exit.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) {
                ((InvokePattern)pattern).Invoke();
            } else if (exit.TryGetCurrentPattern(TogglePattern.Pattern, out pattern)) {
                var toggle = (TogglePattern)pattern;
                if (toggle.Current.ToggleState != ToggleState.On) break;
                toggle.Toggle();
            } else { break; }

            for (int i = 0; i < 10; i++) {
                Thread.Sleep(200);
                if (VoiceExit(Buttons()) == null) {
                    Note("已结束 ChatGPT 实时语音");
                    return;
                }
            }
            Note("已请求结束 ChatGPT 语音，请确认状态");
            return;
        }
        Note("未找到 ChatGPT 语音结束按钮，请确认语音是否已结束");
    }
}
