using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using TMPro;

public class NPCJournalWriterUnderNPC : MonoBehaviour
{
    [Header("UI on NPC (World Space Canvas)")]
    public Canvas worldCanvas;                 // child canvas on the NPC
    public Button startButton;                 // "일기 쓰기"
    public Button stopButton;                  // "정지"
    public TextMeshProUGUI npcText;            // prompt / status
    public TextMeshProUGUI userLastText;       // optional: last transcript text

    [Header("Journal")]
    public JournalBookView journalBook;        // Assign your JournalBookView (book UI)

    [Header("Prompt (Korean)")]
    [TextArea] public string promptText =
        "저한테 오늘의 일기를 얘기해주시면, 제가 대신 적어드릴게요!";

    [Header("OpenAI (DEV only)")]
    public string openAIApiKey = "";           // leave empty to avoid real network calls in dev
    public string whisperModel = "whisper-1";
    public string forceLanguage = "ko";

    [Header("Recording")]
    public int sampleRate = 16000;
    [Range(2,120)] public int maxSeconds = 30;
    public bool useStubIfMicUnavailable = true; // fallback so the flow still works without mic

    // internal
    private bool isRecording = false;
    private float recordStartTime;
    private string micDevice = null;
    private AudioClip workingClip;

    // DTO (nested to avoid duplicate-type errors)
    [Serializable] private class _WhisperResp { public string text; }

    void Awake()
    {
        // Ensure UI clickability in XR
        if (worldCanvas)
        {
            if (!worldCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>())
                worldCanvas.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            if (!worldCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>())
                worldCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        }

        if (startButton) startButton.onClick.AddListener(OnStartClicked);
        if (stopButton)  stopButton.onClick.AddListener(OnStopClicked);

        // Default UI state
        ShowStartHideStop();
        SetStatus("가까이 오셔서 ‘일기 쓰기’를 눌러주세요.");
    }

    void Update()
    {
        if (isRecording && (Time.time - recordStartTime) > maxSeconds)
        {
            OnStopClicked();
        }
    }

    // -------- UI handlers --------
    private void OnStartClicked()
    {
        StartCoroutine(StartDiaryTalkRoutine());
    }

    private void OnStopClicked()
    {
        if (!isRecording)
        {
            // Nothing to stop; reset UI safely
            ShowStartHideStop();
            SetStatus("이미 정지되었습니다.");
            return;
        }

        var clip = EndRecordingAndTrim();
        if (clip == null)
        {
            SetStatus("녹음이 너무 짧습니다. 다시 시도해 주세요.");
            ShowStartHideStop();
            return;
        }

        StartCoroutine(TranscribeAndAppend(clip));
    }

    // -------- Flow --------
    private IEnumerator StartDiaryTalkRoutine()
    {
        // 0) Prompt
        SetStatus(promptText);

        // 1) Check microphone availability
        var devices = Microphone.devices;
        if (devices == null || devices.Length == 0)
        {
            if (useStubIfMicUnavailable)
            {
                SetStatus("마이크를 찾을 수 없습니다. (테스트용 가짜 일기를 저장합니다.)");
                yield return new WaitForSeconds(0.3f);
                yield return StartCoroutine(StubAppendAndFinish());
            }
            else
            {
                SetStatus("마이크가 없습니다. 기기 권한을 확인해 주세요.");
            }
            yield break;
        }

        // 2) Begin recording
        if (!BeginRecording())
        {
            if (useStubIfMicUnavailable)
            {
                SetStatus("마이크 시작 실패. (테스트용 가짜 일기를 저장합니다.)");
                yield return new WaitForSeconds(0.3f);
                yield return StartCoroutine(StubAppendAndFinish());
            }
            else
            {
                SetStatus("마이크 시작 실패: 권한/설정을 확인하세요.");
            }
            yield break;
        }

        // 3) Only after mic is actually running → swap buttons
        ShowStopHideStart();
        SetStatus("녹음 중… 끝나면 ‘정지’를 눌러주세요.");
    }

