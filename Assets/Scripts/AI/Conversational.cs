using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;

public class ConversationalJournalOneShot : MonoBehaviour
{
    [Header("NPC & Prompt")]
    [Tooltip("NPC의 음성 출력용 AudioSource (선택). 없으면 화면에 텍스트만 표시됩니다.")]
    public AudioSource npcAudio;
    [Tooltip("시작 안내 음성 클립 (선택). 지정하면 이 클립을 재생합니다.")]
    public AudioClip promptClip;
    [TextArea]
    public string promptText = "저한테 오늘의 일기를 얘기해주시면, 제가 대신 적어드릴게요!";

    [Header("Conversation Panel (World Space)")]
    public GameObject panelRoot;          // 작은 상태 패널 (World Space)
    public Transform playerCamera;        // XR Origin → CenterEye/Main Camera
    public Vector3 localOffset = new Vector3(0f, -0.08f, 0.65f);
    public bool attachToHead = true;

    [Header("UI")]
    public TextMeshProUGUI statusText;    // 상태: "녹음 중…", "전사 중…"
    public TextMeshProUGUI lastUserText;  // 사용자가 말한 마지막 문장 표시 (선택)
    public Button stopButton;             // 정지/저장 버튼
    public Button closeButton;            // 닫기(저장 없이)

    [Header("Journal Integration")]
    public JournalBookView bookView;                  // 기존 북 뷰
    public List<MemoryEntry> runtimeEntries;          // 북과 공유하는 리스트

    [Header("OpenAI (DEV only — production에선 서버 경유)")]
    public string openAIApiKey = "";     // 빈 값이면 STUB 전사를 사용합니다.
    public string whisperModel = "whisper-1";
    public string forceLanguage = "ko";

    [Header("Recording")]
    public int sampleRate = 16000;
    [Range(2, 180)] public int maxSeconds = 30;

    // ---- internal ----
    private bool isRecording = false;
    private float recordStartTime;
    private AudioClip micClip;
    private string micDevice = null; // null=default
    private CanvasGroup cg;
    private Transform originalParent;

    // ===== DTOs (중복 정의 방지 위해 내부 클래스로 정의) =====
    [Serializable] private class _WhisperResp { public string text; }

    void Awake()
    {
        if (panelRoot)
        {
            cg = panelRoot.GetComponent<CanvasGroup>();
            if (!cg) cg = panelRoot.AddComponent<CanvasGroup>();
            panelRoot.SetActive(false);
            cg.alpha = 0f;
        }

        if (stopButton)  stopButton.onClick.AddListener(StopAndSave);
        if (closeButton) closeButton.onClick.AddListener(CloseWithoutSaving);
    }

    void LateUpdate()
    {
        if (panelRoot && panelRoot.activeSelf && attachToHead && playerCamera)
        {
            panelRoot.transform.position = playerCamera.TransformPoint(localOffset);
            panelRoot.transform.rotation = playerCamera.rotation;
        }

        // 안전 제한: 너무 길게 녹음되면 자동 종료
        if (isRecording && (Time.time - recordStartTime) > maxSeconds)
        {
            StopAndSave();
        }
    }

    // =========================
    // Public API (버튼에서 호출)
    // =========================

    // 일기 쓰기 버튼에서 이 함수를 호출하세요.
    public void StartDiaryTalk()
    {
        // 패널 열고 안내 말하기
        OpenPanel();

        // NPC 음성 또는 텍스트 안내
        if (npcAudio && promptClip)
        {
            npcAudio.PlayOneShot(promptClip);
        }
        SetStatus(promptText);

        // 녹음 시작
        BeginRecording();
    }

    public void StopAndSave()
    {
        if (!isRecording)
        {
            // 이미 정지 상태면 그냥 닫기
            ClosePanel();
            return;
        }

        // 1) 녹음 정지 + 실제 길이로 클립 만들기
        AudioClip finalClip = EndRecordingAndTrim();
        if (finalClip == null)
        {
            SetStatus("녹음 실패 혹은 너무 짧습니다. 다시 시도해 주세요.");
            return;
        }

        // 2) 전사 → 저장
        StartCoroutine(TranscribeAndSave(finalClip));
    }

    public void CloseWithoutSaving()
    {
        if (isRecording)
        {
            try { Microphone.End(micDevice); } catch { }
            isRecording = false;
        }
        ClosePanel();
    }

    // =========================
    // Panel / UI
    // =========================
    private void OpenPanel()
    {
        if (!panelRoot || !playerCamera) return;

        originalParent = panelRoot.transform.parent;
        if (attachToHead) panelRoot.transform.SetParent(playerCamera, false);

        panelRoot.transform.localPosition = localOffset;
        panelRoot.transform.localRotation = Quaternion.identity;

        panelRoot.SetActive(true);
        if (cg) cg.alpha = 1f;

        if (statusText)    statusText.text = "";
        if (lastUserText)  lastUserText.text = "";
    }

