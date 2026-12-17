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
                Console.Error.WriteLine("Usage: PhoneCall.exe call chatgpt|dot or PhoneCall.exe status");
                return 2;
            }
            if (!PhoneCallRequest.Running("PhoneConsole", ".") || !PhoneCallRequest.Running("KeyOne", "../KeyOne") ||
                !PhoneCallRequest.Running("MicroSIP", "../MicroSIP-Lite"))
                throw new InvalidOperationException("Open the personal console, MicroSIP and its key helper first.");
            if (File.Exists(PhoneCallRequest.StatePath) || File.Exists(PhoneCallRequest.AnswerPath))
                throw new InvalidOperationException("The telephone is busy.");
            var request = new PhoneCallRequest(Guid.NewGuid().ToString("N"), args[1], "", DateTime.UtcNow.Ticks);
            request.Write(PhoneCallRequest.RequestPath);
            Console.WriteLine(request.Id + " submitted");
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
