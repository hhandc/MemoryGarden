using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Drop this on a GameObject (e.g., JournalSystem). Assign a world-space panel with buttons & fields.
/// Flow:
/// 1) Call OpenPanel() -> shows panel in front of camera (optional attach).
/// 2) Press Record -> capture mic
/// 3) Press Stop -> stop recording
/// 4) Press Transcribe -> (stub) converts to text (replace with your STT)
/// 5) (User edits text) -> Save -> adds MemoryEntry to Journal UI and refreshes
/// </summary>
public class JournalDictationPanel : MonoBehaviour
{
    [Header("Panel Root (World Space Canvas)")]
    public GameObject panelRoot;                 // The whole panel canvas/panel
    public Transform playerCamera;               // XR Origin -> Main/CenterEye Camera
    public Vector3 localOffset = new Vector3(0f, -0.05f, 0.55f);
    public bool attachToHead = true;

    [Header("UI References")]
    public Button recordButton;
    public Button stopButton;
    public Button transcribeButton;
    public Button saveButton;
    public Button cancelButton;

    public TextMeshProUGUI statusLabel;
    public TextMeshProUGUI timerLabel;
    public TMP_InputField transcriptField;
    public Image micLevelFill;                   // optional VU meter (0..1), can be null

    [Header("Journal Integration")]
    public JournalBookView bookView;             // The existing viewer (to RefreshView)
    public List<MemoryEntry> targetEntries;      // Usually: the same list used by your JournalUI/BookView

    [Header("Recording Settings")]
    public int sampleRate = 16000;               // 16k is fine for STT
    public int maxRecordSeconds = 120;           // safety cap
    public string microphoneDevice = null;       // null = default device

    // internal
    private AudioClip _clip;
    private float _recordStartTime;
    private bool _isRecording;
    private float[] _sampleBuffer = new float[1024];
    private int _lastMicPosition;
    private CanvasGroup _cg;
    private Transform _originalParent;

    void Awake()
    {
        if (panelRoot == null)
        {
            Debug.LogWarning("[JournalDictationPanel] panelRoot is not assigned.");
            enabled = false;
            return;
        }
        _cg = panelRoot.GetComponent<CanvasGroup>();
        if (_cg == null) _cg = panelRoot.AddComponent<CanvasGroup>();
        panelRoot.SetActive(false);

        // Wire buttons
        if (recordButton)     recordButton.onClick.AddListener(BeginRecording);
        if (stopButton)       stopButton.onClick.AddListener(StopRecording);
        if (transcribeButton) transcribeButton.onClick.AddListener(DoTranscription);
        if (saveButton)       saveButton.onClick.AddListener(SaveEntry);
        if (cancelButton)     cancelButton.onClick.AddListener(ClosePanel);

        UpdateUIState(Idle: true);
    }

    void LateUpdate()
    {
        // follow head if open
        if (panelRoot.activeSelf && attachToHead && playerCamera != null)
        {
            panelRoot.transform.position = playerCamera.TransformPoint(localOffset);
            panelRoot.transform.rotation = playerCamera.rotation;
        }

        // mic meter + timer while recording
        if (_isRecording)
        {
            UpdateTimer();

            if (micLevelFill)
            {
                float level = GetApproxMicLevel();
                micLevelFill.fillAmount = Mathf.Lerp(micLevelFill.fillAmount, level, 0.2f);
            }
        }
    }

    // ---------- Public API ----------

    public void OpenPanel()
    {
        if (panelRoot.activeSelf) return;

        if (playerCamera != null)
        {
            _originalParent = panelRoot.transform.parent;
            if (attachToHead)
            {
                panelRoot.transform.SetParent(playerCamera, false);
                panelRoot.transform.localPosition = localOffset;
                panelRoot.transform.localRotation = Quaternion.identity;
            }
            else
            {
                panelRoot.transform.position = playerCamera.TransformPoint(localOffset);
                panelRoot.transform.rotation = playerCamera.rotation;
            }
        }

        panelRoot.SetActive(true);
        _cg.alpha = 1f;
        ResetState();
        SetStatus("새 일기: 음성으로 설명하세요.");
    }

    public void ClosePanel()
    {
        if (!panelRoot.activeSelf) return;

        if (attachToHead && panelRoot.transform.parent == playerCamera && _originalParent != null)
        {
            panelRoot.transform.SetParent(_originalParent, true);
        }

        if (_isRecording) StopRecording();
        panelRoot.SetActive(false);
    }

    // ---------- Recording ----------

    private void BeginRecording()
    {
        if (_isRecording) return;

        try
        {
            // start mic capture
            _clip = Microphone.Start(microphoneDevice, false, maxRecordSeconds, sampleRate);
            _recordStartTime = Time.time;
            _lastMicPosition = 0;
            _isRecording = true;

            UpdateUIState(Recording: true);
            SetStatus("녹음 중… 말해 주세요.");
        }
        catch (Exception e)
        {
            SetStatus("마이크 시작 실패: " + e.Message);
        }
    }

    private void StopRecording()
    {
        if (!_isRecording) return;

        try
        {
            Microphone.End(microphoneDevice);
            _isRecording = false;

            // trim clip to actual recorded length
            float duration = Time.time - _recordStartTime;
            if (duration < 0.2f)
            {
                SetStatus("녹음이 너무 짧습니다. 다시 시도해 주세요.");
                UpdateUIState(Idle: true);
                return;
            }

            _clip = TrimClip(_clip, duration, sampleRate);
            UpdateUIState(Recorded: true);
            SetStatus("녹음 완료. 전사 버튼을 눌러 텍스트로 변환하세요.");
        }
        catch (Exception e)
        {
            SetStatus("녹음 정지 실패: " + e.Message);
            UpdateUIState(Idle: true);
        }
    }

