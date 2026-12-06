using UnityEngine;

namespace LineFour.Horror
{
    public sealed class HorrorEvent : ScriptableObject
    {
        public string label;
        public HorrorEffect effect;
        [Range(0, 1)] public float probability = .35f;
        [Min(0)] public float startDistance, endDistance = 3000, earliestSecond, cooldown = 60;
        [Range(1, 5)] public int intensity = 1;
        [Range(1, 25)] public float duration = 5;
        public bool repeat;
        public bool requiresStopped;
        public bool exploringOnly;
        [TextArea] public string message;
    }

    internal sealed class HorrorEventManager
    {
        readonly HorrorEvent[] definitions;
        readonly bool[] played;
        readonly System.Random random;
        float nextDraw, nextAllowed, activeUntil;
        internal int PlayedMask { get; private set; }
        internal HorrorEvent Active { get; private set; }

        internal HorrorEventManager(HorrorEvent[] definitions, int seed)
        {
            this.definitions = definitions;
            played = new bool[definitions.Length];
            random = new System.Random(seed);
        }

        internal void Restore(int mask, float time)
        {
            PlayedMask = mask;
            System.Array.Clear(played, 0, played.Length);
            for (int i = 0; i < Mathf.Min(definitions.Length, 31); i++)
                played[i] = (mask & (1 << i)) != 0;
            Active = null;
            nextDraw = nextAllowed = time + 20;
        }

        internal HorrorEvent Tick(float time, float distance, bool stopped, bool exploring)
        {
            if (Active && time < activeUntil) return null;
            Active = null;
            if (time < nextAllowed || time < nextDraw) return null;
            nextDraw = time + 8 + (float)random.NextDouble() * 6;
            float tension = Mathf.Lerp(.40f, 1, Mathf.InverseLerp(0, 480, time));
            int first = random.Next(definitions.Length);
            for (int offset = 0; offset < definitions.Length; offset++)
            {
                int i = (first + offset) % definitions.Length;
                var item = definitions[i];
                if ((played[i] && !item.repeat) || distance < item.startDistance || distance >= item.endDistance ||
                    time < item.earliestSecond || (item.requiresStopped && !stopped) ||
                    (item.exploringOnly && !exploring) || (item.intensity >= 4 && time < 82) ||
                    random.NextDouble() >= item.probability * tension) continue;
                return Begin(i, time);
            }
            return null;
        }

        internal HorrorEvent Force(int i, float time)
        {
            return i >= 0 && i < definitions.Length ? Begin(i, time) : null;
        }

        HorrorEvent Begin(int i, float time)
        {
            Active = definitions[i];
            played[i] = true;
            if (i < 31) PlayedMask |= 1 << i;
            activeUntil = time + Active.duration;
            nextAllowed = activeUntil + Mathf.Max(22, Active.cooldown);
            return Active;
        }
    }
}
