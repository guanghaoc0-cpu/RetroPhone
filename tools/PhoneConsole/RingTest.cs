using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Windows.Forms;

sealed class RingSipProgress {
    private string callId;
    private string remaining = "";
    private readonly string destination;

    public RingSipProgress(string destination) {
        this.destination = destination;
    }

    public bool Ringing { get; private set; }
    public bool Answered { get; private set; }
    public bool Ended { get; private set; }
    public int Rejection { get; private set; }

    public void Read(string addedText) {
        const string delimiter = "--end msg--";
        remaining += addedText;
        int end;
        while ((end = remaining.IndexOf(delimiter, StringComparison.Ordinal)) >= 0) {
            ReadMessage(remaining.Substring(0, end));
            remaining = remaining.Substring(end + delimiter.Length);
        }
        if (remaining.Length > 128 * 1024)
            remaining = remaining.Substring(remaining.Length - 64 * 1024);
    }

    private void ReadMessage(string message) {
        var id = Regex.Match(message, @"(?im)^(?:Call-ID|i):[ \t]*([^\r\n]+)");
        if (!id.Success) return;
        string candidate = id.Groups[1].Value.Trim();
        if (callId == null && Regex.IsMatch(message, @"(?m)^INVITE " + Regex.Escape(destination) + @"(?::5060)?(?:;[^ \r\n]+)? SIP/2\.0\r?$"))
            callId = candidate;
        if (candidate != callId) return;

        if (Regex.IsMatch(message, @"(?m)^BYE sip:")) Ended = true;
        if (!Regex.IsMatch(message, @"(?im)^CSeq:[ \t]*\d+[ \t]+INVITE\r?$")) return;
        var response = Regex.Match(message, @"(?m)^SIP/2\.0 (\d{3}) ");
        if (!response.Success) return;
        int code = int.Parse(response.Groups[1].Value);
        if (code == 180) Ringing = true;
        if (code >= 200 && code < 300) Answered = true;
        if (code >= 400 && !Answered) { Rejection = code; Ended = true; }
    }
}

partial class ConsoleForm {
    private const int RingLimitSeconds = 12;
    private Button ringStart, ringCancel;
    private Label ringStatus;
    private RingSipProgress ringProgress;
    private Stopwatch ringTime;
    private long ringLogOffset;
    private string ringExe, ringLog, ringState;
    private PhoneCallRequest voiceRequest;
    private long outgoingStarted;

