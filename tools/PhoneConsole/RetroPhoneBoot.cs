using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using NAudio.CoreAudioApi;

internal static class RetroPhoneBoot {
    private static readonly string ConsoleDir = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
    private static readonly string MicroSipDir = Path.GetFullPath(Path.Combine(ConsoleDir, "..", "MicroSIP-Lite"));
    private static readonly string KeyOneDir = Path.GetFullPath(Path.Combine(ConsoleDir, "..", "KeyOne"));
    private static readonly string LogPath = Path.Combine(ConsoleDir, "boot-check.log");

    private static string ShortcutPath {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "RetroPhone.lnk"); }
    }

    [STAThread]
    private static int Main(string[] args) {
        Application.EnableVisualStyles();
        bool startup = args.Any(a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));
        bool checkOnly = args.Any(a => a.Equals("--check-only", StringComparison.OrdinalIgnoreCase));
        bool install = args.Any(a => a.Equals("--install-startup", StringComparison.OrdinalIgnoreCase));
        bool remove = args.Any(a => a.Equals("--remove-startup", StringComparison.OrdinalIgnoreCase));
        bool quiet = args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));

        try {
            if (install) {
                InstallStartup();
                AppendLog("Installed startup shortcut: " + ShortcutPath);
                if (!quiet) MessageBox.Show("已添加复古电话开机自检自启：\n" + ShortcutPath, "RetroPhone 自检", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            if (remove) {
                if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
                AppendLog("Removed startup shortcut: " + ShortcutPath);
                if (!quiet) MessageBox.Show("已移除复古电话开机自启。", "RetroPhone 自检", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
        } catch (Exception ex) {
            AppendLog("Startup registration error: " + ex.Message);
            if (!quiet) MessageBox.Show("开机自启配置失败：\n" + ex.Message, "RetroPhone 自检", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }

        bool first;
        using (var mutex = new Mutex(true, "RetroPhoneBootLauncher", out first)) {
            if (!first) return 0;

            if (startup) Thread.Sleep(6000);

            var ok = new List<string>();
            var warnings = new List<string>();
            var errors = new List<string>();

            CheckNetworkAndSipTarget(startup ? 5 : 2, ok, warnings, errors);
            CheckAudioEndpoints(ok, warnings, errors);
            CheckAndRecoverMarkers(checkOnly, ok, warnings, errors);

            if (!checkOnly) {
                EnsureProcessesRunning(ok, warnings, errors);
            } else {
                CheckProcessesReadOnly(ok, warnings);
            }

            string report = BuildReport(ok, warnings, errors);
            AppendLog(report);

            int exitCode = errors.Count > 0 ? 1 : 0;
            if (checkOnly || quiet) return exitCode;

            if (startup) {
                if (errors.Count > 0 || warnings.Count > 0) {
                    MessageBox.Show(report, "RetroPhone 开机自检发现异常", MessageBoxButtons.OK,
                        errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                } else {
                    ShowBalloon("RetroPhone 已就绪", "电话链路、虚拟声卡、MicroSIP、控制台和按键助手全部正常。");
                }
            } else {
                string title = errors.Count > 0 ? "RetroPhone 自检：发现异常" :
                    (warnings.Count > 0 ? "RetroPhone 自检：已启动（有提醒）" : "RetroPhone 自检：全部就绪");
                MessageBox.Show(report, title, MessageBoxButtons.OK,
                    errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            return exitCode;
        }
    }

    private static string ResolveTargetIp() {
        string profile = Path.Combine(ConsoleDir, "ring-target.txt");
        if (!File.Exists(profile)) return null;
        string target = File.ReadAllText(profile).Trim();
        var parts = target.Split('@');
        IPAddress ip;
        if (parts.Length == 2 && IPAddress.TryParse(parts[1], out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            return ip.ToString();
        return null;
    }

    private static void CheckNetworkAndSipTarget(int attempts, List<string> ok, List<string> warnings, List<string> errors) {
        string targetIp = ResolveTargetIp();
        if (string.IsNullOrEmpty(targetIp)) {
            warnings.Add("未配置 ring-target.txt，跳过局域网 SIP 终端连通性检测（格式：分机号@局域网IPv4）");
            return;
        }
        string subnetPrefix = string.Join(".", targetIp.Split('.').Take(3)) + ".";
        bool nicUp = false;
        string nicDesc = "";
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()) {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            var ipProps = nic.GetIPProperties();
            foreach (var ua in ipProps.UnicastAddresses) {
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                    ua.Address.ToString().StartsWith(subnetPrefix, StringComparison.Ordinal)) {
                    nicUp = true;
                    nicDesc = nic.Name + " (" + ua.Address + ")";
                    break;
                }
            }
            if (nicUp) break;
        }
        if (nicUp) ok.Add("对应网段网卡在线：" + nicDesc);
        else errors.Add("未检测到 " + subnetPrefix + "x 网段网卡在线（请检查网络连接）");

        bool pingOk = false;
        long rtt = -1;
        using (var ping = new Ping()) {
            for (int i = 0; i < attempts; i++) {
                try {
                    var reply = ping.Send(targetIp, 1200);
                    if (reply != null && reply.Status == IPStatus.Success) {
                        pingOk = true;
                        rtt = reply.RoundtripTime;
                        break;
                    }
                } catch { }
                if (i + 1 < attempts) Thread.Sleep(1800);
            }
        }
        if (pingOk) ok.Add("SIP 终端连通：" + targetIp + " (" + rtt + " ms)");
        else errors.Add("SIP 终端 (" + targetIp + ") Ping 不通（请检查设备供电与网络连接）");
    }

    private static void CheckAudioEndpoints(List<string> ok, List<string> warnings, List<string> errors) {
        try {
            using (var enumerator = new MMDeviceEnumerator()) {
                CheckEndpoint(enumerator, DataFlow.Capture, "^CABLE Output \\(VB-Audio", "VB-CABLE 上行录音", false, ok, warnings, errors);
                CheckEndpoint(enumerator, DataFlow.Render, "^CABLE Input \\(VB-Audio", "VB-CABLE 上行播放", false, ok, warnings, errors);
                CheckEndpoint(enumerator, DataFlow.Render, "Steam Streaming Microphone", "Steam 下行播放", true, ok, warnings, errors);
                CheckEndpoint(enumerator, DataFlow.Capture, "Steam Streaming Microphone", "Steam 下行录音", true, ok, warnings, errors);
            }
        } catch (Exception ex) {
            errors.Add("音频端点枚举失败：" + ex.Message);
        }
    }

    private static void CheckEndpoint(MMDeviceEnumerator enumerator, DataFlow flow, string pattern, string label,
        bool check48kStereo, List<string> ok, List<string> warnings, List<string> errors) {
        var matches = enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active)
            .Where(d => Regex.IsMatch(d.FriendlyName, pattern)).ToList();
        try {
            if (matches.Count == 0) {
                errors.Add(label + " 未就绪（设备未启用或丢失）");
                return;
            }
            var dev = matches[0];
            bool muted = dev.AudioEndpointVolume.Mute;
            int vol = (int)Math.Round(dev.AudioEndpointVolume.MasterVolumeLevelScalar * 100);
            if (muted) warnings.Add(label + " 当前处于静音状态（音量 " + vol + "%）");
            else ok.Add(label + " 正常（音量 " + vol + "%）");

            if (check48kStereo) {
                try {
                    var fmt = dev.AudioClient.MixFormat;
                    if (fmt.SampleRate != 48000 || fmt.Channels != 2)
                        warnings.Add(label + " 格式为 " + fmt.SampleRate + "Hz/" + fmt.Channels + "ch（建议 48000Hz/2ch 防变速）");
                } catch { }
            }
        } finally {
            foreach (var d in matches) d.Dispose();
        }
    }

    private static void CheckAndRecoverMarkers(bool checkOnly, List<string> ok, List<string> warnings, List<string> errors) {
        string statePath = Path.Combine(ConsoleDir, "call.state");
        string restorePath = Path.Combine(ConsoleDir, "call.restore");
        string reqPath = Path.Combine(ConsoleDir, "phone-call.request");
        string ansPath = Path.Combine(ConsoleDir, "phone-call.answer");
        string prevOutPath = Path.Combine(KeyOneDir, "previous-output.txt");

        bool sipRunning = PhoneCallRequest.Running("MicroSIP", "../MicroSIP-Lite");
        if (!sipRunning && (File.Exists(statePath) || File.Exists(restorePath))) {
            if (checkOnly) {
                warnings.Add("MicroSIP 未运行，但存在残留的 call.state / call.restore 标记");
            } else {
                string callEnd = Path.Combine(ConsoleDir, "CallEnd.exe");
                if (File.Exists(callEnd)) {
                    try {
                        using (var p = Process.Start(new ProcessStartInfo(callEnd) { WorkingDirectory = ConsoleDir, UseShellExecute = false })) {
                            if (p != null) p.WaitForExit(5000);
                        }
                    } catch (Exception ex) { warnings.Add("调用 CallEnd 恢复残留状态失败：" + ex.Message); }
                }
                if (File.Exists(statePath) || File.Exists(restorePath))
                    warnings.Add("已尝试自动恢复默认麦克风，但仍有残留标记，请检查 call.log");
                else
                    ok.Add("已自动清理上次遗留的音频状态标记");
            }
        }
        if (!sipRunning && !checkOnly) {
            if (File.Exists(reqPath)) try { File.Delete(reqPath); } catch { }
            if (File.Exists(ansPath)) try { File.Delete(ansPath); } catch { }
        }
        if (File.Exists(prevOutPath) && !sipRunning) {
            ok.Add("检测到残留应用输出标记，KeyOne 启动时将自动尝试恢复");
        }
    }

    private static bool IsUdp5060Listening() {
        try {
            return IPGlobalProperties.GetIPGlobalProperties()
                .GetActiveUdpListeners().Any(ep => ep.Port == 5060);
        } catch { return false; }
    }

    private static void CheckProcessesReadOnly(List<string> ok, List<string> warnings) {
        if (PhoneCallRequest.Running("MicroSIP", "../MicroSIP-Lite")) ok.Add("MicroSIP 运行中" + (IsUdp5060Listening() ? "（UDP 5060 已监听）" : "（UDP 5060 未监听）"));
        else warnings.Add("MicroSIP 未运行");
        if (PhoneCallRequest.Running("PhoneConsole", ".")) ok.Add("PhoneConsole 运行中");
        else warnings.Add("PhoneConsole 未运行");
        if (PhoneCallRequest.Running("KeyOne", "../KeyOne")) ok.Add("KeyOne 按键助手运行中");
        else warnings.Add("KeyOne 按键助手未运行");
    }

    private static void EnsureProcessesRunning(List<string> ok, List<string> warnings, List<string> errors) {
        // 1. MicroSIP
        string sipExe = Path.Combine(MicroSipDir, "MicroSIP.exe");
        if (!File.Exists(sipExe)) {
            errors.Add("找不到 MicroSIP.exe：" + sipExe);
        } else {
            if (!PhoneCallRequest.Running("MicroSIP", "../MicroSIP-Lite")) {
                Process.Start(new ProcessStartInfo(sipExe) { WorkingDirectory = MicroSipDir, UseShellExecute = true });
            }
            bool listening = false;
            for (int i = 0; i < 32; i++) {
                if (IsUdp5060Listening()) { listening = true; break; }
                Thread.Sleep(250);
            }
            if (listening) ok.Add("MicroSIP 已就绪（UDP 5060 监听正常）");
            else warnings.Add("MicroSIP 已启动，但 8 秒内未检测到 UDP 5060 监听");
        }

        // 2. PhoneConsole
        string consoleExe = Path.Combine(ConsoleDir, "PhoneConsole.exe");
        if (!File.Exists(consoleExe)) {
            errors.Add("找不到 PhoneConsole.exe：" + consoleExe);
        } else {
            if (!PhoneCallRequest.Running("PhoneConsole", ".")) {
                Process.Start(new ProcessStartInfo(consoleExe) { WorkingDirectory = ConsoleDir, UseShellExecute = true });
                Thread.Sleep(400);
            }
            ok.Add("PhoneConsole 控制台已运行");
        }

        // 3. KeyOne
        string keyExe = Path.Combine(KeyOneDir, "KeyOne.exe");
        if (!File.Exists(keyExe)) {
            errors.Add("找不到 KeyOne.exe：" + keyExe);
        } else {
            if (!PhoneCallRequest.Running("KeyOne", "../KeyOne")) {
                Process.Start(new ProcessStartInfo(keyExe) { WorkingDirectory = KeyOneDir, UseShellExecute = true });
                Thread.Sleep(300);
            }
            ok.Add("KeyOne 按键助手已运行");
        }
    }

    private static void InstallStartup() {
        string exe = Path.Combine(ConsoleDir, "RetroPhoneBoot.exe");
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object shortcut = null;
        try {
            shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { ShortcutPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe });
            scType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "--startup" });
            scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { ConsoleDir });
            scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "RetroPhone 自检并启动 MicroSIP、控制台和按键助手" });
            scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
        } finally {
            if (shortcut != null) Marshal.ReleaseComObject(shortcut);
            if (shell != null) Marshal.ReleaseComObject(shell);
        }
    }

    private static void ShowBalloon(string title, string text) {
        using (var icon = new NotifyIcon()) {
            icon.Icon = System.Drawing.SystemIcons.Information;
            icon.Visible = true;
            icon.ShowBalloonTip(3500, title, text, ToolTipIcon.Info);
            Thread.Sleep(4000);
            icon.Visible = false;
        }
    }

    private static string BuildReport(List<string> ok, List<string> warnings, List<string> errors) {
        var sb = new StringBuilder();
        if (errors.Count > 0) {
            sb.AppendLine("【故障】");
            foreach (var e in errors) sb.AppendLine("× " + e);
            sb.AppendLine();
        }
        if (warnings.Count > 0) {
            sb.AppendLine("【提醒】");
            foreach (var w in warnings) sb.AppendLine("! " + w);
            sb.AppendLine();
        }
        sb.AppendLine("【正常项】");
        foreach (var o in ok) sb.AppendLine("✓ " + o);
        return sb.ToString().TrimEnd();
    }

    private static void AppendLog(string message) {
        try {
            string entry = "=== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===" + Environment.NewLine + message + Environment.NewLine;
            File.AppendAllText(LogPath, entry, new UTF8Encoding(false));
            var info = new FileInfo(LogPath);
            if (info.Length > 128 * 1024) {
                var lines = File.ReadAllLines(LogPath, Encoding.UTF8);
                File.WriteAllLines(LogPath, lines.Skip(Math.Max(0, lines.Length - 200)), new UTF8Encoding(false));
            }
        } catch { }
    }
}