    private void ClosePanel()
    {
        if (!panelRoot) return;

        if (attachToHead && panelRoot.transform.parent == playerCamera && originalParent)
            panelRoot.transform.SetParent(originalParent, true);

        panelRoot.SetActive(false);
        if (cg) cg.alpha = 0f;
    }

    private void SetStatus(string msg)
    {
        if (statusText) statusText.text = msg;
        // Debug.Log(msg);
    }

    // =========================
    // Recording
    // =========================
    private void BeginRecording()
    {
        if (isRecording) return;

        try
        {
            micClip = Microphone.Start(micDevice, false, maxSeconds, sampleRate);
            recordStartTime = Time.time;
            isRecording = true;
            SetStatus("녹음 중… 멈추시려면 '정지' 버튼을 누르세요.");
        }
        catch (Exception e)
        {
            SetStatus("마이크 시작 실패: " + e.Message);
            isRecording = false;
        }
    }

    private AudioClip EndRecordingAndTrim()
    {
        if (!isRecording) return null;

        float duration = Time.time - recordStartTime;
        isRecording = false;

        try { Microphone.End(micDevice); } catch { }

        if (micClip == null || duration < 0.3f)
            return null;

        int samples = Mathf.CeilToInt(duration * sampleRate);
        samples = Mathf.Min(samples, micClip.samples);

        float[] data = new float[samples * micClip.channels];
        micClip.GetData(data, 0);

        AudioClip trimmed = AudioClip.Create("DiaryTurn", samples, micClip.channels, sampleRate, false);
        trimmed.SetData(data, 0);
        return trimmed;
    }

    // =========================
    // Transcribe + Save
    // =========================
    private IEnumerator TranscribeAndSave(AudioClip clip)
    {
        SetStatus("전사 중…");

        string transcript = null;

        if (string.IsNullOrEmpty(openAIApiKey))
        {
            // 네트워크 없이 테스트용 STUB
            yield return new WaitForSeconds(0.5f);
            transcript = "오늘 손자와 공원에서 산책하면서 정말 행복했어요.";
        }
        else
        {
            byte[] wav = EncodeWav16(clip);
            yield return StartCoroutine(CallWhisper(wav, text => transcript = text));
        }

        if (string.IsNullOrWhiteSpace(transcript))
        {
            SetStatus("전사 실패. 다시 시도해 주세요.");
            yield break;
        }

        if (lastUserText) lastUserText.text = "👤 당신: " + transcript;

        // 새 일기 저장
        if (runtimeEntries == null) runtimeEntries = new List<MemoryEntry>();

        var entry = new MemoryEntry
        {
            image = null,
            video = null,
            description = transcript,                      // 사용자가 말한 그대로 저장
            dateLabel = DateTime.Now.ToString("yyyy-MM-dd")
        };
        runtimeEntries.Add(entry);

        if (bookView) bookView.SetEntries(runtimeEntries);

        SetStatus("저장되었습니다. '일기' 버튼에서 확인하실 수 있어요.");
        yield return new WaitForSeconds(0.4f);
        ClosePanel();
    }

    // =========================
    // Whisper API (only if key set)
    // =========================
    private IEnumerator CallWhisper(byte[] wav, Action<string> onDone)
    {
        WWWForm form = new WWWForm();
        form.AddBinaryData("file", wav, "speech.wav", "audio/wav");
        form.AddField("model", whisperModel);
        if (!string.IsNullOrEmpty(forceLanguage)) form.AddField("language", forceLanguage);

        using (var req = UnityWebRequest.Post("https://api.openai.com/v1/audio/transcriptions", form))
        {
            req.SetRequestHeader("Authorization", "Bearer " + openAIApiKey);
            req.timeout = 60;
            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                var resp = JsonUtility.FromJson<_WhisperResp>(req.downloadHandler.text);
                onDone?.Invoke(resp != null ? resp.text.Trim() : null);
            }
            else
            {
                onDone?.Invoke(null);
                SetStatus("Whisper 오류: " + req.error);
            }
        }
    }

    // =========================
    // WAV encoder (PCM16)
    // =========================
    private byte[] EncodeWav16(AudioClip clip)
    {
        int ch = clip.channels;
        int hz = clip.frequency;
        float[] data = new float[clip.samples * ch];
        clip.GetData(data, 0);

        using (var ms = new MemoryStream())
        using (var bw = new BinaryWriter(ms))
        {
            int byteCount = data.Length * 2;
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + byteCount);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)ch);
            bw.Write(hz);
            bw.Write(hz * ch * 2);
            bw.Write((short)(ch * 2));
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(byteCount);

            const float clamp = 32767f;
            for (int i = 0; i < data.Length; i++)
            {
                short s = (short)Mathf.Clamp(data[i] * clamp, short.MinValue, short.MaxValue);
                bw.Write(s);
            }
            bw.Flush();
            return ms.ToArray();
        }
    }
}