using AdaptiveArena.Player;
using UnityEngine;

namespace AdaptiveArena.Enemies
{
    /// <summary>One reusable, visible, non-homing projectile per caster.</summary>
    public sealed class DemonBolt : MonoBehaviour
    {
        [SerializeField] private LayerMask hitMask;
        [SerializeField, Min(1)] private float speed = 9f;
        private Vector3 position, direction;
        private float remaining, damage;
        private EnemyHealth owner;

        public void Launch(EnemyHealth source, Vector3 origin, Vector3 target, float amount)
        {
            owner = source;
            damage = amount;
            position = origin;
            direction = (target - origin).normalized;
            remaining = 16f;
            transform.position = position;
            gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (!owner || !owner.IsAlive)
            {
                gameObject.SetActive(false);
                return;
            }
            float travel = Mathf.Min(remaining, speed * Time.deltaTime);
            if (Physics.SphereCast(position, .13f, direction, out RaycastHit hit, travel, hitMask,
                QueryTriggerInteraction.Ignore))
            {
                gameObject.SetActive(false);
                var player = hit.collider.GetComponentInParent<PlayerHealth>();
                if (player) player.TakeDamage(damage, hit.point, hit.normal, owner.gameObject);
                return;
            }
            position += direction * travel;
            transform.position = position;
            remaining -= travel;
            if (remaining <= 0) gameObject.SetActive(false);
        }
    }
}
