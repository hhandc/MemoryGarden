using UnityEngine;
using System.Collections.Generic; // Needed for List<MemoryEntry>
using TMPro;  // ← Required for TextMeshProUGUI
using UnityEngine.Video;
using UnityEngine.UI;

public class MemoryBookViewer : MonoBehaviour
{
    public RawImage leftPageImage;
    public VideoPlayer leftPageVideo;
    public TextMeshProUGUI rightPageText;

    public List<MemoryEntry> memoryEntries;
    private int currentIndex = 0;

    public void ShowPage(int index)
    {
        if (index < 0 || index >= memoryEntries.Count) return;

        var entry = memoryEntries[index];

        if (entry.image != null)
        {
            leftPageImage.texture = entry.image;
            leftPageImage.gameObject.SetActive(true);
            leftPageVideo.gameObject.SetActive(false);
        }
        else if (entry.video != null)
        {
            leftPageVideo.clip = entry.video;
            leftPageVideo.gameObject.SetActive(true);
            leftPageImage.gameObject.SetActive(false);
        }

        rightPageText.text = entry.description;
    }

    public void NextPage() => ShowPage(++currentIndex);
    public void PrevPage() => ShowPage(--currentIndex);
}