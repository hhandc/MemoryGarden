using UnityEngine;

public class JournalUIAttach : MonoBehaviour
{
    [Header("Book UI")]
    public GameObject bookCanvas;      // World-space canvas root
    public JournalBookView bookView;   // Your viewer script (has RefreshView())

    [Header("Attach to Head")]
    public Transform playerCamera;     // XR Origin -> Camera (CenterEye)
    [Tooltip("Local offset from the camera: x=left/right, y=up/down, z=forward")]
    public Vector3 localOffset = new Vector3(-0.15f, -0.08f, 0.7f);
    public Vector3 localEuler = Vector3.zero;

    [Header("Behavior")]
    public bool attachOnOpen = true;   // Parent to the camera when opening
    public bool lockToHeadset = true;  // If not parented, still follow each frame

    // internal
    private Transform originalParent;
    private bool isOpen;

    void Start()
    {
        if (bookCanvas) bookCanvas.SetActive(false);
    }

    void LateUpdate()
    {
        if (!isOpen || playerCamera == null || bookCanvas == null) return;

        // If parented: keep local pose
        if (bookCanvas.transform.parent == playerCamera)
        {
            bookCanvas.transform.localPosition = localOffset;
            bookCanvas.transform.localRotation = Quaternion.Euler(localEuler);
        }
        else if (lockToHeadset)
        {
            // World-space follow
            var t = bookCanvas.transform;
            t.position = playerCamera.TransformPoint(localOffset);
            t.rotation = playerCamera.rotation * Quaternion.Euler(localEuler);
        }
    }

    public void OpenBook()
    {
        if (bookCanvas == null || playerCamera == null) return;

        if (attachOnOpen)
        {
            originalParent = bookCanvas.transform.parent;
            bookCanvas.transform.SetParent(playerCamera, worldPositionStays: false);
            bookCanvas.transform.localPosition = localOffset;
            bookCanvas.transform.localRotation = Quaternion.Euler(localEuler);
        }
        else
        {
            // Place once in front without parenting
            var t = bookCanvas.transform;
            t.position = playerCamera.TransformPoint(localOffset);
            t.rotation = playerCamera.rotation * Quaternion.Euler(localEuler);
        }

        // Show + refresh
        bookCanvas.SetActive(true);
        isOpen = true;

        if (bookView != null)
            bookView.RefreshView(); // ✅ safe public refresh
    }

    public void CloseBook()
    {
        if (bookCanvas == null) return;

        // Detach if needed
        if (bookCanvas.transform.parent == playerCamera && originalParent != null)
            bookCanvas.transform.SetParent(originalParent, worldPositionStays: true);

        bookCanvas.SetActive(false);
        isOpen = false;
    }

    public void ToggleBook()
    {
        if (!bookCanvas) return;
        if (bookCanvas.activeSelf) CloseBook();
        else OpenBook();
    }

    // Optional: call this to re-center while open (e.g., from a button)
    public void Recenter()
    {
        if (!isOpen || playerCamera == null || bookCanvas == null) return;

        if (bookCanvas.transform.parent == playerCamera)
        {
            bookCanvas.transform.localPosition = localOffset;
            bookCanvas.transform.localRotation = Quaternion.Euler(localEuler);
        }
        else
        {
            var t = bookCanvas.transform;
            t.position = playerCamera.TransformPoint(localOffset);
            t.rotation = playerCamera.rotation * Quaternion.Euler(localEuler);
        }
    }
}