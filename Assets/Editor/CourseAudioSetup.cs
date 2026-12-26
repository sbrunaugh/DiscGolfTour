using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiscGolfTour.Editor
{
    /// <summary>
    /// Synthesizes subtle, swappable placeholder WAV clips in <c>Assets/Audio/</c>,
    /// configures their Unity <see cref="AudioImporter"/> settings, and wires
    /// <see cref="CourseAudioController"/> and <see cref="ThrowTestController"/> in the scene.
    /// </summary>
    public static class CourseAudioSetup
    {
        private const int SampleRate = 44100;
        private const string AudioDir = "Assets/Audio";
        private const string MusicPath = AudioDir + "/Music_CourseLoFi.wav";
        private const string WindPath = AudioDir + "/Ambient_WindLeaves.wav";
        private static readonly string[] BirdPaths =
        {
            AudioDir + "/Ambient_Bird_01.wav",
            AudioDir + "/Ambient_Bird_02.wav",
            AudioDir + "/Ambient_Bird_03.wav",
            AudioDir + "/Ambient_Bird_04.wav",
            AudioDir + "/Ambient_Bird_05.wav",
            AudioDir + "/Ambient_Bird_06.wav",
            AudioDir + "/Ambient_Bird_07.wav",
            AudioDir + "/Ambient_Bird_08.wav"
        };
        private static readonly string[] SnapPaths =
        {
            AudioDir + "/Sfx_DiscSnap_01.wav",
            AudioDir + "/Sfx_DiscSnap_02.wav",
            AudioDir + "/Sfx_DiscSnap_03.wav"
        };

        [MenuItem("Disc Golf Tour/Setup Course Audio")]
        public static void SetupCourseAudioMenu()
        {
            ConfigureCourseAudio(forceRegenerateClips: false);
        }

        [MenuItem("Disc Golf Tour/Regenerate Procedural Audio Clips")]
        public static void RegenerateAudioClipsMenu()
        {
            ConfigureCourseAudio(forceRegenerateClips: true);
        }

        public static CourseAudioController ConfigureCourseAudio(bool forceRegenerateClips = false)
        {
            if (!AssetDatabase.IsValidFolder(AudioDir))
            {
                AssetDatabase.CreateFolder("Assets", "Audio");
            }

            bool anyGenerated = false;
            anyGenerated |= EnsureClipGenerated(MusicPath, forceRegenerateClips, () => GenerateMusicLoop());
            anyGenerated |= EnsureClipGenerated(WindPath, forceRegenerateClips, () => GenerateWindLeavesLoop());

            for (int i = 0; i < BirdPaths.Length; i++)
            {
                int variant = i;
                anyGenerated |= EnsureClipGenerated(BirdPaths[i], forceRegenerateClips, () => GenerateBirdCall(variant));
            }

            for (int i = 0; i < SnapPaths.Length; i++)
            {
                int variant = i;
                anyGenerated |= EnsureClipGenerated(SnapPaths[i], forceRegenerateClips, () => GenerateDiscSnap(variant));
            }

            if (anyGenerated)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            ConfigureAudioImporter(MusicPath, forceToMono: false, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.70f);
            ConfigureAudioImporter(WindPath, forceToMono: false, AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis, 0.65f);

            for (int i = 0; i < BirdPaths.Length; i++)
            {
                ConfigureAudioImporter(BirdPaths[i], forceToMono: true, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.Vorbis, 0.70f);
            }

            for (int i = 0; i < SnapPaths.Length; i++)
            {
                ConfigureAudioImporter(SnapPaths[i], forceToMono: true, AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM, 1.0f);
            }

            CourseAudioController controller = WireSceneCourseAudio();

            AssetDatabase.SaveAssets();
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
            }

            Debug.Log("[CourseAudioSetup] Configured CourseAudio clips, import settings, and scene wiring.");
            return controller;
        }

        private static bool EnsureClipGenerated(string assetPath, bool forceRegenerate, Func<(float[] samples, int channels)> generator)
        {
            string fullPath = AssetPathToFullPath(assetPath);
            if (!forceRegenerate && File.Exists(fullPath))
            {
                return false;
            }

            (float[] samples, int channels) = generator();
            WriteWavFile(fullPath, samples, channels, SampleRate);
            return true;
        }

        private static string AssetPathToFullPath(string assetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(projectRoot ?? string.Empty, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static void ConfigureAudioImporter(
            string assetPath,
            bool forceToMono,
            AudioClipLoadType loadType,
            AudioCompressionFormat compressionFormat,
            float quality)
        {
            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[CourseAudioSetup] AudioImporter not found for '{assetPath}'.");
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool changed =
                importer.forceToMono != forceToMono ||
                settings.loadType != loadType ||
                settings.compressionFormat != compressionFormat ||
                Mathf.Abs(settings.quality - quality) > 0.01f ||
                !settings.preloadAudioData;

            if (!changed)
            {
                return;
            }

            importer.forceToMono = forceToMono;
            settings.loadType = loadType;
            settings.compressionFormat = compressionFormat;
            settings.quality = quality;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static CourseAudioController WireSceneCourseAudio()
        {
            GameObject audioObj = GameObject.Find("CourseAudio");
            if (audioObj == null)
            {
                audioObj = new GameObject("CourseAudio");
            }

            CourseAudioController audioController = audioObj.GetComponent<CourseAudioController>();
            if (audioController == null)
            {
                audioController = audioObj.AddComponent<CourseAudioController>();
            }

            audioController.EnsureSourcesConfigured();

            AudioClip musicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            AudioClip windClip = AssetDatabase.LoadAssetAtPath<AudioClip>(WindPath);

            AudioClip[] birds = new AudioClip[BirdPaths.Length];
            for (int i = 0; i < BirdPaths.Length; i++)
            {
                birds[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(BirdPaths[i]);
            }

            AudioClip[] snaps = new AudioClip[SnapPaths.Length];
            for (int i = 0; i < SnapPaths.Length; i++)
            {
                snaps[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(SnapPaths[i]);
            }

            SerializedObject so = new SerializedObject(audioController);
            so.FindProperty("masterVolume").floatValue = 1.0f;
            so.FindProperty("musicVolume").floatValue = 0.42f;
            so.FindProperty("windVolume").floatValue = 0.16f;
            so.FindProperty("birdVolume").floatValue = 0.22f;
            so.FindProperty("releaseSnapVolume").floatValue = 0.78f;
            so.FindProperty("birdMeanIntervalSec").floatValue = 19.0f;
            so.FindProperty("birdMinQuietSec").floatValue = 8.0f;
            so.FindProperty("birdMaxQuietSec").floatValue = 42.0f;
            so.FindProperty("birdReplyChance").floatValue = 0.25f;
            so.FindProperty("birdReplyMinDelaySec").floatValue = 1.4f;
            so.FindProperty("birdReplyMaxDelaySec").floatValue = 4.2f;
            so.FindProperty("birdInitialMinDelaySec").floatValue = 3.5f;
            so.FindProperty("birdInitialMaxDelaySec").floatValue = 11.0f;
            so.FindProperty("birdMinRadiusM").floatValue = 16.0f;
            so.FindProperty("birdMaxRadiusM").floatValue = 34.0f;
            so.FindProperty("backgroundMusicClip").objectReferenceValue = musicClip;
            so.FindProperty("windAmbientClip").objectReferenceValue = windClip;

            SerializedProperty birdProp = so.FindProperty("birdClips");
            birdProp.arraySize = birds.Length;
            for (int i = 0; i < birds.Length; i++)
            {
                birdProp.GetArrayElementAtIndex(i).objectReferenceValue = birds[i];
            }

            SerializedProperty snapProp = so.FindProperty("discReleaseSnapClips");
            snapProp.arraySize = snaps.Length;
            for (int i = 0; i < snaps.Length; i++)
            {
                snapProp.GetArrayElementAtIndex(i).objectReferenceValue = snaps[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(audioController);
            EditorUtility.SetDirty(audioObj);

            if (audioController.MusicSource != null)
            {
                audioController.MusicSource.clip = musicClip;
                EditorUtility.SetDirty(audioController.MusicSource);
            }

            if (audioController.WindAmbientSource != null)
            {
                audioController.WindAmbientSource.clip = windClip;
                EditorUtility.SetDirty(audioController.WindAmbientSource);
            }

            ThrowTestController throwController = UnityEngine.Object.FindAnyObjectByType<ThrowTestController>();
            if (throwController != null)
            {
                SerializedObject throwSo = new SerializedObject(throwController);
                SerializedProperty audioProp = throwSo.FindProperty("courseAudio");
                if (audioProp != null)
                {
                    audioProp.objectReferenceValue = audioController;
                    throwSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(throwController);
                }
            }

            return audioController;
        }

        #region Procedural Audio Synthesis

        private static (float[] samples, int channels) GenerateMusicLoop()
        {
            const double durationSec = 32.0; // 8 bars at 60 BPM (4.0s per bar)
            int totalFrames = (int)(durationSec * SampleRate);
            double[] left = new double[totalFrames];
            double[] right = new double[totalFrames];

            // Warm Dmaj7 -> Gmaj7 -> Bm9 -> A6/9 progression (2x)
            double[][] chords =
            {
                new[] { 146.83, 185.00, 220.00, 277.18, 329.63 }, // Dmaj7
                new[] { 98.00, 146.83, 185.00, 246.94, 293.66 },  // Gmaj7
                new[] { 123.47, 185.00, 220.00, 277.18, 293.66 }, // Bm9
                new[] { 110.00, 164.81, 185.00, 246.94, 277.18 }  // A6/9
            };

            const double barSec = 4.0;
            const double padTailSec = 0.5;
            int padFrames = (int)((barSec + padTailSec) * SampleRate);

            // Layer A: Soft warm detuned pad
            for (int bar = 0; bar < 8; bar++)
            {
                double[] chord = chords[bar % 4];
                int startFrame = (int)(bar * barSec * SampleRate);

                for (int n = 0; n < chord.Length; n++)
                {
                    double freq = chord[n];
                    double detune = (n % 2 == 0 ? 0.32 : -0.28);
                    double noteGain = n == 0 ? 0.22 : 0.14;

                    for (int i = 0; i < padFrames; i++)
                    {
                        double t = i / (double)SampleRate;
                        double env = SmoothSwellEnvelope(t, barSec + padTailSec, 0.75, 1.15);
                        double phaseL = 2.0 * Math.PI * (freq - detune * 0.5) * t;
                        double phaseR = 2.0 * Math.PI * (freq + detune * 0.5) * t;

                        double sL = (Math.Sin(phaseL) + 0.16 * Math.Sin(2.0 * phaseL)) * env * noteGain;
                        double sR = (Math.Sin(phaseR) + 0.16 * Math.Sin(2.0 * phaseR)) * env * noteGain;

                        int idx = (startFrame + i) % totalFrames;
                        left[idx] += sL;
                        right[idx] += sR;
                    }
                }
            }

            // Layer B: Sparse mellow felt-piano notes (D major pentatonic)
            double[] melodyNotes =
            {
                587.33, 440.00, 659.25, 493.88,
                554.37, 440.00, 369.99, 587.33,
                493.88, 659.25, 554.37, 440.00,
                369.99, 440.00, 587.33, 659.25
            };
            double[] melodyTimes =
            {
                0.50, 2.25, 4.75, 6.50,
                8.50, 10.50, 12.75, 14.50,
                16.50, 18.50, 20.75, 22.50,
                24.50, 26.25, 28.50, 30.25
            };

            var rng = new System.Random(14021);
            int noteLenFrames = (int)(2.8 * SampleRate);

            for (int m = 0; m < melodyNotes.Length; m++)
            {
                double freq = melodyNotes[m];
                double jitterSec = (rng.NextDouble() - 0.5) * 0.04;
                int startFrame = (int)Math.Round((melodyTimes[m] + jitterSec) * SampleRate);
                if (startFrame < 0) startFrame += totalFrames;

                double velocity = 0.24 + rng.NextDouble() * 0.08;
                double pan = (rng.NextDouble() - 0.5) * 0.45; // subtle L/R placement
                double gainL = Math.Cos((pan + 1.0) * Math.PI * 0.25) * velocity;
                double gainR = Math.Sin((pan + 1.0) * Math.PI * 0.25) * velocity;

                for (int i = 0; i < noteLenFrames; i++)
                {
                    double t = i / (double)SampleRate;
                    double attack = Math.Min(1.0, t / 0.014);
                    double decay = Math.Exp(-t * 1.65);
                    double env = attack * decay;

                    double harmonicDecay = Math.Exp(-t * 5.2);
                    double sig =
                        Math.Sin(2.0 * Math.PI * freq * t) +
                        0.18 * harmonicDecay * Math.Sin(4.0 * Math.PI * freq * t) +
                        0.05 * harmonicDecay * Math.Sin(6.0 * Math.PI * freq * t);

                    int idx = (startFrame + i) % totalFrames;
                    left[idx] += sig * env * gainL;
                    right[idx] += sig * env * gainR;
                }
            }

            // Gentle circularly-warmed stereo Schroeder reverb + master LP
            ApplyCircularStereoReverb(left, right, wet: 0.22);

            var lpL = BiquadFilter.CreateLowPass(SampleRate, 2400.0, 0.707);
            var lpR = BiquadFilter.CreateLowPass(SampleRate, 2400.0, 0.707);
            int warmup = Math.Min(totalFrames, (int)(0.15 * SampleRate));
            for (int i = totalFrames - warmup; i < totalFrames; i++)
            {
                lpL.Process(left[i]);
                lpR.Process(right[i]);
            }

            for (int i = 0; i < totalFrames; i++)
            {
                left[i] = Math.Tanh(lpL.Process(left[i]));
                right[i] = Math.Tanh(lpR.Process(right[i]));
            }

            return PackAndNormalizeStereo(left, right, 0.88f);
        }

        private static (float[] samples, int channels) GenerateWindLeavesLoop()
        {
            const double durationSec = 24.0;
            const double crossfadeSec = 1.5;
            int totalFrames = (int)(durationSec * SampleRate);
            int fadeFrames = (int)(crossfadeSec * SampleRate);
            int genFrames = totalFrames + fadeFrames;

            double[] rawL = new double[genFrames];
            double[] rawR = new double[genFrames];

            var rngL = new System.Random(7331);
            var rngR = new System.Random(9187);

            var breezeLpL = BiquadFilter.CreateLowPass(SampleRate, 240.0, 0.65);
            var breezeLpR = BiquadFilter.CreateLowPass(SampleRate, 240.0, 0.65);

            var leafBp1L = BiquadFilter.CreateBandPass(SampleRate, 1350.0, 1.1);
            var leafBp1R = BiquadFilter.CreateBandPass(SampleRate, 1390.0, 1.1);

            var leafBp2L = BiquadFilter.CreateBandPass(SampleRate, 2650.0, 1.5);
            var leafBp2R = BiquadFilter.CreateBandPass(SampleRate, 2610.0, 1.5);

            var leafBp3L = BiquadFilter.CreateBandPass(SampleRate, 4200.0, 1.9);
            var leafBp3R = BiquadFilter.CreateBandPass(SampleRate, 4150.0, 1.9);

            for (int i = 0; i < genFrames; i++)
            {
                double t = i / (double)SampleRate;
                double phase = (t / durationSec) * 2.0 * Math.PI;

                // Subtle, nearly steady air body (no rhythmic ocean-wave swells)
                double airModL = 0.84 + 0.08 * Math.Sin(phase) + 0.06 * Math.Sin(phase * 2.0 + 1.1);
                double airModR = 0.84 + 0.08 * Math.Sin(phase + 1.4) + 0.06 * Math.Sin(phase * 2.0 + 2.3);

                // Irregular overlapping leaf-rustle shimmer
                double rustleModL =
                    0.56 +
                    0.15 * Math.Sin(phase * 2.0 + 0.4) +
                    0.12 * Math.Sin(phase * 5.0 + 1.9) +
                    0.09 * Math.Sin(phase * 7.0 + 0.7) +
                    0.06 * Math.Sin(phase * 11.0 + 2.5);
                double rustleModR =
                    0.56 +
                    0.15 * Math.Sin(phase * 2.0 + 2.1) +
                    0.12 * Math.Sin(phase * 5.0 + 0.6) +
                    0.09 * Math.Sin(phase * 7.0 + 2.9) +
                    0.06 * Math.Sin(phase * 11.0 + 1.2);

                double whiteL = rngL.NextDouble() * 2.0 - 1.0;
                double whiteR = rngR.NextDouble() * 2.0 - 1.0;

                double breezeL = breezeLpL.Process(whiteL) * airModL * 0.26;
                double breezeR = breezeLpR.Process(whiteR) * airModR * 0.26;

                double leavesL = (leafBp1L.Process(whiteL) * 0.28 + leafBp2L.Process(whiteL) * 0.22 + leafBp3L.Process(whiteL) * 0.14) * rustleModL;
                double leavesR = (leafBp1R.Process(whiteR) * 0.28 + leafBp2R.Process(whiteR) * 0.22 + leafBp3R.Process(whiteR) * 0.14) * rustleModR;

                rawL[i] = breezeL + leavesL;
                rawR[i] = breezeR + leavesR;
            }

            // Equal-power circular crossfade of tail onto head for seamless loop
            double[] left = new double[totalFrames];
            double[] right = new double[totalFrames];
            for (int i = 0; i < totalFrames; i++)
            {
                if (i < fadeFrames)
                {
                    double u = i / (double)fadeFrames;
                    double headGain = Math.Sin(u * Math.PI * 0.5);
                    double tailGain = Math.Cos(u * Math.PI * 0.5);
                    left[i] = rawL[i] * headGain + rawL[totalFrames + i] * tailGain;
                    right[i] = rawR[i] * headGain + rawR[totalFrames + i] * tailGain;
                }
                else
                {
                    left[i] = rawL[i];
                    right[i] = rawR[i];
                }
            }

            return PackAndNormalizeStereo(left, right, 0.68f);
        }

        private static (float[] samples, int channels) GenerateBirdCall(int variant)
        {
            double durationSec = variant switch
            {
                0 => 0.78,
                1 => 0.96,
                2 => 0.56,
                3 => 1.20,
                4 => 0.64,
                5 => 0.88,
                6 => 1.15,
                _ => 0.72
            };

            int totalFrames = (int)(durationSec * SampleRate);
            double[] mono = new double[totalFrames];

            if (variant == 0)
            {
                // Gentle two-note chickadee "fee-bee"
                AddBirdSyllable(mono, 0.04, 0.18, 3250.0, 3120.0, vibratoHz: 22.0, vibratoDepth: 16.0, gain: 0.88);
                AddBirdSyllable(mono, 0.30, 0.24, 2880.0, 2720.0, vibratoHz: 20.0, vibratoDepth: 18.0, gain: 0.82);
            }
            else if (variant == 1)
            {
                // Soft three-chirp warbler sequence
                AddBirdSyllable(mono, 0.03, 0.13, 2650.0, 3450.0, vibratoHz: 30.0, vibratoDepth: 22.0, gain: 0.82);
                AddBirdSyllable(mono, 0.22, 0.14, 2800.0, 3600.0, vibratoHz: 28.0, vibratoDepth: 22.0, gain: 0.90);
                AddBirdSyllable(mono, 0.43, 0.19, 2550.0, 3050.0, vibratoHz: 24.0, vibratoDepth: 20.0, gain: 0.78);
            }
            else if (variant == 2)
            {
                // Brief single distant sparrow chirp
                AddBirdSyllable(mono, 0.04, 0.20, 3600.0, 2750.0, vibratoHz: 34.0, vibratoDepth: 30.0, gain: 0.90, midSweepHz: 3250.0);
            }
            else if (variant == 3)
            {
                // Mellow woodland dove coo
                AddBirdSyllable(mono, 0.05, 0.36, 590.0, 630.0, vibratoHz: 7.0, vibratoDepth: 9.0, gain: 0.95, midSweepHz: 760.0);
                AddBirdSyllable(mono, 0.48, 0.22, 620.0, 585.0, vibratoHz: 6.5, vibratoDepth: 8.0, gain: 0.70);
                AddBirdSyllable(mono, 0.76, 0.22, 610.0, 570.0, vibratoHz: 6.0, vibratoDepth: 8.0, gain: 0.60);
            }
            else if (variant == 4)
            {
                // Quiet double-tap woodland peep
                AddBirdSyllable(mono, 0.04, 0.11, 2400.0, 2900.0, vibratoHz: 18.0, vibratoDepth: 12.0, gain: 0.85);
                AddBirdSyllable(mono, 0.24, 0.12, 2450.0, 3050.0, vibratoHz: 18.0, vibratoDepth: 12.0, gain: 0.78);
            }
            else if (variant == 5)
            {
                // Soft descending thrush sigh
                AddBirdSyllable(mono, 0.05, 0.26, 2900.0, 2200.0, vibratoHz: 14.0, vibratoDepth: 15.0, gain: 0.88);
                AddBirdSyllable(mono, 0.38, 0.28, 2500.0, 1950.0, vibratoHz: 12.0, vibratoDepth: 14.0, gain: 0.72);
            }
            else if (variant == 6)
            {
                // Gentle distant robin phrase
                AddBirdSyllable(mono, 0.04, 0.15, 2150.0, 2550.0, vibratoHz: 20.0, vibratoDepth: 16.0, gain: 0.85);
                AddBirdSyllable(mono, 0.24, 0.14, 2450.0, 2050.0, vibratoHz: 18.0, vibratoDepth: 14.0, gain: 0.80);
                AddBirdSyllable(mono, 0.48, 0.16, 1950.0, 2400.0, vibratoHz: 20.0, vibratoDepth: 15.0, gain: 0.86);
                AddBirdSyllable(mono, 0.70, 0.20, 2600.0, 2150.0, vibratoHz: 18.0, vibratoDepth: 14.0, gain: 0.74);
            }
            else
            {
                // Light fluttery wren trill
                for (int c = 0; c < 5; c++)
                {
                    double start = 0.04 + c * 0.085;
                    double f0 = (c % 2 == 0) ? 2950.0 : 3200.0;
                    double f1 = (c % 2 == 0) ? 3450.0 : 3000.0;
                    AddBirdSyllable(mono, start, 0.055, f0, f1, vibratoHz: 28.0, vibratoDepth: 18.0, gain: 0.78 - c * 0.05);
                }
            }

            // Gentle woodland echo taps
            double[] withEcho = new double[totalFrames];
            int tap1 = (int)(0.095 * SampleRate);
            int tap2 = (int)(0.205 * SampleRate);
            for (int i = 0; i < totalFrames; i++)
            {
                double s = mono[i];
                if (i >= tap1) s += mono[i - tap1] * 0.22;
                if (i >= tap2) s += mono[i - tap2] * 0.10;
                withEcho[i] = s;
            }

            var lp = BiquadFilter.CreateLowPass(SampleRate, 4100.0, 0.707);
            int edgeFade = (int)(0.012 * SampleRate);
            for (int i = 0; i < totalFrames; i++)
            {
                double env = 1.0;
                if (i < edgeFade) env = i / (double)edgeFade;
                else if (i > totalFrames - edgeFade) env = (totalFrames - i) / (double)edgeFade;
                withEcho[i] = lp.Process(withEcho[i]) * Math.Max(0.0, env);
            }

            return PackAndNormalizeMono(withEcho, 0.78f);
        }

        private static void AddBirdSyllable(
            double[] buffer,
            double startSec,
            double lengthSec,
            double startFreqHz,
            double endFreqHz,
            double vibratoHz,
            double vibratoDepth,
            double gain,
            double midSweepHz = 0.0)
        {
            int startIdx = (int)(startSec * SampleRate);
            int lenFrames = (int)(lengthSec * SampleRate);
            double phase = 0.0;

            for (int i = 0; i < lenFrames; i++)
            {
                int idx = startIdx + i;
                if (idx < 0 || idx >= buffer.Length) continue;

                double u = i / (double)lenFrames;
                double env = Math.Sin(Math.PI * Math.Pow(u, 0.75));
                double freq;
                if (midSweepHz > 0.0)
                {
                    freq = u < 0.5
                        ? startFreqHz + (midSweepHz - startFreqHz) * (u * 2.0)
                        : midSweepHz + (endFreqHz - midSweepHz) * ((u - 0.5) * 2.0);
                }
                else
                {
                    freq = startFreqHz + (endFreqHz - startFreqHz) * u;
                }

                double instFreq = freq + Math.Sin(2.0 * Math.PI * vibratoHz * (i / (double)SampleRate)) * vibratoDepth;
                phase += 2.0 * Math.PI * instFreq / SampleRate;

                double sig = (Math.Sin(phase) + 0.11 * Math.Sin(phase * 2.0)) * env * gain;
                buffer[idx] += sig;
            }
        }

        private static (float[] samples, int channels) GenerateDiscSnap(int variant)
        {
            double durationSec = 0.165 + variant * 0.012;
            int totalFrames = (int)(durationSec * SampleRate);
            double[] mono = new double[totalFrames];

            var rng = new System.Random(5101 + variant * 313);
            double snapCenterHz = 2150.0 + variant * 240.0;
            double rimResHz = 1480.0 + variant * 130.0;
            double bodyHz = 245.0 + variant * 22.0;

            var snapBp = BiquadFilter.CreateBandPass(SampleRate, snapCenterHz, 2.2);
            var bodyLp = BiquadFilter.CreateLowPass(SampleRate, bodyHz, 0.85);
            var airBp = BiquadFilter.CreateBandPass(SampleRate, 880.0 + variant * 60.0, 1.1);

            int fadeOutFrames = (int)(0.020 * SampleRate);

            for (int i = 0; i < totalFrames; i++)
            {
                double t = i / (double)SampleRate;
                double white = rng.NextDouble() * 2.0 - 1.0;

                // 1. Finger/rim snap transient (0-28ms)
                double snapAttack = Math.Min(1.0, t / 0.0015);
                double snapEnv = snapAttack * Math.Exp(-t / (0.0085 + variant * 0.0008));
                double snapNoise = snapBp.Process(white) * snapEnv;
                double rimClick = Math.Sin(2.0 * Math.PI * rimResHz * t) * snapAttack * Math.Exp(-t / 0.0125) * 0.58;

                // 2. Subtle wrist/palm body impulse
                double bodyEnv = snapAttack * Math.Exp(-t / 0.0075);
                double body = bodyLp.Process(white) * bodyEnv * 0.24;

                // 3. Soft air-slip tail
                double airAttack = Math.Clamp((t - 0.004) / 0.010, 0.0, 1.0);
                double airEnv = airAttack * Math.Exp(-Math.Max(0.0, t - 0.004) / 0.038);
                double air = airBp.Process(white) * airEnv * 0.26;

                double outEnv = i > totalFrames - fadeOutFrames
                    ? (totalFrames - i) / (double)fadeOutFrames
                    : 1.0;

                mono[i] = (snapNoise + rimClick + body + air) * Math.Max(0.0, outEnv);
            }

            return PackAndNormalizeMono(mono, 0.92f);
        }

        private static double SmoothSwellEnvelope(double t, double totalSec, double attackSec, double releaseSec)
        {
            if (t < 0.0 || t >= totalSec) return 0.0;
            if (t < attackSec) return 0.5 * (1.0 - Math.Cos(Math.PI * (t / attackSec)));
            double rem = totalSec - t;
            if (rem < releaseSec) return 0.5 * (1.0 - Math.Cos(Math.PI * (rem / releaseSec)));
            return 1.0;
        }

        private static void ApplyCircularStereoReverb(double[] left, double[] right, double wet)
        {
            int n = left.Length;
            int[] combDelaysL = { 1307, 1613, 1931, 2267 };
            int[] combDelaysR = { 1361, 1657, 1979, 2311 };
            double combFeedback = 0.74;

            double[] wetL = new double[n];
            double[] wetR = new double[n];

            for (int c = 0; c < combDelaysL.Length; c++)
            {
                RunCircularComb(left, wetL, combDelaysL[c], combFeedback * 0.25);
                RunCircularComb(right, wetR, combDelaysR[c], combFeedback * 0.25);
            }

            double dry = 1.0 - wet * 0.5;
            for (int i = 0; i < n; i++)
            {
                left[i] = left[i] * dry + wetL[i] * wet;
                right[i] = right[i] * dry + wetR[i] * wet;
            }
        }

        private static void RunCircularComb(double[] input, double[] outputAccum, int delaySamples, double outputScale)
        {
            int n = input.Length;
            double[] buf = new double[delaySamples];
            int ptr = 0;
            const double feedback = 0.72;

            // Pre-warm across the wrap boundary for seamless loop
            int warmup = Math.Min(n, SampleRate * 2);
            for (int i = n - warmup; i < n; i++)
            {
                double y = buf[ptr];
                buf[ptr] = input[i] + y * feedback;
                ptr = (ptr + 1) % delaySamples;
            }

            for (int i = 0; i < n; i++)
            {
                double y = buf[ptr];
                buf[ptr] = input[i] + y * feedback;
                ptr = (ptr + 1) % delaySamples;
                outputAccum[i] += y * outputScale;
            }
        }

        private static (float[] samples, int channels) PackAndNormalizeStereo(double[] left, double[] right, float targetPeak)
        {
            int frames = left.Length;
            double peak = 1e-9;
            for (int i = 0; i < frames; i++)
            {
                peak = Math.Max(peak, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            }

            double scale = targetPeak / peak;
            float[] interleaved = new float[frames * 2];
            for (int i = 0; i < frames; i++)
            {
                interleaved[i * 2] = (float)(left[i] * scale);
                interleaved[i * 2 + 1] = (float)(right[i] * scale);
            }

            return (interleaved, 2);
        }

        private static (float[] samples, int channels) PackAndNormalizeMono(double[] mono, float targetPeak)
        {
            int frames = mono.Length;
            double peak = 1e-9;
            for (int i = 0; i < frames; i++)
            {
                peak = Math.Max(peak, Math.Abs(mono[i]));
            }

            double scale = targetPeak / peak;
            float[] samples = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                samples[i] = (float)(mono[i] * scale);
            }

            return (samples, 1);
        }

        private static void WriteWavFile(string fullPath, float[] interleavedSamples, int channels, int sampleRate)
        {
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            int dataBytes = interleavedSamples.Length * 2;
            using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var bw = new BinaryWriter(fs, Encoding.ASCII);

            // RIFF header
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));

            // fmt chunk
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16); // PCM chunk size
            bw.Write((short)1); // PCM format
            bw.Write((short)channels);
            bw.Write(sampleRate);
            bw.Write(sampleRate * channels * 2);
            bw.Write((short)(channels * 2));
            bw.Write((short)16); // Bits per sample

            // data chunk
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < interleavedSamples.Length; i++)
            {
                float s = interleavedSamples[i];
                if (float.IsNaN(s) || float.IsInfinity(s))
                {
                    s = 0f;
                }

                short pcm = (short)Mathf.RoundToInt(Mathf.Clamp(s, -1f, 1f) * 32767f);
                bw.Write(pcm);
            }
        }

        private struct BiquadFilter
        {
            private double _b0, _b1, _b2, _a1, _a2;
            private double _z1, _z2;

            public static BiquadFilter CreateLowPass(double sampleRate, double cutoffHz, double q)
            {
                double w0 = 2.0 * Math.PI * Math.Clamp(cutoffHz, 20.0, sampleRate * 0.45) / sampleRate;
                double cosW0 = Math.Cos(w0);
                double alpha = Math.Sin(w0) / (2.0 * Math.Max(0.1, q));
                double a0 = 1.0 + alpha;

                return new BiquadFilter
                {
                    _b0 = ((1.0 - cosW0) * 0.5) / a0,
                    _b1 = (1.0 - cosW0) / a0,
                    _b2 = ((1.0 - cosW0) * 0.5) / a0,
                    _a1 = (-2.0 * cosW0) / a0,
                    _a2 = (1.0 - alpha) / a0
                };
            }

            public static BiquadFilter CreateBandPass(double sampleRate, double centerHz, double q)
            {
                double w0 = 2.0 * Math.PI * Math.Clamp(centerHz, 20.0, sampleRate * 0.45) / sampleRate;
                double cosW0 = Math.Cos(w0);
                double alpha = Math.Sin(w0) / (2.0 * Math.Max(0.1, q));
                double a0 = 1.0 + alpha;

                return new BiquadFilter
                {
                    _b0 = alpha / a0,
                    _b1 = 0.0,
                    _b2 = -alpha / a0,
                    _a1 = (-2.0 * cosW0) / a0,
                    _a2 = (1.0 - alpha) / a0
                };
            }

            public double Process(double x)
            {
                double y = _b0 * x + _z1;
                _z1 = _b1 * x - _a1 * y + _z2;
                _z2 = _b2 * x - _a2 * y;
                return y;
            }
        }

        #endregion
    }
}
