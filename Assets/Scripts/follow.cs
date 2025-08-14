using UnityEngine;

public class FaceCamera : MonoBehaviour
{
    public Transform cameraTransform;  // Usually the VR camera

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        // Look at the camera (only Y-axis if preferred)
        Vector3 lookPos = cameraTransform.position;
        lookPos.y = transform.position.y; // Only rotate on Y
        transform.LookAt(lookPos);
    }
}