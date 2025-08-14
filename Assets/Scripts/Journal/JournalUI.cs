using System.Collections.Generic;
using UnityEngine;

public class JournalUI : MonoBehaviour
{
    [Tooltip("The world-space canvas / panel that looks like a book.")]
    public GameObject bookCanvas;          // entire book panel
    public JournalBookView bookView;       // link the component above

    [Header("Placement")]
    public Transform playerCamera;
    public float distance = 0.8f;
    public float heightOffset = -0.1f;     // slightly below eye
    public bool faceCamera = true;

    // A simple in-memory list. Replace with your saved data/persistence later.
    public List<MemoryEntry> runtimeEntries = new List<MemoryEntry>();

    void Start()
    {
        if (bookCanvas) bookCanvas.SetActive(false);
    }

    public void OpenBook()
    {
        if (!bookCanvas) return;

        // position in front of the camera
        if (playerCamera)
        {
            Vector3 pos = playerCamera.position + playerCamera.forward * distance;
            pos.y += heightOffset;
            bookCanvas.transform.position = pos;

            if (faceCamera)
            {
                Vector3 look = playerCamera.position;
                look.y = bookCanvas.transform.position.y;
                bookCanvas.transform.LookAt(look);
                bookCanvas.transform.Rotate(0f, 180f, 0f); // face toward camera
            }
        }

        // feed entries to the viewer
        if (bookView)
            bookView.SetEntries(runtimeEntries);

        bookCanvas.SetActive(true);
    }

    public void CloseBook()
    {
        if (bookCanvas) bookCanvas.SetActive(false);
    }

    public void ToggleBook()
    {
        if (!bookCanvas) return;
        if (bookCanvas.activeSelf) CloseBook();
        else OpenBook();
    }
}