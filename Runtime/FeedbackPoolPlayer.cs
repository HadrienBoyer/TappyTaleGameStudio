using System.Collections.Generic;
using TappyTale.GameEditor.Data;
using UnityEngine;
using UnityEngine.Pool;

namespace TappyTale.Runtime
{
    /// <summary>
    /// Decoupled, pooled VFX & tactile feedback player listening to FeedbackEventChannel.
    /// Zero allocations in Update().
    /// </summary>
    public sealed class FeedbackPoolPlayer : MonoBehaviour
    {
        private struct ActiveParticle
        {
            public ParticleSystem Prefab;
            public ParticleSystem Instance;
        }

        [SerializeField] private FeedbackEventChannel feedbackChannel;
        [SerializeField] private AudioEventChannel audioChannel;
        [SerializeField, Min(2)] private int defaultPoolCapacity = 6;
        [SerializeField, Min(4)] private int maxPoolSize = 24;

        private FeedbackEventChannel subscribedChannel;

        private readonly Dictionary<ParticleSystem, ObjectPool<ParticleSystem>> pools = new Dictionary<ParticleSystem, ObjectPool<ParticleSystem>>(16);
        private readonly List<ActiveParticle> activeParticles = new List<ActiveParticle>(32);

        public void SetChannels(FeedbackEventChannel feedback, AudioEventChannel audio)
        {
            Unsubscribe();
            feedbackChannel = feedback;
            audioChannel = audio;
            Subscribe();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            // The prototype generator also configures scene objects in Edit Mode.
            if (!isActiveAndEnabled || !Application.IsPlaying(gameObject) || feedbackChannel == null || subscribedChannel != null)
                return;

            subscribedChannel = feedbackChannel;
            subscribedChannel.Requested += HandleFeedbackRequested;
        }

        private void Unsubscribe()
        {
            if (ReferenceEquals(subscribedChannel, null)) return;
            subscribedChannel.Requested -= HandleFeedbackRequested;
            subscribedChannel = null;
        }

        private void HandleFeedbackRequested(FeedbackCueSO cue, Vector3 position, Transform target)
        {
            if (this == null || !isActiveAndEnabled || cue == null) return;

            if (cue.audioCue != null && audioChannel != null)
            {
                audioChannel.Play(cue.audioCue, position);
            }

            if (cue.punchTargetScale && target != null)
            {
                TransformPunch punch = target.GetComponent<TransformPunch>();
                if (punch == null)
                {
                    punch = target.gameObject.AddComponent<TransformPunch>();
                }
                punch.TriggerPunch(cue.punchStrength, cue.punchDuration);
            }

            if (cue.particlePrefab != null)
            {
                ObjectPool<ParticleSystem> pool = GetOrCreatePool(cue.particlePrefab);
                ParticleSystem instance = pool.Get();
                instance.transform.SetPositionAndRotation(position, Quaternion.identity);

                if (cue.overrideParticleColor)
                {
                    ParticleSystem.MainModule main = instance.main;
                    main.startColor = cue.particleColor;
                }

                instance.Clear(true);
                instance.Play(true);
                activeParticles.Add(new ActiveParticle { Prefab = cue.particlePrefab, Instance = instance });
            }
        }

        private ObjectPool<ParticleSystem> GetOrCreatePool(ParticleSystem prefab)
        {
            if (pools.TryGetValue(prefab, out ObjectPool<ParticleSystem> existing))
            {
                return existing;
            }

            var created = new ObjectPool<ParticleSystem>(
                createFunc: () =>
                {
                    ParticleSystem ps = Instantiate(prefab, transform);
                    ps.gameObject.SetActive(false);
                    return ps;
                },
                actionOnGet: ps =>
                {
                    if (ps != null) ps.gameObject.SetActive(true);
                },
                actionOnRelease: ps =>
                {
                    if (ps == null) return;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.gameObject.SetActive(false);
                },
                actionOnDestroy: ps =>
                {
                    if (ps != null) Destroy(ps.gameObject);
                },
                collectionCheck: false,
                defaultCapacity: defaultPoolCapacity,
                maxSize: maxPoolSize);

            pools.Add(prefab, created);
            return created;
        }

        private void Update()
        {
            for (int i = activeParticles.Count - 1; i >= 0; i--)
            {
                ActiveParticle entry = activeParticles[i];
                if (entry.Instance == null)
                {
                    activeParticles.RemoveAt(i);
                    continue;
                }

                if (!entry.Instance.IsAlive(true))
                {
                    activeParticles.RemoveAt(i);
                    if (pools.TryGetValue(entry.Prefab, out ObjectPool<ParticleSystem> pool))
                    {
                        pool.Release(entry.Instance);
                    }
                    else
                    {
                        Destroy(entry.Instance.gameObject);
                    }
                }
            }
        }
    }
}
