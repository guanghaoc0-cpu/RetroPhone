using System;
using System.IO;

partial class KeyOne {
    private static PhoneCallRequest activeIncoming;

    private static void TryStatus(PhoneCallRequest request, string status) {
        try { request.Status(status); }
        catch (Exception ex) { Note("状态写入失败 " + status + ": " + ex.Message); }
    }

    private static void FinishIncomingVoice() {
        var previous = activeIncoming;
        activeIncoming = null;
        if (previous != null) TryStatus(previous, "phone_ended");
    }

    private static bool TryStartIncomingVoice() {
        if (!File.Exists(PhoneCallRequest.AnswerPath)) return false;
        PhoneCallRequest request;
        try { request = PhoneCallRequest.Read(PhoneCallRequest.AnswerPath); }
        finally { File.Delete(PhoneCallRequest.AnswerPath); }

        if (!request.IsFresh || !File.Exists(state) || File.GetLastWriteTimeUtc(state).Ticks != request.CallStamp ||
            ours || armed) {
            request.Status("answer_no_longer_valid");
            return true;
        }
        try {
            Ready();
            TryStatus(request, "starting_voice_" + request.Mode);
            if (request.Mode == "agy") {
                if (!string.IsNullOrEmpty(request.Greeting)) RunAgyConversation(request.Greeting);
                else RunAgy();
            } else {
                Run(request.Mode == "dot" ? 2 : 1);
            }
            if (ours) activeIncoming = request;
            TryStatus(request, ours ? "voice_started" : "voice_start_unconfirmed");
        } catch {
            TryStatus(request, "voice_failed");
            throw;
        }
        return true;
    }
}
