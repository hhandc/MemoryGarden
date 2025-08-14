using UnityEngine;

public class AlwaysVisibleGuide : MonoBehaviour
{
    public Transform playerCamera;
    public float followDistance = 0.8f;    // Distance from user
    public float heightOffset = -0.2f;     // Slightly below eye level
    public float smoothSpeed = 15.0f;
    public float snapThreshold = 4.0f;

    void Update()
    {
        Vector3 forward = playerCamera.forward;
        Vector3 left = -playerCamera.right;

        // Blend mostly forward with slight left
        Vector3 targetDirection = (forward * 0.9f + left * 0.3f).normalized;

        Vector3 targetPosition = playerCamera.position + targetDirection * followDistance;
        targetPosition.y += heightOffset;

        float distance = Vector3.Distance(transform.position, targetPosition);

        if (distance > snapThreshold)
        {
            transform.position = targetPosition;
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * smoothSpeed);
        }

        // Rotate to face the player
        Vector3 directionToPlayer = playerCamera.position - transform.position;
        directionToPlayer.y = 0;
        Quaternion lookRotation = Quaternion.LookRotation(directionToPlayer);
        transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * smoothSpeed);
    }
}