    private void SetupRingTest(Panel card) {
        var dir = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\MicroSIP-Lite"));
        ringExe = Path.Combine(dir, "MicroSIP.exe");
        ringLog = Path.Combine(dir, "MicroSIP_log.txt");
        ringState = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "call.state");
        ringStart = Place(card, new Button { Text = "测试响铃", BackColor = teal, ForeColor = Color.White, FlatStyle = FlatStyle.Flat }, 548, 14, 132, 38);
        ringCancel = Place(card, new Button { Text = "停止响铃", BackColor = Color.White, FlatStyle = FlatStyle.Flat, Enabled = false }, 692, 14, 132, 38);
        ringStatus = TextAt(card, "测试来电最多等待 12 秒", 548, 63, 276, 44);
        ringStart.Click += (sender, args) => TryRingAction(StartRingTest);
        ringCancel.Click += (sender, args) => TryRingAction(() => StopRingTest("已请求停止响铃"));
        timer.Tick += (sender, args) => TryRingAction(() => { UpdateRingTest(); ReadVoiceRequest(); });
        FormClosing += (sender, args) => {
            if (!args.Cancel) TryRingAction(() => StopRingTest("已请求停止响铃"));
        };
    }

    private void TryRingAction(Action action) {
        try { action(); }
        catch (Exception error) { ringStatus.Text = error.Message; }
    }

    private string RingDestination() {
        string profile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ring-target.txt");
        if (!File.Exists(profile))
            throw new InvalidOperationException("请先创建 ring-target.txt（格式：分机号@局域网IPv4）");
        string target = File.ReadAllText(profile).Trim();
        var fields = target.Split('@');
        IPAddress ip;
        if (fields.Length != 2 || !Regex.IsMatch(fields[0], @"^[0-9]{1,12}$") ||
            !Regex.IsMatch(fields[1], @"^(?:[0-9]{1,3}\.){3}[0-9]{1,3}$") ||
            !IPAddress.TryParse(fields[1], out ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            throw new InvalidOperationException("ring-target.txt 格式应为号码@IPv4");
        var bytes = ip.GetAddressBytes();
        if (!(bytes[0] == 10 || (bytes[0] == 192 && bytes[1] == 168) ||
              (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)))
            throw new InvalidOperationException("测试目标须为局域网地址");
        return "sip:" + fields[0] + "@" + ip.ToString();
    }

    private bool RingClientRunning() {
        var clients = Process.GetProcessesByName("MicroSIP");
        try {
            return clients.Any(client => {
                try { return string.Equals(client.MainModule.FileName, ringExe, StringComparison.OrdinalIgnoreCase); }
                catch (System.ComponentModel.Win32Exception) { return false; }
                catch (InvalidOperationException) { return false; }
            });
        } finally {
            foreach (var client in clients) client.Dispose();
        }
    }

    private void RunRingCommand(string argument) {
        using (var child = Process.Start(new ProcessStartInfo(ringExe, argument) {
            WorkingDirectory = Path.GetDirectoryName(ringExe),
            UseShellExecute = false,
            CreateNoWindow = true
        })) {
            if (child == null) throw new InvalidOperationException("无法启动 MicroSIP 命令");
        }
    }

    private void ReadVoiceRequest() {
        if (!File.Exists(PhoneCallRequest.RequestPath)) return;
        PhoneCallRequest request;
        try { request = PhoneCallRequest.Read(PhoneCallRequest.RequestPath); }
        finally { File.Delete(PhoneCallRequest.RequestPath); }
        try {
            if (!request.IsFresh) { request.Status("expired"); return; }
            StartVoiceRing(request);
        } catch {
            request.Status("rejected");
            throw;
        }
    }

    private void StartVoiceRing(PhoneCallRequest request) {
        if (ringTime != null || File.Exists(ringState)) throw new InvalidOperationException("电话正忙。");
        if (!PhoneCallRequest.Running("KeyOne", "../KeyOne")) throw new InvalidOperationException("请先启用个人版按键助手。");
        voiceRequest = request;
        try { StartRingTest(); }
        catch { voiceRequest = null; throw; }
        voiceRequest.Status("dialing");
    }

    private void RingVoiceFromConsole(string mode) {
        TryRingAction(() => StartVoiceRing(new PhoneCallRequest(
            Guid.NewGuid().ToString("N"), mode, "", DateTime.UtcNow.Ticks)));
    }

    private void StartRingTest() {
        if (ringTime != null) return;
        if (File.Exists(ringState)) throw new InvalidOperationException("通话中，请先挂机");
        if (!RingClientRunning()) throw new InvalidOperationException("请先启动项目中的 MicroSIP");
        string destination = RingDestination();
        ringLogOffset = File.Exists(ringLog) ? new FileInfo(ringLog).Length : 0;
        ringProgress = new RingSipProgress(destination);
        outgoingStarted = DateTime.UtcNow.Ticks;
        RunRingCommand(destination);
        ringTime = Stopwatch.StartNew();
        ringStart.Enabled = false;
        ringCancel.Enabled = true;
        ringStatus.Text = "呼叫已发出，等待电话终端响应";
    }

    private void StopRingTest(string message) {
        if (ringTime == null) return;
        if (!File.Exists(ringState) && !ringProgress.Answered && !ringProgress.Ended && RingClientRunning()) {
            // Cancels the outgoing dialing leg. Incoming and connected calls are left alone.
            RunRingCommand("/hangupcalling");
        }
        if (voiceRequest != null) voiceRequest.Status("ring_stopped");
        FinishRingTest(message);
    }

    private void FinishRingTest(string message) {
        ringTime = null;
        voiceRequest = null;
        ringStart.Enabled = true;
        ringCancel.Enabled = false;
        ringStatus.Text = message;
    }

    private void UpdateRingTest() {
        if (ringTime == null) return;
        try {
            if (File.Exists(ringLog)) {
                using (var log = new FileStream(ringLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                    if (log.Length < ringLogOffset) ringLogOffset = 0;
                    log.Position = ringLogOffset;
                    using (var reader = new StreamReader(log)) {
                        ringProgress.Read(reader.ReadToEnd());
                        ringLogOffset = log.Position;
                    }
                }
            }
        } catch (IOException) {
            // The timeout still applies while the SIP client rotates its log.
        }

        if (voiceRequest != null && ringProgress.Answered && !ringProgress.Ended && File.Exists(ringState)) {
            long stamp = File.GetLastWriteTimeUtc(ringState).Ticks;
            if (stamp >= outgoingStarted) {
                if (File.Exists(PhoneCallRequest.AnswerPath)) File.Delete(PhoneCallRequest.AnswerPath);
                var pickedUp = new PhoneCallRequest(voiceRequest.Id, voiceRequest.Mode, voiceRequest.Greeting, voiceRequest.Created, stamp);
                pickedUp.Write(PhoneCallRequest.AnswerPath);
                pickedUp.Status("answered");
                FinishRingTest("已接听，正在启动实时语音");
                return;
            }
        }
        if (voiceRequest == null && (ringProgress.Answered || File.Exists(ringState))) {
            FinishRingTest("已接听，放回听筒结束测试");
        } else if (ringProgress.Ended) {
            if (voiceRequest != null) voiceRequest.Status("sip_ended_" + ringProgress.Rejection);
            FinishRingTest(ringProgress.Rejection == 0 ? "测试呼叫已结束" : "远端返回 SIP " + ringProgress.Rejection);
        } else if (ringTime.Elapsed.TotalSeconds >= RingLimitSeconds) {
            StopRingTest(ringProgress.Ringing ? "振铃超时，已请求停止" : "未确认振铃，已请求停止");
        } else if (ringProgress.Ringing) {
            ringStatus.Text = "电话终端已报告振铃";
        }
    }
}
