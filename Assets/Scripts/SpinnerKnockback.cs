using System.Collections.Generic;
using UnityEngine;

// Put this on the RotatingArm. Launches the player and enemies up and back at the same speed when they touch it.
// For enemies, their own chase force then carries them over the arm instead of pinning them against it.
[RequireComponent(typeof(Collider))]
public class SpinnerKnockback : MonoBehaviour
{
    [Header("Knockback (player and enemies)")]
    [Tooltip("Speed away from the arm. Keep this below 5, or enemies land before they can clear the arm.")]
    [SerializeField] private float knockbackSpeed = 3f;

    [Tooltip("Upward speed. Needs to be about 5.5 or more for enemies to clear the arm.")]
    [SerializeField] private float upwardSpeed = 6f;

    [Tooltip("Seconds before the same character can be knocked again.")]
    [SerializeField] private float hitCooldown = 0.5f;

    [Tooltip("Seconds the player loses movement control so the knockback carries. Matches the enemy hit stun.")]
    [SerializeField] private float playerStunTime = 0.35f;

    private Collider armCollider;
    private readonly Dictionary<Rigidbody, float> nextHitTimes = new Dictionary<Rigidbody, float>();

    private void Awake()
    {
        armCollider = GetComponent<Collider>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        TryKnockback(collision);
    }

    // Stay catches anyone still pressed against the arm after the cooldown
    private void OnCollisionStay(Collision collision)
    {
        TryKnockback(collision);
    }

    private void TryKnockback(Collision collision)
    {
        Rigidbody targetRb = collision.rigidbody;
        if (targetRb == null) return;

        KnockoutPlayerMovement player = targetRb.GetComponent<KnockoutPlayerMovement>();
        if (player == null && targetRb.GetComponent<Opponent>() == null) return; // player and enemies only

        if (nextHitTimes.TryGetValue(targetRb, out float nextHitTime) && Time.time < nextHitTime) return;

        // Passing over the top, so let them go
        if (Mathf.Abs(collision.GetContact(0).normal.y) > 0.7f) return;

        // Push straight away from the nearest point on the arm (also works at the tips)
        Vector3 center = targetRb.worldCenterOfMass;
        Vector3 away = center - armCollider.ClosestPoint(center);
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) return;
        away.Normalize();

        // Set the velocity directly so every hit launches at the same speed, whatever they were doing
        Vector3 launchVelocity = away * knockbackSpeed + Vector3.up * upwardSpeed;
        if (player != null)
        {
            // Goes through ReceiveKnockback so the player's movement code doesn't cancel the push
            targetRb.linearVelocity = Vector3.zero;
            player.ReceiveKnockback(launchVelocity * targetRb.mass, playerStunTime);
        }
        else
        {
            targetRb.linearVelocity = launchVelocity;
        }

        nextHitTimes[targetRb] = Time.time + hitCooldown;
    }
}