using UnityEngine;
using UnityEngine.Audio;

namespace LineFour.Horror
{
    public sealed class HorrorChapterSettings : ScriptableObject
    {
        public TunnelSegment[] sections;
        public HorrorEvent[] events;
        public HorrorItem[] items;
        public HorrorTrain trainPrefab;
        public GameObject creaturePrefab, servicePrefabricated;
        public Material lining, darkConcrete, rail, bed, sleeper, cable, lightHousing, emergencyGlass, sign;
        public AudioMixer mixer;
        public AudioClip trainLoop, strangeVoice;
        [Min(0)] public float stopDistance = 1025;
        [Min(0)] public float endDistance = 2495;
        public LayerMask obstructionMask = 1;
        public LayerMask interactionMask = 1 << HorrorLayers.Interactable;
        public bool liveSave = true;

        internal HorrorItem Item(ItemKind kind)
        {
            foreach (var item in items) if (item.kind == kind) return item;
            return null;
        }
    }
}
