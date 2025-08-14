using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class XR_NPCInteraction : MonoBehaviour
{
    public GameObject NPCOptionCanvas;  // Assign the world-space canvas here

    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable interactable;

    void Awake()
    {
        interactable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable>();
        if (NPCOptionCanvas != null)
            NPCOptionCanvas.SetActive(false); // hide by default
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(OnSelected);
        interactable.selectExited.AddListener(OnDeselected);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(OnSelected);
        interactable.selectExited.RemoveListener(OnDeselected);
    }

    private void OnSelected(SelectEnterEventArgs args)
    {
        if (NPCOptionCanvas != null)
            NPCOptionCanvas.SetActive(true);
    }

    private void OnDeselected(SelectExitEventArgs args)
    {
        if (NPCOptionCanvas != null)
            NPCOptionCanvas.SetActive(false);
    }
}