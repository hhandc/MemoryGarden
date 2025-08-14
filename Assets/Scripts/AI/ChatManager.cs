using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.Networking;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using System.Text;

public class ChatManager : MonoBehaviour
{
    [Header("UI")]
    public TextMeshProUGUI userSpeechText;
    public TextMeshProUGUI responseText;

    [Header("OpenAI")]
    public string openAIApiKey = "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"; // <- replace this
    public string model = "gpt-3.5-turbo";

    public void ProcessRecordedAudio(string audioFilePath)
    {
        StartCoroutine(SendToWhisper(audioFilePath));
    }

    IEnumerator SendToWhisper(string audioPath)
    {
        byte[] audioBytes = File.ReadAllBytes(audioPath);
        WWWForm form = new WWWForm();
        form.AddBinaryData("file", audioBytes, "recorded.wav", "audio/wav");
        form.AddField("model", "whisper-1");
        form.AddField("language", "ko"); // Force Korean transcription

        UnityWebRequest request = UnityWebRequest.Post("https://api.openai.com/v1/audio/transcriptions", form);
        request.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            // Parse result
            string rawJson = request.downloadHandler.text;
            string transcript = JsonConvert.DeserializeObject<WhisperResponse>(rawJson).text.Trim();

            // Show what the user said
            userSpeechText.text = "👤 당신: " + transcript;

            // Send to GPT
            StartCoroutine(SendToGPT(transcript));
        }
        else
        {
            responseText.text = "⚠️ Whisper 오류: " + request.error;
        }
    }

    IEnumerator SendToGPT(string userMessage)
    {
        responseText.text = "🤔 GPT가 응답 중...";

        var messages = new[]
        {
            new { role = "system", content = "당신은 친절한 한국어 비서입니다." },
            new { role = "user", content = userMessage }
        };

        var payload = new { model = model, messages = messages };
        string jsonData = JsonConvert.SerializeObject(payload);

        UnityWebRequest request = new UnityWebRequest("https://api.openai.com/v1/chat/completions", "POST");
        byte[] postData = Encoding.UTF8.GetBytes(jsonData);
        request.uploadHandler = new UploadHandlerRaw(postData);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            string json = request.downloadHandler.text;
            var response = JsonConvert.DeserializeObject<OpenAIResponse>(json);
            string reply = response.choices[0].message.content.Trim();

            responseText.text = "🤖 GPT: " + reply;
            Speak(reply);
        }
        else
        {
            responseText.text = "⚠️ GPT 오류: " + request.error;
        }
    }

    void Speak(string message)
    {
        Process process = new Process();
        process.StartInfo.FileName = "/usr/bin/say";
        process.StartInfo.Arguments = "-v Yuna \"" + message + "\""; // Korean voice
        process.StartInfo.UseShellExecute = false;
        process.Start();
    }

    // Whisper API response
    [System.Serializable]
    public class WhisperResponse
    {
        public string text;
    }

    // GPT response structure
    [System.Serializable]
    public class OpenAIResponse
    {
        public Choice[] choices;
    }

    [System.Serializable]
    public class Choice
    {
        public Message message;
    }

    [System.Serializable]
    public class Message
    {
        public string role;
        public string content;
    }
}
