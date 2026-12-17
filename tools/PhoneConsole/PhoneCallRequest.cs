using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed class PhoneCallRequest {
    private static readonly string Home = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "PhoneConsole"));
    internal static readonly string RequestPath = Path.Combine(Home, "phone-call.request");
    internal static readonly string AnswerPath = Path.Combine(Home, "phone-call.answer");
    internal static readonly string StatePath = Path.Combine(Home, "call.state");
    internal static readonly string StatusPath = Path.Combine(Home, "phone-call.status");
    internal readonly string Id, Mode, Greeting;
    internal readonly long Created, CallStamp;

    internal PhoneCallRequest(string id, string mode, string greeting, long created, long callStamp = 0) {
        Id = id;
        Mode = mode;
        Greeting = greeting;
        Created = created;
        CallStamp = callStamp;
    }

    internal bool IsFresh {
        get {
            long age = DateTime.UtcNow.Ticks - Created;
            return age >= 0 && age <= TimeSpan.FromSeconds(35).Ticks;
        }
    }

    internal static bool ValidMode(string mode) { return mode == "chatgpt" || mode == "dot"; }

    internal static PhoneCallRequest Read(string path) {
        var lines = File.ReadAllLines(path);
        long created, stamp;
        Guid id;
        if (lines.Length != 5 || !Guid.TryParseExact(lines[0], "N", out id) || !ValidMode(lines[1]) ||
            !long.TryParse(lines[2], NumberStyles.None, CultureInfo.InvariantCulture, out created) ||
            !long.TryParse(lines[3], NumberStyles.None, CultureInfo.InvariantCulture, out stamp))
            throw new InvalidDataException("Invalid phone request");
        string greeting = Encoding.UTF8.GetString(Convert.FromBase64String(lines[4]));
        if (greeting.Length > 120) throw new InvalidDataException("Message too long");
        return new PhoneCallRequest(lines[0], lines[1], greeting, created, stamp);
    }

    internal void Write(string path) {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllLines(temporary, new[] { Id, Mode, Created.ToString(CultureInfo.InvariantCulture),
                CallStamp.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(Encoding.UTF8.GetBytes(Greeting)) });
            File.Move(temporary, path);
        } finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal void Status(string status) {
        File.AppendAllText(StatusPath, DateTime.UtcNow.ToString("o") + " " + Id + " " + status + Environment.NewLine);
    }

    internal static bool Running(string app, string relativeDirectory) {
        string path = Path.GetFullPath(Path.Combine(Home, relativeDirectory, app + ".exe"));
        var processes = Process.GetProcessesByName(app);
        try {
            return processes.Any(p => {
                try { return string.Equals(p.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase); }
                catch (System.ComponentModel.Win32Exception) { return false; }
                catch (InvalidOperationException) { return false; }
            });
        } finally { foreach (var process in processes) process.Dispose(); }
    }
}
