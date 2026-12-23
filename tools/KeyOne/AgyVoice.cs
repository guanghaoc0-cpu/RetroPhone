using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using A = System.Windows.Automation.AutomationElement;

partial class KeyOne {
    private static bool agyVoice;

    private static readonly string[] agyNewChatNames = {
        "New Conversation", "新对话", "新建对话"
    };

    private static readonly string[] agyVoiceStartNames = {
        "Start Voice mode", "Start voice mode", "Start Voice", "Start voice",
        "开启语音模式", "开始语音模式", "开始语音"
    };

    private static readonly string[] agyVoiceEndNames = {
        "End Voice mode", "Stop Voice mode", "Exit Voice mode", "Close Voice mode",
        "End voice mode", "Stop voice mode", "Exit voice mode", "Close voice mode",
        "End Voice", "End voice", "Stop Voice", "Stop voice",
        "End call", "Leave call", "Disconnect", "End conversation",
        "结束语音模式", "退出语音模式", "停止语音模式", "关闭语音模式",
        "结束语音", "结束通话", "挂断", "挂断通话", "离开通话"
    };

    private static readonly string[] agyMuteNames = {
        "Mute", "Unmute", "Mute microphone", "Unmute microphone", "Mute mic", "Unmute mic",
        "静音", "取消静音", "将麦克风静音", "取消麦克风静音", "静音麦克风", "取消静音麦克风"
    };

