using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

public class JournalBookView : MonoBehaviour
{
    
    [Header("Left page (media)")]
    public RawImage leftImage;
    public VideoPlayer leftVideoPlayer;
    public GameObject videoSurface;

    [Header("Right page (text)")]
    public TextMeshProUGUI rightText;
    public TextMeshProUGUI metaText;

    [Header("Paging")]
    public Button nextButton;
    public Button prevButton;

    [Header("Entries")]
    public List<MemoryEntry> entries = new List<MemoryEntry>();

    private int index = 0;

    public void AddEntryText(string text, string dateLabel = null)
    {
        if (entries == null) entries = new System.Collections.Generic.List<MemoryEntry>();
        entries.Add(new MemoryEntry {
            image = null,
            video = null,
            description = string.IsNullOrEmpty(text) ? "(내용 없음)" : text,
            dateLabel = string.IsNullOrEmpty(dateLabel) ? System.DateTime.Now.ToString("yyyy-MM-dd") : dateLabel
        });

        // Make sure index is last page and redraw
        // (If you keep a current index, ensure it's clamped or set to last)
        // Example:
        // index = entries.Count - 1;
        RefreshView();
    }
    
    void Awake()
    {
        if (nextButton) nextButton.onClick.AddListener(Next);
        if (prevButton) prevButton.onClick.AddListener(Prev);
    }

    void OnEnable()
    {
        RefreshView();
    }

    public void RefreshView()
    {
        if (entries.Count > 0)
        {
            index = Mathf.Clamp(index, 0, entries.Count - 1);
            Show(index);
        }
        else
        {
            ClearPages();
        }
    }

    public void SetEntries(List<MemoryEntry> list)
    {
        entries = list ?? new List<MemoryEntry>();
        index = 0;
        RefreshView();
    }

    public void Next()
    {
        if (entries.Count == 0) return;
        index = (index + 1) % entries.Count;
        Show(index);
    }

    public void Prev()
    {
        if (entries.Count == 0) return;
        index = (index - 1 + entries.Count) % entries.Count;
        Show(index);
    }

    void Show(int i)
    {
        if (entries == null || entries.Count == 0) { ClearPages(); return; }

        var e = entries[i];

        bool hasImage = e.image != null;
        bool hasVideo = e.video != null;

        if (hasVideo)
        {
            if (videoSurface) videoSurface.SetActive(true);
            if (leftImage) leftImage.gameObject.SetActive(false);

            if (leftVideoPlayer)
            {
                leftVideoPlayer.clip = e.video;
                leftVideoPlayer.isLooping = true;
                leftVideoPlayer.Play();
            }
        }
        else
        {
            if (leftImage)
            {
                leftImage.texture = e.image;
                leftImage.gameObject.SetActive(true);
            }
            if (videoSurface) videoSurface.SetActive(false);
            if (leftVideoPlayer) leftVideoPlayer.Stop();
        }

        if (rightText)
            rightText.text = string.IsNullOrEmpty(e.description) ? "(설명이 없습니다)" : e.description;

        if (metaText)
            metaText.text = string.IsNullOrEmpty(e.dateLabel) ? $"({i+1}/{entries.Count})" : $"{e.dateLabel}  •  ({i+1}/{entries.Count})";
    }

    void ClearPages()
    {
        if (leftImage)
        {
            leftImage.texture = null;
            leftImage.gameObject.SetActive(true);
        }
        if (videoSurface) videoSurface.SetActive(false);
        if (leftVideoPlayer) leftVideoPlayer.Stop();

        if (rightText) rightText.text = "(아직 일기가 없습니다)";
        if (metaText) metaText.text = "";
    }
    
}