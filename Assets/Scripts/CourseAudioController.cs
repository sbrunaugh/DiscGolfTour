using UnityEngine;
using UnityEngine.Audio;

namespace DiscGolfTour
{
    /// <summary>
    /// Manages the course's low-key background music, ambient wind/leaves bed,
    /// occasional spatialized woodland bird calls, and the disc-release snap SFX.
    /// All clips and mixer groups are Inspector-assignable and swappable.
    /// </summary>
    public class CourseAudioController : MonoBehaviour
    {
        [Header("Master & Channel Volumes")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.42f;
        [Range(0f, 1f)] [SerializeField] private float windVolume = 0.16f;
        [Range(0f, 1f)] [SerializeField] private float birdVolume = 0.22f;
        [Range(0f, 1f)] [SerializeField] private float releaseSnapVolume = 0.78f;
        [Min(0f)] [SerializeField] private float fadeInDurationSec = 1.25f;

        [Header("Optional Audio Mixer Routing")]
        [SerializeField] private AudioMixerGroup musicMixerGroup;
        [SerializeField] private AudioMixerGroup ambientMixerGroup;
        [SerializeField] private AudioMixerGroup sfxMixerGroup;

        [Header("Audio Clips (Swappable)")]
        [SerializeField] private AudioClip backgroundMusicClip;
        [SerializeField] private AudioClip windAmbientClip;
        [SerializeField] private AudioClip[] birdClips;
        [SerializeField] private AudioClip[] discReleaseSnapClips;

        [Header("Bird Ambience Timing & Placement")]
        [SerializeField] private float birdMeanIntervalSec = 19.0f;
        [SerializeField] private float birdMinQuietSec = 8.0f;
        [SerializeField] private float birdMaxQuietSec = 42.0f;
        [Range(0f, 1f)] [SerializeField] private float birdReplyChance = 0.25f;
        [SerializeField] private float birdReplyMinDelaySec = 1.4f;
        [SerializeField] private float birdReplyMaxDelaySec = 4.2f;
        [SerializeField] private float birdInitialMinDelaySec = 3.5f;
        [SerializeField] private float birdInitialMaxDelaySec = 11.0f;
        [SerializeField] private float birdMinRadiusM = 16f;
        [SerializeField] private float birdMaxRadiusM = 34f;
        [SerializeField] private float birdMinHeightM = 4.5f;
        [SerializeField] private float birdMaxHeightM = 10.5f;

        [Header("Managed Audio Sources")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource windAmbientSource;
        [SerializeField] private AudioSource birdEmitterSource;
        [SerializeField] private AudioSource releaseSfxSource;

        private float _fadeElapsed;
        private float _nextBirdTimerSec;
        private bool _pendingBirdReply;
        private readonly int[] _recentBirdIndices = { -1, -1, -1 };
        private int _recentBirdCursor;
        private int _lastSnapIndex = -1;

        public float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                ApplyLoopingVolumes();
            }
        }

        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                ApplyLoopingVolumes();
            }
        }

        public float WindVolume
        {
            get => windVolume;
            set
            {
                windVolume = Mathf.Clamp01(value);
                ApplyLoopingVolumes();
            }
        }

        public float BirdVolume
        {
            get => birdVolume;
            set => birdVolume = Mathf.Clamp01(value);
        }

        public float ReleaseSnapVolume
        {
            get => releaseSnapVolume;
            set => releaseSnapVolume = Mathf.Clamp01(value);
        }

        public AudioSource MusicSource => musicSource;
        public AudioSource WindAmbientSource => windAmbientSource;
        public AudioSource BirdEmitterSource => birdEmitterSource;
        public AudioSource ReleaseSfxSource => releaseSfxSource;

        private void Awake()
        {
            EnsureSourcesConfigured();
        }

        private void Start()
        {
            EnsureSourcesConfigured();

            _fadeElapsed = 0f;

            if (musicSource != null && backgroundMusicClip != null)
            {
                if (backgroundMusicClip.loadState == AudioDataLoadState.Unloaded)
                {
                    backgroundMusicClip.LoadAudioData();
                }

                musicSource.clip = backgroundMusicClip;
                musicSource.volume = fadeInDurationSec > 1e-4f ? 0f : masterVolume * musicVolume;
                if (!musicSource.isPlaying)
                {
                    musicSource.Play();
                }
            }

            if (windAmbientSource != null && windAmbientClip != null)
            {
                if (windAmbientClip.loadState == AudioDataLoadState.Unloaded)
                {
                    windAmbientClip.LoadAudioData();
                }

                windAmbientSource.clip = windAmbientClip;
                windAmbientSource.volume = fadeInDurationSec > 1e-4f ? 0f : masterVolume * windVolume;
                if (!windAmbientSource.isPlaying)
                {
                    windAmbientSource.Play();
                }
            }

            _pendingBirdReply = false;
            ScheduleNextBird(initial: true);
        }

        private void Update()
        {
            if (fadeInDurationSec > 1e-4f && _fadeElapsed < fadeInDurationSec)
            {
                _fadeElapsed = Mathf.Min(fadeInDurationSec, _fadeElapsed + Mathf.Min(Time.unscaledDeltaTime, 0.1f));
                ApplyLoopingVolumes();
            }

            if (birdClips != null && birdClips.Length > 0)
            {
                _nextBirdTimerSec -= Time.unscaledDeltaTime;
                if (_nextBirdTimerSec <= 0f)
                {
                    PlayRandomBirdCall(_pendingBirdReply);
                    if (!_pendingBirdReply && Random.value < birdReplyChance)
                    {
                        _pendingBirdReply = true;
                        _nextBirdTimerSec = Random.Range(birdReplyMinDelaySec, birdReplyMaxDelaySec);
                    }
                    else
                    {
                        _pendingBirdReply = false;
                        ScheduleNextBird(initial: false);
                    }
                }
            }
        }

        private void OnValidate()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            windVolume = Mathf.Clamp01(windVolume);
            birdVolume = Mathf.Clamp01(birdVolume);
            releaseSnapVolume = Mathf.Clamp01(releaseSnapVolume);
            fadeInDurationSec = Mathf.Max(0f, fadeInDurationSec);

            birdMinQuietSec = Mathf.Max(1.0f, birdMinQuietSec);
            birdMaxQuietSec = Mathf.Max(birdMinQuietSec, birdMaxQuietSec);
            birdMeanIntervalSec = Mathf.Max(1.0f, birdMeanIntervalSec);
            birdReplyChance = Mathf.Clamp01(birdReplyChance);
            birdReplyMinDelaySec = Mathf.Max(0.4f, birdReplyMinDelaySec);
            birdReplyMaxDelaySec = Mathf.Max(birdReplyMinDelaySec, birdReplyMaxDelaySec);
            birdInitialMinDelaySec = Mathf.Max(0.5f, birdInitialMinDelaySec);
            birdInitialMaxDelaySec = Mathf.Max(birdInitialMinDelaySec, birdInitialMaxDelaySec);
            birdMinRadiusM = Mathf.Max(1f, birdMinRadiusM);
            birdMaxRadiusM = Mathf.Max(birdMinRadiusM, birdMaxRadiusM);
            birdMaxHeightM = Mathf.Max(birdMinHeightM, birdMaxHeightM);

            if (musicSource != null)
            {
                musicSource.outputAudioMixerGroup = musicMixerGroup;
            }

            if (windAmbientSource != null)
            {
                windAmbientSource.outputAudioMixerGroup = ambientMixerGroup;
            }

            if (birdEmitterSource != null)
            {
                birdEmitterSource.outputAudioMixerGroup = ambientMixerGroup;
            }

            if (releaseSfxSource != null)
            {
                releaseSfxSource.outputAudioMixerGroup = sfxMixerGroup;
            }

            if (Application.isPlaying)
            {
                ApplyLoopingVolumes();
            }
        }

        /// <summary>
        /// Ensures all child <see cref="AudioSource"/> objects exist and are configured
        /// with their intended spatialization, priority, and mixer group settings.
        /// </summary>
        public void EnsureSourcesConfigured()
        {
            musicSource = GetOrCreateChildSource("MusicSource", musicSource);
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0f;
            musicSource.priority = 64;
            musicSource.outputAudioMixerGroup = musicMixerGroup;

            windAmbientSource = GetOrCreateChildSource("WindAmbientSource", windAmbientSource);
            windAmbientSource.loop = true;
            windAmbientSource.playOnAwake = false;
            windAmbientSource.spatialBlend = 0f;
            windAmbientSource.priority = 96;
            windAmbientSource.outputAudioMixerGroup = ambientMixerGroup;

            birdEmitterSource = GetOrCreateChildSource("BirdEmitterSource", birdEmitterSource);
            birdEmitterSource.loop = false;
            birdEmitterSource.playOnAwake = false;
            birdEmitterSource.spatialBlend = 0.75f;
            birdEmitterSource.rolloffMode = AudioRolloffMode.Logarithmic;
            birdEmitterSource.minDistance = 16f;
            birdEmitterSource.maxDistance = 55f;
            birdEmitterSource.dopplerLevel = 0f;
            birdEmitterSource.priority = 160;
            birdEmitterSource.outputAudioMixerGroup = ambientMixerGroup;

            releaseSfxSource = GetOrCreateChildSource("ReleaseSfxSource", releaseSfxSource);
            releaseSfxSource.loop = false;
            releaseSfxSource.playOnAwake = false;
            releaseSfxSource.spatialBlend = 0.65f;
            releaseSfxSource.rolloffMode = AudioRolloffMode.Logarithmic;
            releaseSfxSource.minDistance = 5f;
            releaseSfxSource.maxDistance = 30f;
            releaseSfxSource.dopplerLevel = 0f;
            releaseSfxSource.priority = 32;
            releaseSfxSource.outputAudioMixerGroup = sfxMixerGroup;
        }

        /// <summary>
        /// Plays a subtle release snap at the disc's release position, scaled gently
        /// by throw power and softer for putts.
        /// </summary>
        public void PlayDiscReleaseSnap(Vector3 releaseWorldPos, float powerNormalized, bool isPutt)
        {
            if (discReleaseSnapClips == null || discReleaseSnapClips.Length == 0)
            {
                return;
            }

            EnsureSourcesConfigured();

            int idx = PickRandomIndex(discReleaseSnapClips.Length, ref _lastSnapIndex);
            AudioClip clip = discReleaseSnapClips[idx];
            if (clip == null)
            {
                return;
            }

            releaseSfxSource.transform.position = releaseWorldPos;

            float vol;
            float pitch;
            if (isPutt)
            {
                vol = masterVolume * releaseSnapVolume * 0.55f;
                pitch = Random.Range(0.90f, 0.98f);
            }
            else
            {
                float p = Mathf.Clamp01(powerNormalized);
                vol = masterVolume * releaseSnapVolume * Mathf.Lerp(0.75f, 1.0f, p);
                pitch = Random.Range(0.95f, 1.05f) + (p - 0.5f) * 0.06f;
            }

            releaseSfxSource.pitch = pitch;
            releaseSfxSource.PlayOneShot(clip, vol);
        }

        /// <summary>
        /// Plays a random woodland bird chirp from a randomized distant canopy position.
        /// </summary>
        public void PlayRandomBirdCall(bool isReply = false)
        {
            if (birdClips == null || birdClips.Length == 0)
            {
                return;
            }

            EnsureSourcesConfigured();

            int idx = PickBirdIndexWithoutRecentRepeat(birdClips.Length);
            AudioClip clip = birdClips[idx];
            if (clip == null)
            {
                return;
            }

            Camera mainCam = Camera.main;
            Vector3 origin = mainCam != null ? mainCam.transform.position : transform.position;
            float radius = Random.Range(birdMinRadiusM, birdMaxRadiusM);
            float azimuthRad = Random.Range(0f, Mathf.PI * 2f);
            float height = origin.y + Random.Range(birdMinHeightM, birdMaxHeightM);

            Vector3 birdPos = new Vector3(
                origin.x + Mathf.Cos(azimuthRad) * radius,
                height,
                origin.z + Mathf.Sin(azimuthRad) * radius);

            birdEmitterSource.transform.position = birdPos;
            birdEmitterSource.clip = clip;
            birdEmitterSource.pitch = Random.Range(0.88f, 1.12f);
            float scale = isReply ? Random.Range(0.38f, 0.72f) : Random.Range(0.48f, 0.95f);
            birdEmitterSource.volume = masterVolume * birdVolume * scale;
            birdEmitterSource.Play();
        }

        private void ApplyLoopingVolumes()
        {
            float fadeFactor = fadeInDurationSec > 1e-4f
                ? Mathf.Clamp01(_fadeElapsed / fadeInDurationSec)
                : 1f;

            if (musicSource != null)
            {
                musicSource.volume = masterVolume * musicVolume * fadeFactor;
            }

            if (windAmbientSource != null)
            {
                windAmbientSource.volume = masterVolume * windVolume * fadeFactor;
            }
        }

        private void ScheduleNextBird(bool initial)
        {
            if (initial)
            {
                _nextBirdTimerSec = Random.Range(birdInitialMinDelaySec, birdInitialMaxDelaySec);
                return;
            }

            float u = Mathf.Clamp(1f - Random.value, 0.001f, 1f);
            float expWait = -Mathf.Log(u) * birdMeanIntervalSec;
            _nextBirdTimerSec = Mathf.Clamp(expWait, birdMinQuietSec, birdMaxQuietSec);
        }

        private int PickBirdIndexWithoutRecentRepeat(int count)
        {
            if (count <= 1)
            {
                return 0;
            }

            if (count <= _recentBirdIndices.Length)
            {
                int prev = _recentBirdIndices[(_recentBirdCursor + _recentBirdIndices.Length - 1) % _recentBirdIndices.Length];
                int chosen = PickRandomIndex(count, ref prev);
                _recentBirdIndices[_recentBirdCursor] = chosen;
                _recentBirdCursor = (_recentBirdCursor + 1) % _recentBirdIndices.Length;
                return chosen;
            }

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int candidate = Random.Range(0, count);
                bool recentlyUsed = false;
                for (int i = 0; i < _recentBirdIndices.Length; i++)
                {
                    if (_recentBirdIndices[i] == candidate)
                    {
                        recentlyUsed = true;
                        break;
                    }
                }

                if (!recentlyUsed)
                {
                    _recentBirdIndices[_recentBirdCursor] = candidate;
                    _recentBirdCursor = (_recentBirdCursor + 1) % _recentBirdIndices.Length;
                    return candidate;
                }
            }

            int fallback = Random.Range(0, count);
            _recentBirdIndices[_recentBirdCursor] = fallback;
            _recentBirdCursor = (_recentBirdCursor + 1) % _recentBirdIndices.Length;
            return fallback;
        }

        private AudioSource GetOrCreateChildSource(string childName, AudioSource existing)
        {
            if (existing != null)
            {
                return existing;
            }

            Transform child = transform.Find(childName);
            GameObject childObj;
            if (child != null)
            {
                childObj = child.gameObject;
            }
            else
            {
                childObj = new GameObject(childName);
                childObj.transform.SetParent(transform, false);
            }

            AudioSource source = childObj.GetComponent<AudioSource>();
            if (source == null)
            {
                source = childObj.AddComponent<AudioSource>();
            }

            return source;
        }

        private static int PickRandomIndex(int count, ref int lastIndex)
        {
            if (count <= 1)
            {
                lastIndex = 0;
                return 0;
            }

            int idx = Random.Range(0, count);
            if (idx == lastIndex)
            {
                idx = (idx + Random.Range(1, count)) % count;
            }

            lastIndex = idx;
            return idx;
        }
    }
}