    private static A[] AgyAllControls(bool includeOffscreen) {
        var condition = new OrCondition(
            new PropertyCondition(A.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(A.ControlTypeProperty, ControlType.Hyperlink));
        for (int retry = 0; ; retry++) {
            try {
                var root = A.FromHandle(win);
                var list = new List<A>();
                var found = root.FindAll(TreeScope.Descendants, condition);
                for (int i = 0; i < found.Count; i++) {
                    var el = found[i];
                    try {
                        if (el.Current.IsEnabled && (includeOffscreen || !el.Current.IsOffscreen)) list.Add(el);
                    } catch (ElementNotAvailableException) { }
                }
                return list.ToArray();
            } catch (ElementNotAvailableException) {
                if (retry == 5) throw;
                Thread.Sleep(120);
            }
        }
    }

    private static A[] AgyControls() {
        return AgyAllControls(false);
    }

    private static A AgyVoiceExit(A[] controls) {
        var named = controls.Where(x =>
            agyVoiceEndNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
        if (named.Length == 1) return named[0];
        if (named.Length != 0) return named[0];
        if (!controls.Any(x => agyMuteNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)))
            return null;
        var generic = controls.Where(x =>
            x.Current.Name == "End" || x.Current.Name == "Exit" || x.Current.Name == "Stop" ||
            x.Current.Name == "Close" || x.Current.Name == "结束" || x.Current.Name == "退出").ToArray();
        return generic.Length == 1 ? generic[0] : null;
    }

    private static Process FindAgyWindow() {
        int sessionId;
        using (var cur = Process.GetCurrentProcess()) sessionId = cur.SessionId;
        var procs = Process.GetProcessesByName("Antigravity");
        Process best = null;
        foreach (var p in procs) {
            bool keep = false;
            try {
                if (p.SessionId == sessionId && p.MainWindowHandle != IntPtr.Zero) {
                    if (best == null || (!string.IsNullOrEmpty(p.MainWindowTitle) && string.IsNullOrEmpty(best.MainWindowTitle))) {
                        if (best != null) best.Dispose();
                        best = p;
                        keep = true;
                    }
                }
            } catch { }
            if (!keep) p.Dispose();
        }
        return best;
    }

    private static void RunAgy() {
        RunAgyTarget(0, null);
    }

    private static void RunAgyPin(int pinIndex) {
        RunAgyTarget(pinIndex, null);
    }

    private static void RunAgyConversation(string conversationId) {
        RunAgyTarget(0, conversationId);
    }

    private static void RunAgyTarget(int pinIndex, string conversationId) {
        Ready();
        Process proc = null;
        string exe = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Programs\antigravity\Antigravity.exe");
        try {
            for (int i = 0; i < 45; i++) {
                Ready();
                proc = FindAgyWindow();
                if (proc != null) break;
                if (i == 0 && File.Exists(exe)) {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                    Note("正在启动 Antigravity");
                }
                Thread.Sleep(400);
            }
            if (proc == null) throw new InvalidOperationException("Antigravity 未就绪");
            win = proc.MainWindowHandle;
            if (IsIconic(win)) ShowWindow(win, 9);
            if (GetForegroundWindow() != win) { SetForegroundWindow(win); Thread.Sleep(300); }
            owner = proc.Id;
        } finally {
            if (proc != null) proc.Dispose();
        }
        agyVoice = true;
        try { StartAgyVoice(pinIndex, conversationId); }
        finally { if (!ours) End(); }
    }

    private static A[] FindAgyPinnedItems(A[] all, out bool pinnedFound) {
        var pinnedHeader = all.FirstOrDefault(x =>
            x.Current.Name.Equals("Pinned", StringComparison.OrdinalIgnoreCase) ||
            x.Current.Name == "置顶");
        pinnedFound = pinnedHeader != null;
        if (pinnedHeader == null) return new A[0];
        double topBound = pinnedHeader.Current.BoundingRectangle.Bottom;
        string[] sectionNames = { "Projects", "Conversations", "Recent", "项目", "对话", "最近" };
        double bottomBound = double.MaxValue;
        foreach (var el in all) {
            if (el.Current.ControlType != ControlType.Button) continue;
            if (!sectionNames.Contains(el.Current.Name, StringComparer.OrdinalIgnoreCase)) continue;
            double y = el.Current.BoundingRectangle.Top;
            if (y > topBound + 4 && y < bottomBound) bottomBound = y;
        }
        return all.Where(x => {
            if (x.Current.ControlType != ControlType.Hyperlink) return false;
            var r = x.Current.BoundingRectangle;
            return r.Width > 100 && r.Top >= topBound - 2 && r.Bottom <= bottomBound + 2;
        }).OrderBy(x => x.Current.BoundingRectangle.Top).Take(9).ToArray();
    }

    private static string ElementUrl(A el) {
        object vp;
        if (el.TryGetCurrentPattern(ValuePattern.Pattern, out vp)) {
            return ((ValuePattern)vp).Current.Value ?? "";
        }
        return "";
    }

    private static bool IsCurrentAgyConversation(string conversationId) {
        try {
            var docs = A.FromHandle(win).FindAll(TreeScope.Descendants,
                new PropertyCondition(A.ControlTypeProperty, ControlType.Document));
            string needle = "/c/" + conversationId;
            for (int i = 0; i < docs.Count; i++) {
                string url = ElementUrl(docs[i]);
                if (url.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
        } catch { }
        return false;
    }

    private static void StartAgyVoice(int pinIndex, string conversationId) {
        // Electron lazily initializes its UIA tree on the first query.
        A[] controls = new A[0];
        for (int i = 0; i < 20; i++) {
            Ready();
            controls = AgyControls();
            if (controls.Length >= 5) break;
            if (i == 0) {
                try { A.FromHandle(win).FindFirst(TreeScope.Subtree, Condition.TrueCondition); }
                catch { }
            }
            Thread.Sleep(300);
        }
        if (controls.Length < 5) throw new InvalidOperationException("Antigravity 无障碍控件树未就绪");

        if (AgyVoiceExit(controls) != null)
            throw new InvalidOperationException("Antigravity 已在语音模式中");

        bool sidebarToggled = false;
        bool openedNew = false;
        for (int attempt = 0; attempt < 20 && !openedNew; attempt++) {
            Ready();
            try {
                var all = AgyAllControls(true);
                if (!string.IsNullOrEmpty(conversationId)) {
                    string needle = "/c/" + conversationId;
                    if (IsCurrentAgyConversation(conversationId)) {
                        openedNew = true;
                        Note("当前已在目标 Antigravity 对话 " + conversationId);
                        break;
                    }
                    var link = all.FirstOrDefault(x =>
                        x.Current.ControlType == ControlType.Hyperlink &&
                        ElementUrl(x).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (link != null) {
                        if (link.Current.IsOffscreen) {
                            object sp;
                            if (link.TryGetCurrentPattern(ScrollItemPattern.Pattern, out sp)) {
                                ((ScrollItemPattern)sp).ScrollIntoView();
                                Thread.Sleep(180);
                            }
                        }
                        string title = link.Current.Name;
                        Press(link);
                        openedNew = true;
                        Note("已切换到来电 Antigravity 对话 " + (string.IsNullOrEmpty(title) ? conversationId : title));
                        break;
                    }
                } else if (pinIndex > 0) {
                    bool pinnedFound;
                    var pins = FindAgyPinnedItems(all, out pinnedFound);
                    if (pinnedFound) {
                        if (pinIndex > pins.Length)
                            throw new InvalidOperationException("Antigravity 置顶编号 1" + pinIndex + " 不存在或列表折叠");
                        var targetPin = pins[pinIndex - 1];
                        if (targetPin.Current.IsOffscreen) {
                            object sp;
                            if (targetPin.TryGetCurrentPattern(ScrollItemPattern.Pattern, out sp)) {
                                ((ScrollItemPattern)sp).ScrollIntoView();
                                Thread.Sleep(180);
                            }
                        }
                        string title = targetPin.Current.Name;
                        Press(targetPin);
                        openedNew = true;
                        Note("已打开 Antigravity 置顶 1" + pinIndex + (string.IsNullOrEmpty(title) ? "" : " (" + title + ")"));
                        break;
                    }
                } else {
                    // Prefer the "New Conversation" Button aligned with the "Conversations" section header
                    // (not the top Hyperlink or "New Conversation in Project" links, which bind to a project).
                    var convHeader = all.FirstOrDefault(x =>
                        x.Current.Name.Equals("Conversations", StringComparison.OrdinalIgnoreCase) ||
                        x.Current.Name == "对话");
                    var convButtons = all.Where(x =>
                        x.Current.ControlType == ControlType.Button &&
                        agyNewChatNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
                    A newBtn = null;
                    if (convHeader != null && convButtons.Length > 0) {
                        double hy = convHeader.Current.BoundingRectangle.Top;
                        newBtn = convButtons.OrderBy(x => Math.Abs(x.Current.BoundingRectangle.Top - hy)).First();
                    } else if (convButtons.Length == 1) {
                        newBtn = convButtons[0];
                    }
                    if (newBtn != null) {
                        if (newBtn.Current.IsOffscreen) {
                            object sp;
                            if (newBtn.TryGetCurrentPattern(ScrollItemPattern.Pattern, out sp)) {
                                ((ScrollItemPattern)sp).ScrollIntoView();
                                Thread.Sleep(180);
                            }
                        }
                        Press(newBtn);
                        openedNew = true;
                        Note("已在 Antigravity 对话区新建对话");
                        break;
                    }
                }
                bool sidebarVisible = all.Any(x =>
                    x.Current.Name.Equals("Conversations", StringComparison.OrdinalIgnoreCase) ||
                    x.Current.Name == "对话" ||
                    x.Current.Name.Equals("Projects", StringComparison.OrdinalIgnoreCase) ||
                    x.Current.Name.Equals("Pinned", StringComparison.OrdinalIgnoreCase));
                if (!sidebarVisible && !sidebarToggled) {
                    var toggle = all.FirstOrDefault(x =>
                        x.Current.Name.Equals("Toggle Sidebar", StringComparison.OrdinalIgnoreCase) ||
                        x.Current.Name.Contains("侧边栏"));
                    if (toggle != null) {
                        object pat;
                        if (toggle.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pat)) {
                            var ec = (ExpandCollapsePattern)pat;
                            if (ec.Current.ExpandCollapseState == ExpandCollapseState.Collapsed) ec.Expand();
                        } else if (toggle.TryGetCurrentPattern(InvokePattern.Pattern, out pat)) {
                            Press(toggle);
                        }
                        sidebarToggled = true;
                        Thread.Sleep(450);
                        continue;
                    }
                }
            } catch (ElementNotAvailableException) { }
            Thread.Sleep(300);
        }
        if (!openedNew) throw new InvalidOperationException(
            !string.IsNullOrEmpty(conversationId) ? "未找到来电对应的 Antigravity 对话 " + conversationId :
            (pinIndex > 0 ? "未找到 Antigravity 置顶列表" : "未找到 Antigravity 对话区的新建对话按钮"));

        for (int attempt = 0; attempt < 24; attempt++) {
            Thread.Sleep(300);
            Ready();
            try {
                controls = AgyControls();
                var starts = controls.Where(x =>
                    x.Current.ControlType == ControlType.Button &&
                    agyVoiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase)).ToArray();
                if (starts.Length != 1) continue;
            } catch (ElementNotAvailableException) {
                continue;
            }

            int existingAudio = FindAudioProcess(true);
            if (existingAudio == 0) existingAudio = FindAudioProcess(false);
            if (existingAudio != 0) ConnectVoiceOutput(existingAudio);
            else Note("等待 Antigravity 语音启动后绑定音频会话");

            controls = AgyControls();
            if (AgyVoiceExit(controls) != null) throw new InvalidOperationException("Antigravity 语音页面已变化");
            var start = controls.Single(x =>
                x.Current.ControlType == ControlType.Button &&
                agyVoiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase));
            Press(start);
            ours = true;
            Note("已请求启动 Antigravity 语音模式");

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
                try { exit = AgyVoiceExit(AgyControls()); }
                catch (ElementNotAvailableException) { continue; }
                if (!voiceConfirmed && exit != null) {
                    voiceConfirmed = true;
                    Note("已确认 Antigravity 语音模式控件: " + exit.Current.Name);
                }
                if (voiceConfirmed && audioConfirmed) return;
            }
            if (File.Exists(state) && audioPid == 0) Note("Antigravity 语音已请求启动，未找到可回传的音频会话");
            else if (File.Exists(state) && !audioConfirmed) Note("Antigravity 语音已请求启动，沿用预绑定音频 " + audioPid + "，未观察到活跃会话");
            if (File.Exists(state) && !voiceConfirmed) {
                Note("未确认 Antigravity 语音退出控件，记录当前语音相关按钮：");
                try {
                    var hints = AgyControls().Where(x =>
                        x.Current.Name.Length > 0 && x.Current.Name.Length < 40 &&
                        Regex.IsMatch(x.Current.Name, "voice|mic|mute|call|end|stop|exit|close|audio|语音|麦克风|静音|通话|挂断|结束|退出", RegexOptions.IgnoreCase));
                    foreach (var h in hints)
                        Note("AGY控件 " + h.Current.Name + " " + string.Join(",", h.GetSupportedPatterns().Select(y => y.ProgrammaticName)));
                } catch { }
            }
            return;
        }
        throw new InvalidOperationException("未找到 Antigravity 的 Start Voice mode 按钮");
    }

    private static void EndAgyVoice() {
        try {
            using (var process = Process.GetProcessById(owner)) {
                process.Refresh();
                if (process.MainWindowHandle == IntPtr.Zero) {
                    Note("Antigravity 窗口已关闭");
                    return;
                }
                win = process.MainWindowHandle;
            }
        } catch (ArgumentException) {
            Note("Antigravity 进程已退出");
            return;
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
                var controls = AgyControls();
                exit = AgyVoiceExit(controls);
                bool idle = exit == null && controls.Any(x =>
                    x.Current.ControlType == ControlType.Button &&
                    agyVoiceStartNames.Contains(x.Current.Name, StringComparer.OrdinalIgnoreCase));
                idleObservations = idle ? idleObservations + 1 : 0;
                if (idleObservations >= 3) {
                    Note("已确认 Antigravity 语音空闲");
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
                if (AgyVoiceExit(AgyControls()) == null) {
                    Note("已结束 Antigravity 语音模式");
                    return;
                }
            }
            Note("已请求结束 Antigravity 语音模式，请确认状态");
            return;
        }
        Note("未找到 Antigravity 语音结束按钮，请确认语音是否已结束");
    }
}
