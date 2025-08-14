using UnityEngine;
using UnityEngine.Video;

[System.Serializable]
public class MemoryEntry
{
    public Texture2D image;     // use this OR video
    public VideoClip video;     // use this OR image
    [TextArea(3, 10)]
    public string description;  // ChatGPT-made or user-written
    public string dateLabel;    // optional, e.g., "2025-08-10"
}