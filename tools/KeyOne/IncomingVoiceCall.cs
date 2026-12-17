using System;
using System.IO;

partial class KeyOne {
    private static PhoneCallRequest activeIncoming;

    private static void FinishIncomingVoice() {
        var previous = activeIncoming;
        activeIncoming = null;
        if (previous != null) previous.Status("phone_ended");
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
            request.Status("starting_voice_" + request.Mode);
            Run(request.Mode == "dot" ? 2 : 1);
            if (ours) activeIncoming = request;
            request.Status(ours ? "voice_started" : "voice_start_unconfirmed");
        } catch {
            request.Status("voice_failed");
            throw;
        }
        return true;
    }
}
