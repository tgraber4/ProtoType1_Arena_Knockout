using UnityEngine;
using UnityEngine.InputSystem;

// Roblox-style third person camera: follows the player, hold right click to orbit, scroll to zoom.
// Put this on the Main Camera.
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;                 // auto-finds the player if left empty
    [SerializeField] private float pivotHeight = 1.5f;         // look point above the player's origin (roughly head height)

    [Header("Orbit")]
    [SerializeField] private float mouseSensitivity = 0.2f;    // degrees per pixel of mouse movement
    [SerializeField] private float minPitch = -30f;            // how far you can look up from below
    [SerializeField] private float maxPitch = 75f;             // how far you can look down from above
    [SerializeField] private float startPitch = 20f;

    [Header("Zoom")]
    [SerializeField] private float distance = 8f;
    [SerializeField] private float minDistance = 2f;
    [SerializeField] private float maxDistance = 15f;
    [SerializeField] private float zoomStep = 1.5f;            // distance change per scroll notch
    [SerializeField] private float zoomSmoothing = 10f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionLayers = ~0;   // walls/floors the camera shouldn't pass through
    [SerializeField] private float collisionRadius = 0.25f;

    private float yaw;
    private float pitch;
    private float currentDistance;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private void Start()
    {
        //Find the player automatically if not assigned
        if (target == null)
        {
            KnockoutPlayerMovement player = FindFirstObjectByType<KnockoutPlayerMovement>();
            if (player != null) target = player.transform;
        }

        //Start behind the player, at the camera's current facing
        yaw = transform.eulerAngles.y;
        pitch = startPitch;
        currentDistance = distance;
    }

    // LateUpdate so the camera moves after the player (and after Rigidbody interpolation)
    private void LateUpdate()
    {
        if (target == null) return;

        HandleInput();

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * pivotHeight;

        //Ease zoom toward the scroll distance, but snap in instantly if a wall is in the way
        currentDistance = Mathf.Lerp(currentDistance, distance, 1f - Mathf.Exp(-zoomSmoothing * Time.unscaledDeltaTime));
        float allowed = GetUnblockedDistance(pivot, rotation * Vector3.back, currentDistance);
        if (allowed < currentDistance)
            currentDistance = allowed;

        transform.position = pivot + rotation * Vector3.back * currentDistance;
        transform.rotation = rotation;
    }

    private void HandleInput()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        //Right click held: hide/lock the cursor and orbit with mouse movement
        if (mouse.rightButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else if (mouse.rightButton.wasReleasedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * mouseSensitivity;
            pitch -= delta.y * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        //Scroll wheel zoom; uses only the direction since scroll values differ between platforms
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
            distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * zoomStep, minDistance, maxDistance);
    }

    // Sphere cast from the pivot toward the camera; returns how far back the camera can go without clipping
    private float GetUnblockedDistance(Vector3 pivot, Vector3 direction, float maxDist)
    {
        int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, direction, hits, maxDist,
                                               collisionLayers, QueryTriggerInteraction.Ignore);

        float closest = maxDist;
        for (int i = 0; i < count; i++)
        {
            //Ignore the player's own colliders
            if (hits[i].transform.root == target.root)
                continue;

            //distance 0 means the cast started inside something; skip it rather than snapping to the pivot
            if (hits[i].distance > 0f && hits[i].distance < closest)
                closest = hits[i].distance;
        }

        return Mathf.Max(closest, 0.5f); // never fully inside the player's head
    }
}