using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Combat
{
    /// <summary>
    /// Short-range sword. Uses an OverlapSphere around a forward attack origin
    /// to find enemies. A per-swing HashSet guarantees a single target cannot
    /// be damaged more than once from one swing, even if it has several
    /// colliders.
    /// </summary>
    public class MeleeWeapon : WeaponBase
    {
        [Header("Melee Settings")]
        [SerializeField] private Transform attackOrigin;
        [SerializeField] private float attackRange = 2f;
        [SerializeField] private Transform swordModel;

        [Header("Swing Feedback")]
        [SerializeField] private float swingDuration = 0.12f;
        [SerializeField] private float swingAngle = 120f;
        [SerializeField] private bool proceduralSwing = true;

        private bool _swinging;

        protected override void PerformAttack(PlayerTelemetry telemetry)
        {
            telemetry?.RecordMeleeAttack();

            Vector3 centre = attackOrigin != null ? attackOrigin.position : transform.position;
            Vector3 playerPosition = transform.root.position;

            Collider[] hits = Physics.OverlapSphere(centre, attackRange, hitMask, QueryTriggerInteraction.Ignore);

            // Prevent multiple damage registrations against the same target
            // during a single swing.
            HashSet<IDamageable> alreadyHit = new HashSet<IDamageable>();

            foreach (Collider col in hits)
            {
                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive) continue;
                if (!alreadyHit.Add(damageable)) continue;

                float distance = Vector3.Distance(playerPosition, damageable.Transform.position);
                Vector3 contact = col.ClosestPoint(centre);
                Vector3 normal = (contact - centre).sqrMagnitude > 0.0001f
                    ? (contact - centre).normalized
                    : Vector3.up;

                telemetry?.RecordMeleeHit(distance);
                damageable.TakeDamage(damage, contact, normal, gameObject);
                ReportImpact(contact);
            }

            if (proceduralSwing && swordModel != null && !_swinging)
            {
                StartCoroutine(SwingFeedback());
            }
        }

        /// <summary>Simple local-space swing animation for visual feedback.</summary>
        private IEnumerator SwingFeedback()
        {
            _swinging = true;
            Quaternion rest = swordModel.localRotation;
            Quaternion mid = rest * Quaternion.Euler(0f, 0f, -swingAngle);

            float t = 0f;
            while (t < swingDuration)
            {
                t += Time.deltaTime;
                swordModel.localRotation = Quaternion.Slerp(rest, mid, Mathf.Clamp01(t / swingDuration));
                yield return null;
            }

            t = 0f;
            while (t < swingDuration)
            {
                t += Time.deltaTime;
                swordModel.localRotation = Quaternion.Slerp(mid, rest, Mathf.Clamp01(t / swingDuration));
                yield return null;
            }

            swordModel.localRotation = rest;
            _swinging = false;
        }
    }
}
