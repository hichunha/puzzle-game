using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>Procedural, royalty-free soundtrack and UI/gameplay sound effects.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private static GameAudio _instance;
        private static readonly float[] MidiFrequencies = BuildMidiFrequencies();

        private AudioSource _musicSource;
        private AudioSource _effectSource;
        private AudioClip _move, _collect, _complete, _win, _lose;
        private AudioClip _start, _booster, _checkIn, _quest, _achievement, _purchase;
        private float _volume = 0.8f;

        public static float Volume
        {
            get { return _instance != null ? _instance._volume : PlayerPrefs.GetFloat("levelai_audio_volume", 0.8f); }
        }

        public static void Ensure()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("Game Audio");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameAudio>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            _volume = Mathf.Clamp01(PlayerPrefs.GetFloat("levelai_audio_volume", 0.8f));

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.clip = CreateMusic();
            _musicSource.Play();

            _effectSource = gameObject.AddComponent<AudioSource>();
            _effectSource.playOnAwake = false;
            _effectSource.loop = false;
            _effectSource.spatialBlend = 0f;
            _move = CreateSweep("Soft Move", 620f, 420f, 0.11f, 0.20f);
            _collect = CreateTwoTone("Goal Collect", 740f, 988f, 0.24f);
            _complete = CreateArpeggio("Goal Complete", new int[] { 72, 76, 79, 84 }, 0.55f);
            _win = CreateArpeggio("Level Win", new int[] { 72, 76, 79, 84, 79, 84 }, 0.95f);
            _lose = CreateSweep("Level Retry", 440f, 220f, 0.42f, 0.28f);
            _start = CreateArpeggio("Level Start", new int[] { 60, 67, 72, 76 }, 0.55f);
            _booster = CreateArpeggio("Booster Used", new int[] { 76, 79, 84 }, 0.36f);
            _checkIn = CreateArpeggio("Daily Reward", new int[] { 72, 76, 79, 84, 88 }, 0.72f);
            _quest = CreateArpeggio("Quest Reward", new int[] { 67, 72, 76, 79, 84 }, 0.62f);
            _achievement = CreateArpeggio("Achievement Reward", new int[] { 72, 79, 84, 88, 91 }, 0.82f);
            _purchase = CreatePurchaseChime();
            ApplyVolume();
        }

        public static void PlayMove() { PlayClip(_instance != null ? _instance._move : null, 0.45f); }
        public static void PlayCollect() { PlayClip(_instance != null ? _instance._collect : null, 0.75f); }
        public static void PlayGoalComplete() { PlayClip(_instance != null ? _instance._complete : null, 0.85f); }
        public static void PlayWin() { PlayClip(_instance != null ? _instance._win : null, 0.9f); }
        public static void PlayLose() { PlayClip(_instance != null ? _instance._lose : null, 0.65f); }
        public static void PlayStartLevel() { PlayClip(_instance != null ? _instance._start : null, 0.82f); }
        public static void PlayBooster() { PlayClip(_instance != null ? _instance._booster : null, 0.85f); }
        public static void PlayCheckInReward() { PlayClip(_instance != null ? _instance._checkIn : null, 0.9f); }
        public static void PlayQuestReward() { PlayClip(_instance != null ? _instance._quest : null, 0.88f); }
        public static void PlayAchievementReward() { PlayClip(_instance != null ? _instance._achievement : null, 0.95f); }
        public static void PlayPurchase() { PlayClip(_instance != null ? _instance._purchase : null, 0.85f); }

        private static void PlayClip(AudioClip clip, float gain)
        {
            if (_instance != null && clip != null && _instance._effectSource != null)
                _instance._effectSource.PlayOneShot(clip, gain);
        }

        public static void SetVolume(float volume)
        {
            if (_instance == null) return;
            _instance._volume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat("levelai_audio_volume", _instance._volume);
            _instance.ApplyVolume();
        }

        private void ApplyVolume()
        {
            if (_musicSource != null) _musicSource.volume = _volume * 0.24f;
            if (_effectSource != null) _effectSource.volume = _volume * 0.68f;
        }

        private void OnApplicationPause(bool paused) { if (paused) PlayerPrefs.Save(); }
        private void OnApplicationQuit() { PlayerPrefs.Save(); }

        // A bright, gently syncopated 4-bar space-pop loop: warm chords, pluck hook,
        // round bass and soft kick/snare/hat. Generated locally, so it needs no downloads.
        private static AudioClip CreateMusic()
        {
            const float beat = 0.48f;
            const int beats = 16;
            int frames = Mathf.RoundToInt(SampleRate * beat * beats);
            float[] data = new float[frames * 2];
            int[] roots = { 48, 45, 53, 43, 48, 45, 53, 55 };
            int[] melody = { 72, -1, 76, 79, 76, -1, 74, 72, 69, -1, 72, 76, 72, -1, 71, 69,
                             67, -1, 72, 76, 79, -1, 76, 72, 74, -1, 77, 81, 79, -1, 76, 74 };
            int[] arp = { 0, 7, 12, 7, 4, 7, 12, 7 };
            float twoPi = 2f * Mathf.PI;

            for (int i = 0; i < frames; i++)
            {
                float t = i / (float)SampleRate;
                int beatIndex = Mathf.FloorToInt(t / beat);
                int bar = (beatIndex / 4) % roots.Length;
                float beatTime = t - Mathf.Floor(t / beat) * beat;
                float eighthTime = t - Mathf.Floor(t / (beat * 0.5f)) * (beat * 0.5f);
                float barTime = t - Mathf.Floor(t / (beat * 4f)) * (beat * 4f);

                float padEnv = Mathf.Min(1f, barTime / 0.16f) * Mathf.Min(1f, (beat * 4f - barTime) / 0.20f);
                float pad = (Tone(roots[bar] + 12, t) + Tone(roots[bar] + 16, t) + Tone(roots[bar] + 19, t)) * padEnv * 0.035f;
                float bassEnv = Mathf.Exp(-beatTime * 4.4f);
                float bass = Tone(roots[bar] - 12, t) * bassEnv * 0.12f;

                int eighth = Mathf.FloorToInt(t / (beat * 0.5f));
                int note = melody[eighth % melody.Length];
                float pluck = 0f;
                if (note >= 0)
                {
                    float env = Mathf.Exp(-eighthTime * 5.0f) * Mathf.Min(1f, eighthTime / 0.008f);
                    float fundamental = Tone(note, t);
                    pluck = (fundamental + 0.28f * Tone(note + 12, t) + 0.10f * Tone(note + 19, t)) * env * 0.115f;
                }

                int arpNote = roots[bar] + 12 + arp[eighth % arp.Length];
                float arpEnv = Mathf.Exp(-eighthTime * 8.5f) * Mathf.Min(1f, eighthTime / 0.004f);
                float sparkle = Tone(arpNote, t) * arpEnv * 0.025f;

                // A soft synthesized kick on beats 1 and 3; a filtered noise clap on 2 and 4.
                float kick = 0f;
                if (beatIndex % 4 == 0 || beatIndex % 4 == 2)
                {
                    float k = beatTime;
                    float kEnv = Mathf.Exp(-k * 18f);
                    float kPhase = twoPi * (85f * k - 24f * k * k);
                    kick = Mathf.Sin(kPhase) * kEnv * 0.085f;
                }
                float snare = 0f;
                if (beatIndex % 4 == 1 || beatIndex % 4 == 3)
                    snare = Noise(i, 17) * Mathf.Exp(-beatTime * 34f) * 0.022f;
                float hat = Noise(i, 71) * Mathf.Exp(-eighthTime * 65f) * 0.010f;
                float sample = Mathf.Clamp(pad + bass + pluck + sparkle + kick + snare + hat, -0.8f, 0.8f);
                float width = Mathf.Sin(twoPi * 0.19f * t) * 0.035f;
                data[i * 2] = sample * (0.97f - width);
                data[i * 2 + 1] = sample * (0.97f + width);
            }

            AudioClip clip = AudioClip.Create("Orbit Pop - 4 Bar Loop", frames, 2, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(int index, int salt)
        {
            unchecked
            {
                uint x = (uint)(index + 1) * 747796405u + (uint)salt * 2891336453u;
                x = (x >> (int)((x >> 28) + 4)) ^ x;
                x *= 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0x00ffffff) / 8388607.5f - 1f;
            }
        }

        private static float Tone(int midi, float time)
        {
            return Mathf.Sin(2f * Mathf.PI * MidiFrequencies[Mathf.Clamp(midi, 0, MidiFrequencies.Length - 1)] * time);
        }

        private static float[] BuildMidiFrequencies()
        {
            float[] frequencies = new float[128];
            for (int i = 0; i < frequencies.Length; i++) frequencies[i] = 440f * Mathf.Pow(2f, (i - 69) / 12f);
            return frequencies;
        }

        private static AudioClip CreateSweep(string name, float startHz, float endHz, float seconds, float gain)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float x = i / (float)count;
                phase += 2f * Mathf.PI * Mathf.Lerp(startHz, endHz, x) / SampleRate;
                data[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * x) * gain;
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreateTwoTone(string name, float firstHz, float secondHz, float seconds)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[count];
            int split = count / 2;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                bool second = i >= split;
                float x = second ? (i - split) / (float)(count - split) : i / (float)split;
                phase += 2f * Mathf.PI * (second ? secondHz : firstHz) / SampleRate;
                data[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * x) * (second ? 0.32f : 0.25f);
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreateArpeggio(string name, int[] notes, float seconds)
        {
            int count = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[count];
            float noteLength = seconds / notes.Length;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float local = t % noteLength;
                int note = notes[Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / noteLength))];
                float env = Mathf.Exp(-local * 5f) * Mathf.Min(1f, local / 0.008f) * Mathf.Min(1f, (seconds - t) / 0.035f);
                float tone = Tone(note, t) + 0.24f * Tone(note + 12, t) + 0.08f * Tone(note + 19, t);
                data[i] = tone * env * 0.28f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip CreatePurchaseChime()
        {
            const float seconds = 0.46f;
            int count = Mathf.RoundToInt(SampleRate * seconds);
            float[] data = new float[count];
            int[] notes = { 76, 81, 85, 88 };
            float[] starts = { 0f, 0.075f, 0.15f, 0.235f };
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float local = t - starts[n];
                    if (local < 0f) continue;
                    float freq = MidiFrequencies[notes[n]];
                    float env = Mathf.Exp(-local * 11f) * Mathf.Min(1f, local / 0.004f) * Mathf.Min(1f, (seconds - t) / 0.035f);
                    float bell = Mathf.Sin(2f * Mathf.PI * freq * local)
                        + 0.28f * Mathf.Sin(2f * Mathf.PI * freq * 2.76f * local)
                        + 0.10f * Mathf.Sin(2f * Mathf.PI * freq * 5.4f * local);
                    float click = Noise(i, 901 + n * 73) * Mathf.Exp(-local * 95f) * 0.035f;
                    sample += (bell * 0.11f + click) * env;
                }
                data[i] = Mathf.Clamp(sample, -0.8f, 0.8f);
            }
            return MakeClip("Shop Purchase - Coin Chime", data);
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
