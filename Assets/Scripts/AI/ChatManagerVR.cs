using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;

// Optional, if you prefer Unity's JsonUtility over Newtonsoft.
// JsonUtility needs simple DTOs without dictionaries.
[Serializable] public class WhisperResp { public string text; }

[Serializable] public class ChatMessage { public string role; public string content; }
[Serializable] public class ChatReq { public string model; public ChatMessage[] messages; }
[Serializable] public class ChatChoice { public ChatMessage message; }
[Serializable] public class ChatResp { public ChatChoice[] choices; }

public class ChatManagerVR : MonoBehaviour
{
    [Header("UI")]
    public TextMeshProUGUI userSpeechText;
    public TextMeshProUGUI responseText;

    [Header("Journal Integration (optional)")]
    public JournalBookView bookView;                 // assign if you want to append entries
    public System.Collections.Generic.List<MemoryEntry> journalEntries; // the same list used by bookView

    [Header("OpenAI (DEV ONLY—move to server in production)")]
    [Tooltip("DEV ONLY. Do NOT ship real keys in client builds.")]
    public string openAIApiKey = "REPLACE_ME_DEV_ONLY";
    [Tooltip("Chat model: e.g., gpt-4o-mini or gpt-4o")]
    public string chatModel = "gpt-4o-mini";
    [Tooltip("Whisper model")]
    public string whisperModel = "whisper-1";

    [Header("Transcription")]
    [Tooltip("Force recognition language code, e.g., 'ko' for Korean")]
    public string whisperLanguage = "ko";

    [Header("Timeouts")]
    public int networkTimeoutSeconds = 60;

    // Public entry point: pass in the recorded AudioClip
    public void ProcessRecordedAudioClip(AudioClip clip)
    {
        if (clip == null)
        {
            SetResponse("⚠️ 오디오가 없습니다.");
            return;
        }
        StartCoroutine(VoiceToJournalCoroutine(clip));
    }

    private IEnumerator VoiceToJournalCoroutine(AudioClip clip)
    {
        SetResponse("🎙️ 전사 중…");
        byte[] wavBytes = EncodeWav16(clip);

        // 1) Whisper transcription
        string transcript = null;
        yield return StartCoroutine(CallWhisper(wavBytes, text => transcript = text));

        if (string.IsNullOrEmpty(transcript))
        {
            SetResponse("⚠️ 전사 실패");
            yield break;
        }

        SetUser("👤 당신: " + transcript);

        // 2) Chat completion
        SetResponse("🤔 GPT가 응답 중…");
        string reply = null;
        yield return StartCoroutine(CallChat(transcript, r => reply = r));

        if (string.IsNullOrEmpty(reply))
        {
            SetResponse("⚠️ GPT 응답 실패");
            yield break;
        }

        SetResponse("🤖 GPT: " + reply);

        // 3) (Optional) Append to your journal list
        if (journalEntries != null)
        {
            var entry = new MemoryEntry
            {
                image = null,
                video = null,
                description = reply, // or use 'transcript' if you want raw user text, or combine both
                dateLabel = DateTime.Now.ToString("yyyy-MM-dd")
            };
            journalEntries.Add(entry);
            if (bookView != null)
                bookView.SetEntries(journalEntries);
        }
    }

    // ---------------- Whisper ----------------
    private IEnumerator CallWhisper(byte[] wavBytes, Action<string> onDone)
    {
        WWWForm form = new WWWForm();
        form.AddBinaryData("file", wavBytes, "speech.wav", "audio/wav");
        form.AddField("model", whisperModel);
        if (!string.IsNullOrEmpty(whisperLanguage))
            form.AddField("language", whisperLanguage);

        using (UnityWebRequest req = UnityWebRequest.Post("https://api.openai.com/v1/audio/transcriptions", form))
        {
            req.timeout = networkTimeoutSeconds;
            req.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                // Parse tiny JSON: {"text":"..."}
                var resp = JsonUtility.FromJson<WhisperResp>(req.downloadHandler.text);
                onDone?.Invoke(resp != null ? resp.text.Trim() : null);
            }
            else
            {
                onDone?.Invoke(null);
                SetResponse("⚠️ Whisper 오류: " + req.error);
            }
        }
    }

    // ---------------- Chat ----------------
    private IEnumerator CallChat(string userMessage, Action<string> onDone)
    {
        var messages = new ChatMessage[]
        {
            new ChatMessage { role = "system", content = "당신은 친절하고 간결한 한국어 비서입니다. 노년 사용자의 회상을 돕는 따뜻한 말투로 응답하세요." },
            new ChatMessage { role = "user", content = userMessage }
        };
        var reqObj = new ChatReq { model = chatModel, messages = messages };
        string json = JsonUtility.ToJson(reqObj);

        using (var req = new UnityWebRequest("https://api.openai.com/v1/chat/completions", "POST"))
        {
            req.timeout = networkTimeoutSeconds;
            byte[] postData = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(postData);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                // JsonUtility can't parse nested arrays easily unless DTOs are simple; these are simple.
                ChatResp resp = JsonUtility.FromJson<ChatResp>(req.downloadHandler.text);
                string reply = (resp?.choices != null && resp.choices.Length > 0) ? resp.choices[0].message.content.Trim() : null;
                onDone?.Invoke(reply);
            }
            else
            {
                onDone?.Invoke(null);
                SetResponse("⚠️ GPT 오류: " + req.error);
            }
        }
    }

    // ---------------- WAV Encoder (PCM16) ----------------
    // Encodes an AudioClip to 16-bit WAV (mono/stereo preserved).
    private byte[] EncodeWav16(AudioClip clip)
    {
        int channels = clip.channels;
        int hz = clip.frequency;
        float[] samples = new float[clip.samples * channels];
        clip.GetData(samples, 0);

        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            int byteCount = samples.Length * 2; // 16-bit
            // RIFF header
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + byteCount);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            // fmt
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)channels);
            writer.Write(hz);
            writer.Write(hz * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            // data
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(byteCount);

            // samples
            const float clamp = 32767f;
            for (int i = 0; i < samples.Length; i++)
            {
                short s = (short)Mathf.Clamp(samples[i] * clamp, short.MinValue, short.MaxValue);
                writer.Write(s);
            }
            writer.Flush();
            return stream.ToArray();
        }
    }

    // ---------------- UI helpers ----------------
    private void SetUser(string msg)
    {
        if (userSpeechText) userSpeechText.text = msg;
        Debug.Log(msg);
    }
    private void SetResponse(string msg)
    {
        if (responseText) responseText.text = msg;
        Debug.Log(msg);
    }
}
