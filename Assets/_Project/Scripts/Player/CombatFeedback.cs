using UnityEngine;
using AdaptiveArena.Combat;

namespace AdaptiveArena.Player
{
    /// <summary>Local sound and impact feedback. The weapons own hit detection.</summary>
    public sealed class CombatFeedback : MonoBehaviour
    {
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private RangedWeapon gun;
        [SerializeField] private MeleeWeapon sword;
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioSource wind;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Light flash;

        private AudioClip shot;
        private AudioClip swing;
        private readonly AudioClip[] steps = new AudioClip[8];
        private CharacterController controller;
        private int stepIndex;
        private AudioClip impact;
        private float previousHealth;
        private float stride;
        private float flashUntil;

        private void Awake()
        {
            shot = Sound("Hand cannon", .42f, 165, 44, .67f, .36f);
            swing = Sound("Blade", .31f, 600, 130, .96f, .18f);
            controller = GetComponent<CharacterController>();
            for (int i = 0; i < steps.Length; i++)
                steps[i] = Footstep(i % 4, i >= 4);
            impact = Sound("Impact", .28f, 97, 43, .55f, .22f);
            wind.clip = Sound("Wind", 8, 0, 0, 1, .013f);
            wind.Play();
            previousHealth = health.MaxHealth;
        }

        private void OnEnable()
        {
            gun.AttackPerformed += OnAttack;
            sword.AttackPerformed += OnAttack;
            gun.Impact += OnImpact;
            sword.Impact += OnImpact;
            health.OnHealthChanged += OnHealth;
        }

        private void OnDisable()
        {
            gun.AttackPerformed -= OnAttack;
            sword.AttackPerformed -= OnAttack;
            gun.Impact -= OnImpact;
            sword.Impact -= OnImpact;
            health.OnHealthChanged -= OnHealth;
            flash.enabled = false;
        }

        private void OnDestroy()
        {
            Destroy(shot);
            Destroy(swing);
            foreach (var step in steps) Destroy(step);
            Destroy(impact);
            if (wind != null) Destroy(wind.clip);
        }

        private void Update()
        {
            if (flash.enabled && Time.time >= flashUntil) flash.enabled = false;
        }

        private void LateUpdate()
        {
            Vector3 velocity = controller.velocity;
            velocity.y = 0;
            if (!health.IsAlive || !motor.IsMoving || !controller.isGrounded || velocity.sqrMagnitude < .04f)
            {
                stride = 0;
                return;
            }
            stride += velocity.magnitude * Time.deltaTime;
            float length = motor.IsSprinting ? 1.75f : 1.49f;
            if (stride < length) return;
            stride %= length;
            Vector3 p = transform.position;
            bool stone = Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 2.65f || p.x*p.x + p.z*p.z < 61;
            int index = stepIndex + (stone ? 0 : 4);
            stepIndex = (stepIndex + 1) % 4;
            effects.PlayOneShot(steps[index], motor.IsSprinting ? 1f : .76f);
        }

        // Heel impact, delayed toe contact and a quiet scuff. Cache four takes per surface.
        private static AudioClip Footstep(int take, bool grass)
        {
            const int rate = 24000;
            var random = new System.Random(173 + take);
            var samples = new float[rate * 3 / 10];
            float low = 0, mid = 0, grit = 0;
            float delay = .052f + take * .006f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += .049f * (noise - low);
                mid += .32f * (noise - mid);
                if (i % 173 == 0) grit = .3f + (float)random.NextDouble();
                float heel = Mathf.Min(1,t * 600) * Mathf.Exp(-t * 33);
                float toeTime = Mathf.Max(0,t-delay);
                float toe = Mathf.Min(1,toeTime * 260) * Mathf.Exp(-toeTime * 28);
                float sole = Mathf.Sin(t * (530 + 19*take) + 2 * (1-Mathf.Exp(-80*t)));
                float thump = (.41f * low + .092f * sole) * heel + .24f * low * toe;
                float tap = (mid - low) * (.32f * heel * heel + .22f * toe * toe);
                float scuff = (noise - mid) * grit * Mathf.Min(1,t*25) * Mathf.Exp(-t*16);
                samples[i] = grass ? .6f*thump + .1f*tap + .115f*scuff
                                   : thump + tap + .032f*scuff;
            }
            var clip = AudioClip.Create((grass ? "Grass " : "Stone ") + take, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnHealth(float current, float maximum)
        {
            if (current < previousHealth) effects.PlayOneShot(impact);
            previousHealth = current;
        }

        private void OnAttack(WeaponBase weapon)
        {
            effects.PlayOneShot(weapon == gun ? shot : swing);
            if (weapon != gun) return;
            flash.enabled = true;
            flashUntil = Time.time + .052f;
        }

        private void OnImpact(Vector3 point)
        {
            sparks.transform.position = point;
            sparks.Emit(12);
            effects.PlayOneShot(impact, .6f);
        }

        // Short original mono sounds. Mix filtered noise with a falling pitched transient.
        private static AudioClip Sound(string name, float length, float startHz, float endHz,
            float noiseMix, float volume)
        {
            const int rate = 24000;
            var samples = new float[Mathf.RoundToInt(length * rate)];
            var random = new System.Random(83);
            float phase = 0;
            float filtered = 0;
            bool ambient = startHz == 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)samples.Length;
                float noise = (float)random.NextDouble() * 2 - 1;
                filtered += (noise - filtered) * (ambient ? .043f : .37f);
                phase += 2 * Mathf.PI * Mathf.Lerp(startHz, endHz, Mathf.Sqrt(t)) / rate;
                float envelope = ambient ? .7f + .3f * Mathf.Sin(4 * Mathf.PI * t)
                    : Mathf.Min(1, i / 48f) * Mathf.Pow(1-t, 4);
                samples[i] = Mathf.Lerp(Mathf.Sin(phase), filtered, noiseMix) * envelope * volume;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
