using System;
using System.IO;
using System.Linq;
using System.Text;

internal static class PhoneCallCli {
    private static int Main(string[] args) {
        Console.OutputEncoding = new UTF8Encoding(false);
        try {
            if (args.Length == 1 && args[0] == "status") {
                Console.WriteLine(File.Exists(PhoneCallRequest.StatusPath)
                    ? File.ReadLines(PhoneCallRequest.StatusPath).LastOrDefault() ?? "idle" : "idle");
                return 0;
            }
            if (args.Length < 2 || args.Length > 3 || args[0] != "call" || !PhoneCallRequest.ValidMode(args[1])) {
                Console.Error.WriteLine("Usage: PhoneCall.exe call chatgpt|dot|agy or PhoneCall.exe status");
                return 2;
            }
            if (!PhoneCallRequest.Running("PhoneConsole", ".") || !PhoneCallRequest.Running("KeyOne", "../KeyOne") ||
                !PhoneCallRequest.Running("MicroSIP", "../MicroSIP-Lite"))
                throw new InvalidOperationException("Open the personal console, MicroSIP and its key helper first.");
            if (File.Exists(PhoneCallRequest.StatePath) || File.Exists(PhoneCallRequest.RequestPath) ||
                File.Exists(PhoneCallRequest.AnswerPath))
                throw new InvalidOperationException("The telephone is busy.");
            string target = "";
            if (args.Length == 3 && args[1] == "agy") {
                target = args[2].Trim();
                if (target.Length > 64 || !target.All(c => char.IsLetterOrDigit(c) || c == '-'))
                    throw new InvalidOperationException("Invalid Antigravity conversation ID.");
            }
            var request = new PhoneCallRequest(Guid.NewGuid().ToString("N"), args[1], target, DateTime.UtcNow.Ticks);
            try { request.Write(PhoneCallRequest.RequestPath); }
            catch (IOException) { throw new InvalidOperationException("The telephone is busy."); }
            Console.WriteLine(request.Id + " submitted");
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
