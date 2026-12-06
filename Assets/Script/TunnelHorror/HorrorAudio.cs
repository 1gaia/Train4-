using System;
using UnityEngine;
using UnityEngine.Audio;

namespace LineFour.Horror
{
    internal sealed class HorrorAudio : IDisposable
    {
        internal enum Cue { Vent, Drip, Relay, Step, Knock, Radio, Creature, Alarm, Confirm, Drone, MuffledVoice }
        readonly AudioMixerGroup[] groups = new AudioMixerGroup[8];
        readonly AudioSource[] voices = new AudioSource[8];
        readonly AudioClip[] cues = new AudioClip[11];
        readonly GameObject root;
        readonly AudioSource train, ambience, music;
        readonly AudioClip speech;
        int next;
        float ambienceClock = 8;

        internal HorrorAudio(Transform parent, HorrorChapterSettings settings)
        {
            root = new GameObject("Horror spatial audio");
            root.transform.SetParent(parent, false);
            if (settings.mixer)
                foreach (HorrorBus bus in Enum.GetValues(typeof(HorrorBus)))
                {
                    foreach (var group in settings.mixer.FindMatchingGroups(bus.ToString()))
                        if (group.name == bus.ToString()) { groups[(int)bus] = group; break; }
                }
            for (int i = 0; i < cues.Length; i++) cues[i] = Build((Cue)i);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source("One shot " + i, HorrorBus.Environment, true);
            train = Source("Train movement", HorrorBus.Train, false);
            train.loop = true;
            train.clip = settings.trainLoop;
            train.volume = 0;
            if (train.clip) train.Play();
            ambience = Source("Ventilation", HorrorBus.Environment, true);
            ambience.loop = true;
            ambience.clip = cues[(int)Cue.Vent];
            ambience.volume = .13f;
            ambience.Play();
            music = Source("Tonal bed", HorrorBus.Music, false);
            music.loop = true;
            music.clip = cues[(int)Cue.Drone];
            music.volume = .04f;
            music.Play();
            speech = settings.strangeVoice;
        }

        AudioSource Source(string name, HorrorBus bus, bool spatial)
        {
            var obj = new GameObject(name, typeof(AudioSource));
            obj.transform.SetParent(root.transform, false);
            var source = obj.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1 : 0;
            source.outputAudioMixerGroup = groups[(int)bus];
            source.minDistance = 2;
            source.maxDistance = 35;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            return source;
        }

        internal void Advance(float dt, float speed, Vector3 camera, Vector3 maintenance, bool inTunnel, bool danger)
        {
            train.volume = Mathf.Clamp01(speed / 15) * (inTunnel ? .13f : .22f);
            train.pitch = Mathf.Lerp(.76f, 1.13f, Mathf.Clamp01(speed / 13));
            ambience.transform.position = maintenance;
            music.volume = Mathf.MoveTowards(music.volume, danger ? .21f : .05f, .13f * dt);
            ambienceClock -= dt;
            if (ambienceClock > 0) return;
            ambienceClock = UnityEngine.Random.Range(10, 19);
            Vector3 point = camera + new Vector3(UnityEngine.Random.Range(-5f, 5f), -.4f,
                UnityEngine.Random.Range(-13f, 13f));
            Play(Cue.Drip, point, HorrorBus.Environment, .20f, true);
        }

        internal void Play(Cue cue, Vector3 point, HorrorBus bus, float volume, bool spatial) =>
            PlayClip(cues[(int)cue], point, bus, volume, spatial);

        internal void Voice(Vector3 at) =>
            PlayClip(speech ? speech : cues[(int)Cue.MuffledVoice], at, HorrorBus.Voice, .37f, true);

        void PlayClip(AudioClip clip, Vector3 point, HorrorBus bus, float volume, bool spatial)
        {
            var source = voices[next++ % voices.Length];
            if (next >= 40000) next = 0;
            source.Stop();
            source.outputAudioMixerGroup = groups[(int)bus];
            source.transform.position = point;
            source.spatialBlend = spatial ? 1 : 0;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(.95f, 1.045f);
            source.clip = clip;
            source.Play();
        }

        static AudioClip Build(Cue cue)
        {
            const int rate = 22050;
            float seconds = cue switch
            {
                Cue.Vent or Cue.Drone => 4, Cue.Knock or Cue.Drip => 1.4f,
                Cue.Creature or Cue.MuffledVoice => 2.2f,
                Cue.Radio or Cue.Alarm => 1.1f, _ => .34f
            };
            int count = Mathf.RoundToInt(rate * seconds);
            var data = new float[count];
            var rng = new System.Random(8171 + (int)cue);
            float smooth = 0, grain = 0;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float noise = (float)rng.NextDouble() * 2 - 1;
                smooth = .94f * smooth + .06f * noise;
                grain = .57f * grain + .43f * noise;
                float edge = Mathf.Min(1, Mathf.Min(t * 20, (seconds - t) * 17));
                float Wave(float frequency) => Mathf.Sin(2 * Mathf.PI * frequency * t);
                float signal = cue switch
                {
                    Cue.Vent => Wave(48) * .11f + Wave(96) * .024f + smooth * .32f,
                    Cue.Drone => (Wave(39) * .14f + Wave(55) * .08f) * (.68f + .32f * Wave(.5f)),
                    Cue.Drip => (Mathf.Sin(2 * Mathf.PI * (430 * t + 130 * t * t)) * .39f + smooth * .1f) * Mathf.Exp(-13 * t),
                    Cue.Step => (grain * .56f + Wave(83) * .26f) * Mathf.Exp(-21 * t),
                    Cue.Knock => (Wave(213) * .32f + Wave(377) * .12f + grain * .2f) * Mathf.Exp(-5.5f * t),
                    Cue.Radio => .28f * grain * Mathf.Pow(Mathf.Abs(Wave(4.45f)), 1.7f),
                    Cue.Creature => (Wave(57) * .21f + smooth * .42f) * (.55f + .45f * Wave(1.3f)),
                    Cue.MuffledVoice => (Wave(183) * .09f + Wave(239) * .055f + grain * .21f) * Mathf.Pow(Mathf.Abs(Wave(2.5f)), 3),
                    Cue.Alarm => (Wave(460) + .45f * Wave(610)) * .20f * Mathf.Max(0, Wave(2.5f)),
                    Cue.Confirm => Wave(792) * .28f * Mathf.Exp(-8 * t),
                    _ => (grain * .57f + Wave(127) * .24f) * Mathf.Exp(-16 * t)
                };
                data[i] = Mathf.Clamp(edge * signal, -1, 1);
            }
            var clip = AudioClip.Create(cue.ToString(), data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
            foreach (var clip in cues) UnityEngine.Object.Destroy(clip);
        }
    }
}
