using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class XR_NPC_PokeToggle : MonoBehaviour
{
    [Tooltip("Canvas containing '일기' and '물어보기' buttons.")]
    public GameObject optionsCanvas;

    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable interactable;
    private bool isVisible = false;

    void Awake()
    {
        interactable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>();

        if (optionsCanvas != null)
            optionsCanvas.SetActive(false);  // Hide by default
    }

    void OnEnable()
    {
        interactable.activated.AddListener(OnPoked);
    }

    void OnDisable()
    {
        interactable.activated.RemoveListener(OnPoked);
    }

    private void OnPoked(ActivateEventArgs args)
    {
        isVisible = !isVisible;
        if (optionsCanvas != null)
            optionsCanvas.SetActive(isVisible);
    }
}
