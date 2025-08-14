using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class JournalUIAttachAnimated : MonoBehaviour
{
    [Header("Book UI (World Space Canvas root)")]
    public GameObject bookCanvas;
    public JournalBookView bookView;

    [Header("Exit / Overlay (optional)")]
    public Button exitButton;                    // Drag your Exit button here
    public Button backdropCloseButton;           // Optional: full-rect transparent button behind pages

    [Header("Headset Anchor")]
    public Transform playerCamera;

    [Tooltip("Base local position (camera space) when OPEN.")]
    public Vector3 openLocalPos = new Vector3(0f, -0.06f, 0.58f);

    [Tooltip("Base local scale (camera space) when OPEN (smaller default).")]
    public Vector3 openLocalScale = new Vector3(0.0012f, 0.0012f, 0.0012f);

    [Tooltip("Local position used as animation START for open, and END for close.")]
    public Vector3 closedLocalPos = new Vector3(0f, -0.06f, 0.95f);

    [Tooltip("Local scale used as animation START for open, and END for close.")]
    public Vector3 closedLocalScale = new Vector3(0.0007f, 0.0007f, 0.0007f);

    [Header("Sizing (fine-tune)")]
    [Range(0.1f, 1.0f)]
    [Tooltip("Multiplies the base open size. 0.35 = compact.")]
    public float coverage = 0.35f;

    [Tooltip("Adds extra meters to Z when OPEN (positive -> smaller on screen).")]
    public float extraDistance = 0.18f;

    [Header("Zoom (reading mode)")]
    public float zoomScaleMultiplier = 1.8f;
    public float zoomDistanceDelta = -0.18f;
    public float zoomDuration = 0.25f;
    public AnimationCurve zoomEase = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Open/Close Animation")]
    public float duration = 0.35f;
    public AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    public bool fade = true;

    [Header("Behavior")]
    public bool attachToCameraWhileOpen = true;

    // internal
    private Transform originalParent;
    private CanvasGroup cg;
    private Coroutine anim;
    private bool isOpen = false;
    private bool isZoomed = false;

    void Awake()
    {
        if (!bookCanvas)
        {
            Debug.LogWarning("[JournalUIAttachAnimated] Book Canvas not assigned.");
            enabled = false;
            return;
        }

        // Make sure the world-space canvas can receive XR clicks
        var ray = bookCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
        if (!ray) bookCanvas.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();

        if (bookCanvas.activeSelf) bookCanvas.SetActive(false);

        cg = bookCanvas.GetComponent<CanvasGroup>();
        if (!cg) cg = bookCanvas.AddComponent<CanvasGroup>();
        cg.alpha = 0f;

        // Wire Exit / Backdrop once here to avoid inspector mis-wiring
        if (exitButton != null)
        {
            exitButton.onClick.RemoveListener(ExitBook);
            exitButton.onClick.AddListener(ExitBook);
        }
        if (backdropCloseButton != null)
        {
            backdropCloseButton.onClick.RemoveAllListeners();
            backdropCloseButton.onClick.AddListener(ExitBook);
        }
    }

    public void ToggleBook()
    {
        if (isOpen) CloseBook();
        else OpenBook();
    }

    public void OpenBook()
    {
        if (!playerCamera || !bookCanvas) return;

        if (attachToCameraWhileOpen)
        {
            originalParent = bookCanvas.transform.parent;
            bookCanvas.transform.SetParent(playerCamera, false);
        }
        else
        {
            bookCanvas.transform.position = playerCamera.TransformPoint(closedLocalPos);
            bookCanvas.transform.rotation = playerCamera.rotation;
        }

        if (!bookCanvas.activeSelf) bookCanvas.SetActive(true);

        bookCanvas.transform.localPosition = closedLocalPos;
        bookCanvas.transform.localRotation = Quaternion.identity;
        bookCanvas.transform.localScale = closedLocalScale;

        isZoomed = false;

        if (bookView) bookView.RefreshView();

        StartAnim(true);
    }

    public void CloseBook()
    {
        if (!bookCanvas || !bookCanvas.activeSelf) return;
        StartAnim(false);
    }

    // Called by Exit button
    public void ExitBook()
    {
        // Cancel any running animation and close cleanly
        if (anim != null) StopCoroutine(anim);
        StartCoroutine(CloseImmediateOrAnimated());
    }

    // For debugging: close without animation
    public void CloseBookImmediate()
    {
        if (!bookCanvas) return;

        isOpen = false;
        if (attachToCameraWhileOpen && bookCanvas.transform.parent == playerCamera && originalParent)
            bookCanvas.transform.SetParent(originalParent, true);

        // snap to closed pose and hide
        bookCanvas.transform.localPosition = closedLocalPos;
        bookCanvas.transform.localScale = closedLocalScale;
        if (cg) cg.alpha = 0f;
        bookCanvas.SetActive(false);
        isZoomed = false;
    }

    private IEnumerator CloseImmediateOrAnimated()
    {
        // Tiny cross-fade/scale out to feel responsive
        float t = 0f;
        float d = Mathf.Min(0.15f, duration * 0.5f);

        Vector3 fromPos = bookCanvas.transform.localPosition;
        Vector3 toPos = closedLocalPos;
        Vector3 fromScale = bookCanvas.transform.localScale;
        Vector3 toScale = closedLocalScale;
        float fromA = cg ? cg.alpha : 1f;
        float toA = 0f;

        isOpen = false;

        while (t < d)
        {
            float u = t / d;
            bookCanvas.transform.localPosition = Vector3.Lerp(fromPos, toPos, u);
            bookCanvas.transform.localScale = Vector3.Lerp(fromScale, toScale, u);
            if (cg) cg.alpha = Mathf.Lerp(fromA, toA, u);
            t += Time.deltaTime;
            yield return null;
        }

        CloseBookImmediate();
    }

    public void SetCompactView() { coverage = 0.35f; extraDistance = 0.18f; if (isOpen && !isZoomed) ApplyInstantOpenPose(); }
    public void SetLargeView()   { coverage = 0.8f;  extraDistance = 0.05f; if (isOpen && !isZoomed) ApplyInstantOpenPose(); }

    public void ToggleZoom()
    {
        if (!isOpen) return;
        if (anim != null) StopCoroutine(anim);
        StartCoroutine(AnimateZoom(!isZoomed));
    }
    public void ZoomIn()  { if (isOpen && !isZoomed) StartCoroutine(AnimateZoom(true)); }
    public void ZoomOut() { if (isOpen &&  isZoomed) StartCoroutine(AnimateZoom(false)); }

    private void StartAnim(bool opening)
    {
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(AnimateOpenClose(opening));
    }

    private IEnumerator AnimateOpenClose(bool opening)
    {
        isOpen = opening;

        Vector3 effPos   = openLocalPos + new Vector3(0f, 0f, Mathf.Max(0f, extraDistance));
        Vector3 effScale = openLocalScale * Mathf.Max(0.05f, coverage);

        Vector3 fromPos   = opening ? closedLocalPos   : effPos;
        Vector3 toPos     = opening ? effPos           : closedLocalPos;
        Vector3 fromScale = opening ? closedLocalScale : effScale;
        Vector3 toScale   = opening ? effScale         : closedLocalScale;

        float fromAlpha = fade ? (opening ? 0f : 1f) : 1f;
        float toAlpha   = fade ? (opening ? 1f : 0f) : 1f;

        float t = 0f;
        while (t < duration)
        {
            float u = ease.Evaluate(t / duration);

            if (!attachToCameraWhileOpen && playerCamera)
            {
                bookCanvas.transform.position = playerCamera.TransformPoint(Vector3.Lerp(fromPos, toPos, u));
                bookCanvas.transform.rotation = playerCamera.rotation;
            }
            else
            {
                bookCanvas.transform.localPosition = Vector3.Lerp(fromPos, toPos, u);
            }

            bookCanvas.transform.localScale = Vector3.Lerp(fromScale, toScale, u);
            if (fade && cg) cg.alpha = Mathf.Lerp(fromAlpha, toAlpha, u);

            t += Time.deltaTime;
            yield return null;
        }

        // snap final
        if (!attachToCameraWhileOpen && playerCamera)
        {
            bookCanvas.transform.position = playerCamera.TransformPoint(toPos);
            bookCanvas.transform.rotation = playerCamera.rotation;
        }
        else
        {
            bookCanvas.transform.localPosition = toPos;
        }
        bookCanvas.transform.localScale = toScale;
        if (fade && cg) cg.alpha = toAlpha;

        if (!opening)
        {
            if (attachToCameraWhileOpen && bookCanvas.transform.parent == playerCamera && originalParent)
                bookCanvas.transform.SetParent(originalParent, true);

            bookCanvas.SetActive(false);
            isZoomed = false;
        }

        anim = null;
    }

    private IEnumerator AnimateZoom(bool zoomingIn)
    {
        isZoomed = zoomingIn;

        Vector3 basePos   = openLocalPos + new Vector3(0f, 0f, Mathf.Max(0f, extraDistance));
        Vector3 baseScale = openLocalScale * Mathf.Max(0.05f, coverage);

        Vector3 zoomPos   = basePos + new Vector3(0f, 0f, zoomDistanceDelta);
        Vector3 zoomScale = baseScale * Mathf.Max(0.1f, zoomScaleMultiplier);

        Vector3 fromPos   = bookCanvas.transform.localPosition;
        Vector3 toPos     = zoomingIn ? zoomPos   : basePos;
        Vector3 fromScale = bookCanvas.transform.localScale;
        Vector3 toScale   = zoomingIn ? zoomScale : baseScale;

        float t = 0f;
        while (t < zoomDuration)
        {
            float u = zoomEase.Evaluate(t / zoomDuration);
            bookCanvas.transform.localPosition = Vector3.Lerp(fromPos, toPos, u);
            bookCanvas.transform.localScale    = Vector3.Lerp(fromScale, toScale, u);
            t += Time.deltaTime;
            yield return null;
        }

        bookCanvas.transform.localPosition = toPos;
        bookCanvas.transform.localScale    = toScale;
    }

    private void ApplyInstantOpenPose()
    {
        Vector3 effPos   = openLocalPos + new Vector3(0f, 0f, Mathf.Max(0f, extraDistance));
        Vector3 effScale = openLocalScale * Mathf.Max(0.05f, coverage);
        bookCanvas.transform.localPosition = effPos;
        bookCanvas.transform.localScale    = effScale;
    }
}