    // ---------- Transcription (STUB) ----------

    private void DoTranscription()
    {
        if (_clip == null)
        {
            SetStatus("녹음된 오디오가 없습니다.");
            return;
        }
        SetStatus("전사 중…");
        StartCoroutine(TranscribeCoroutine());
    }

    /// <summary>
    /// Replace this coroutine with your actual STT (Whisper/Azure/etc).
    /// Currently returns a stubbed transcription after a short delay.
    /// </summary>
    private IEnumerator TranscribeCoroutine()
    {
        // Example: write WAV to memory (if your STT requires a file upload)
        byte[] wav = EncodeWAV(_clip, sampleRate);

        // TODO: Replace with real HTTP upload to your STT provider.
        // yield return StartCoroutine(YourWhisperUploadCoroutine(wav, result => transcriptField.text = result));

        yield return new WaitForSeconds(1.0f); // simulate network/processing
        string fake = "오늘은 손자와 공원에서 산책하며 아이스크림을 먹었던 기억이 떠올랐습니다.";
        transcriptField.text = fake;

        SetStatus("전사 완료. 내용을 확인/수정한 뒤 저장하세요.");
        UpdateUIState(Transcribed: true);
    }

    // ---------- Save ----------

    private void SaveEntry()
    {
        string desc = transcriptField != null ? transcriptField.text : "";
        if (string.IsNullOrWhiteSpace(desc))
        {
            SetStatus("내용이 비어 있습니다. 전사하거나 직접 입력해 주세요.");
            return;
        }

        if (targetEntries == null)
        {
            SetStatus("저장 대상 리스트가 비어 있습니다 (targetEntries 미할당).");
            return;
        }

        // Create a new MemoryEntry with just description (no media for now)
        MemoryEntry e = new MemoryEntry
        {
            image = null,
            video = null,
            description = desc,
            dateLabel = DateTime.Now.ToString("yyyy-MM-dd")
        };
        targetEntries.Add(e);

        // Refresh the viewer (if open)
        if (bookView != null)
            bookView.SetEntries(targetEntries);

        SetStatus("일기가 저장되었습니다.");
        // Optionally: close immediately
        ClosePanel();
    }

    // ---------- Helpers ----------

    private void ResetState()
    {
        _isRecording = false;
        _clip = null;
        _lastMicPosition = 0;
        if (transcriptField) transcriptField.text = "";
        if (timerLabel) timerLabel.text = "00:00";
        if (micLevelFill) micLevelFill.fillAmount = 0f;
        UpdateUIState(Idle: true);
    }

    private void UpdateUIState(bool Idle = false, bool Recording = false, bool Recorded = false, bool Transcribed = false)
    {
        if (recordButton)     recordButton.interactable = Idle || Recorded || Transcribed;
        if (stopButton)       stopButton.interactable = Recording;
        if (transcribeButton) transcribeButton.interactable = Recorded;
        if (saveButton)       saveButton.interactable = Transcribed || (!string.IsNullOrEmpty(transcriptField?.text));
    }

    private void UpdateTimer()
    {
        float elapsed = Time.time - _recordStartTime;
        int m = Mathf.FloorToInt(elapsed / 60f);
        int s = Mathf.FloorToInt(elapsed % 60f);
        if (timerLabel) timerLabel.text = $"{m:00}:{s:00}";
        if (elapsed >= maxRecordSeconds - 0.05f)
        {
            StopRecording();
            SetStatus("최대 녹음 시간에 도달했습니다.");
        }
    }

    private float GetApproxMicLevel()
    {
        if (_clip == null) return 0f;
        int micPos = Microphone.GetPosition(microphoneDevice);
        int diff = micPos - _lastMicPosition;
        if (diff <= 0) diff += _clip.samples;

        _clip.GetData(_sampleBuffer, _lastMicPosition % _clip.samples);
        _lastMicPosition = micPos;

        float sum = 0f;
        for (int i = 0; i < _sampleBuffer.Length; i++)
            sum += _sampleBuffer[i] * _sampleBuffer[i];

        return Mathf.Clamp01(Mathf.Sqrt(sum / _sampleBuffer.Length) * 10f);
    }

    private void SetStatus(string msg)
    {
        if (statusLabel) statusLabel.text = msg;
        // Debug.Log("[JournalDictationPanel] " + msg);
    }

    // Trim clip to actual length
    private AudioClip TrimClip(AudioClip source, float durationSec, int rate)
    {
        int samples = Mathf.Min(source.samples, Mathf.CeilToInt(durationSec * rate));
        float[] data = new float[samples * source.channels];
        source.GetData(data, 0);
        AudioClip trimmed = AudioClip.Create("JournalRecord", samples, source.channels, rate, false);
        trimmed.SetData(data, 0);
        return trimmed;
    }

    // Simple WAV encoder (PCM 16) for STT uploads
    private byte[] EncodeWAV(AudioClip clip, int rate)
    {
        var samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);

        int byteCount = samples.Length * 2; // 16-bit
        // RIFF header
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + byteCount);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        // fmt
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)clip.channels);
        writer.Write(rate);
        writer.Write(rate * clip.channels * 2);
        writer.Write((short)(clip.channels * 2));
        writer.Write((short)16);
        // data
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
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