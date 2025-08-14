using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class ToggleCanvasOnNPC : MonoBehaviour
{
    [Tooltip("World-space Canvas containing your buttons (일기, 물어보기, etc.).")]
    public GameObject optionsCanvas;

    // Optional: keep the canvas facing the camera (set this if you have a FaceCamera script)
    public bool faceCameraOnShow = true;
    public Transform playerCamera;
    public float faceYOffset = 0f;

    // Debounce so select/activate don’t double-fire
    [SerializeField] private float toggleCooldown = 0.15f;
    private float _lastToggleTime;

    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable _interactable;
    private bool _isVisible = false;

    void Awake()
    {
        _interactable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>();
        if (optionsCanvas != null) optionsCanvas.SetActive(false);
    }

    void OnEnable()
    {
        // Works for ray/direct (activate press)
        _interactable.activated.AddListener(OnActivated);

        // Works nicely for poke (select when you touch); also fine for ray/direct
        _interactable.selectEntered.AddListener(OnSelectEntered);
    }

    void OnDisable()
    {
        _interactable.activated.RemoveListener(OnActivated);
        _interactable.selectEntered.RemoveListener(OnSelectEntered);
    }

    private void OnActivated(ActivateEventArgs args) => TryToggle();
    private void OnSelectEntered(SelectEnterEventArgs args) => TryToggle();

    private void TryToggle()
    {
        if (Time.time - _lastToggleTime < toggleCooldown) return;
        _lastToggleTime = Time.time;

        _isVisible = !_isVisible;

        if (optionsCanvas != null)
        {
            // If the canvas is not a child and you want it near the NPC, position it here
            if (_isVisible && faceCameraOnShow && playerCamera != null)
            {
                // keep current position unless you want to re-place it:
                Vector3 look = playerCamera.position;
                look.y = optionsCanvas.transform.position.y + faceYOffset;
                optionsCanvas.transform.LookAt(look);
                optionsCanvas.transform.Rotate(0f, 180f, 0f); // face the user
            }

            optionsCanvas.SetActive(_isVisible);
        }
    }
}