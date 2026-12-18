using System.Collections;
using UnityEngine;
using AdaptiveArena.Data;

namespace AdaptiveArena.Combat
{
    /// <summary>
    /// Hitscan gun. Fires a ray from the aim camera centre, damages the first
    /// <see cref="IDamageable"/> it hits, and records shot/hit telemetry.
    /// The <see cref="hitMask"/> should include Enemy and Environment so that
    /// walls correctly block shots while the player's own layer is ignored.
    /// </summary>
    public class RangedWeapon : WeaponBase
    {
        [Header("Ranged Settings")]
        [SerializeField] private Transform aimCamera;
        [SerializeField] private Transform muzzle;
        [SerializeField] private float range = 100f;

        [Header("Firing Feedback")]
        [SerializeField] private float tracerDuration = 0.05f;
        [SerializeField] private float tracerWidth = 0.03f;
        [SerializeField] private Color tracerColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip fireClip;

        private LineRenderer _tracer;

        private void Awake()
        {
            CreateTracer();
        }

        private void CreateTracer()
        {
            _tracer = GetComponent<LineRenderer>();
            if (_tracer == null)
            {
                _tracer = gameObject.AddComponent<LineRenderer>();
            }

            _tracer.useWorldSpace = true;
            _tracer.positionCount = 2;
            _tracer.startWidth = tracerWidth;
            _tracer.endWidth = tracerWidth;
            _tracer.enabled = false;

            // Unlit colour so the tracer is readable in the dark arena.
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                _tracer.material = new Material(spriteShader);
                _tracer.startColor = tracerColor;
                _tracer.endColor = tracerColor;
            }
        }

        protected override void PerformAttack(PlayerTelemetry telemetry)
        {
            telemetry?.RecordRangedShot();

            Transform aim = aimCamera;
            if (aim == null && Camera.main != null)
            {
                aim = Camera.main.transform;
            }

            Vector3 origin = aim != null ? aim.position : (muzzle != null ? muzzle.position : transform.position);
            Vector3 direction = aim != null ? aim.forward : transform.forward;
            Vector3 endPoint = origin + direction * range;

            if (Physics.Raycast(origin, direction, out RaycastHit hit, range, hitMask, QueryTriggerInteraction.Ignore))
            {
                endPoint = hit.point;

                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    float distance = Vector3.Distance(transform.root.position, damageable.Transform.position);
                    // A fatal hit can synchronously complete the wave and snapshot the run.
                    telemetry?.RecordRangedHit(distance);
                    damageable.TakeDamage(damage, hit.point, hit.normal, gameObject);
                    ReportImpact(hit.point);
                }
            }

            Vector3 tracerStart = muzzle != null ? muzzle.position : origin;
            ShowTracer(tracerStart, endPoint);

            if (audioSource != null && fireClip != null)
            {
                audioSource.PlayOneShot(fireClip);
            }
        }

        private void ShowTracer(Vector3 from, Vector3 to)
        {
            if (_tracer == null) return;
            StopAllCoroutines();
            StartCoroutine(TracerRoutine(from, to));
        }

        private IEnumerator TracerRoutine(Vector3 from, Vector3 to)
        {
            _tracer.SetPosition(0, from);
            _tracer.SetPosition(1, to);
            _tracer.enabled = true;
            yield return new WaitForSeconds(tracerDuration);
            _tracer.enabled = false;
        }
    }
}