    private IEnumerator StubAppendAndFinish()
    {
        // saves a fake entry so you can verify the journal pipeline
        string transcript = "오늘 햇살이 좋아 산책을 했고, 마음이 한결 가벼워졌어요.";
        if (journalBook) journalBook.AddEntryText(transcript);
        SetStatus("일기에 기록해 두었어요. 📖 ‘일기’ 버튼으로 확인하실 수 있어요.");
        ShowStartHideStop();
        yield break;
    }

    // -------- Recording --------
    private bool BeginRecording()
    {
        try
        {
            // On Android/Quest, this will trigger the OS mic prompt the first time.
            workingClip = Microphone.Start(micDevice, false, maxSeconds, sampleRate);

            // Wait a tiny moment and check position to confirm it actually started.
            recordStartTime = Time.time;
            isRecording = true;

            // Confirm recording actually advances
            StartCoroutine(ConfirmMicStarted());
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[NPCJournalWriterUnderNPC] Microphone.Start failed: " + e.Message);
            isRecording = false;
            return false;
        }
    }

    private IEnumerator ConfirmMicStarted()
    {
        // Give the device ~200ms to start and produce samples
        float start = Time.time;
        int lastPos = 0;
        while (Time.time - start < 0.5f)
        {
            int pos = Microphone.GetPosition(micDevice);
            if (pos > 0 && pos != lastPos)
                yield break; // started OK
            lastPos = pos;
            yield return null;
        }

        // If we get here, the mic didn’t start properly
        Debug.LogWarning("[NPCJournalWriterUnderNPC] Mic position did not advance; stopping.");
        try { Microphone.End(micDevice); } catch {}
        isRecording = false;
        SetStatus("마이크 연결에 문제가 있습니다. 권한을 확인하거나 다시 시도해 주세요.");
        ShowStartHideStop();
    }

    private AudioClip EndRecordingAndTrim()
    {
        if (!isRecording) return null;

        float duration = Time.time - recordStartTime;
        isRecording = false;
        try { Microphone.End(micDevice); } catch {}

        if (workingClip == null || duration < 0.35f)
            return null;

        int samples = Mathf.CeilToInt(duration * sampleRate);
        samples = Mathf.Min(samples, workingClip.samples);

        float[] data = new float[samples * workingClip.channels];
        workingClip.GetData(data, 0);

        var trimmed = AudioClip.Create("NPCDiaryTurn", samples, workingClip.channels, sampleRate, false);
        trimmed.SetData(data, 0);
        return trimmed;
    }

    // -------- Transcribe + Journal append --------
    private IEnumerator TranscribeAndAppend(AudioClip clip)
    {
        SetStatus("전사 중…");

        string transcript = null;

        if (string.IsNullOrEmpty(openAIApiKey))
        {
            // Dev stub if you don't want to call network yet
            yield return new WaitForSeconds(0.5f);
            transcript = "오늘 손자와 함께 정원에서 꽃을 보며 이야기했어요. 참 즐거웠습니다.";
        }
        else
        {
            byte[] wav = EncodeWav16(clip);
            yield return StartCoroutine(CallWhisper(wav, t => transcript = t));
        }

        if (string.IsNullOrWhiteSpace(transcript))
        {
            SetStatus("전사 실패. 다시 시도해 주세요.");
            ShowStartHideStop();
            yield break;
        }

        if (userLastText) userLastText.text = "👤 당신: " + transcript;

        if (journalBook) journalBook.AddEntryText(transcript);

        SetStatus("일기에 기록해 두었어요. 📖 ‘일기’ 버튼으로 확인하실 수 있어요.");
        ShowStartHideStop();
    }

    // -------- Whisper API --------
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
                onDone?.Invoke(resp != null ? resp.text?.Trim() : null);
            }
            else
            {
                onDone?.Invoke(null);
                SetStatus("Whisper 오류: " + req.error);
            }
        }
    }

    // -------- Helpers --------
    private void ShowStartHideStop()
    {
        if (startButton) startButton.gameObject.SetActive(true);
        if (stopButton)  stopButton.gameObject.SetActive(false);
    }
    private void ShowStopHideStart()
    {
        if (startButton) startButton.gameObject.SetActive(false);
        if (stopButton)  stopButton.gameObject.SetActive(true);
    }
    private void SetStatus(string msg)
    {
        if (npcText) npcText.text = msg;
        // Debug.Log("[NPCJournal] " + msg);
    }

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
