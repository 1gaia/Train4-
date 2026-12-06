using UnityEngine;

namespace LineFour.Horror
{
    public enum InteractionKind { Seat, Exit, Board, Door, Light, Locker, Controls, Radio, Monitor, Pickup, Recorder }

    public interface IHorrorInteractable
    {
        string Prompt { get; }
        bool TryInteract(HorrorChapter chapter);
    }

    public sealed class HorrorInteractable : MonoBehaviour, IHorrorInteractable
    {
        public InteractionKind kind;
        public string label;
        public HorrorItem item;
        public Transform movingPart;
        public Light lamp;
        [Min(0)] public float angle = 99;
        public bool locked;
        bool open;
        float fraction;
        Quaternion closed;

        public string Prompt => kind == InteractionKind.Door ? (open ? "문 닫기" : label) : label;
        public bool Open => open;

        void Awake()
        {
            if (movingPart) closed = movingPart.localRotation;
        }

        public bool TryInteract(HorrorChapter chapter) => chapter.Interact(this);

        internal void Switch()
        {
            open = !open;
            if (lamp) lamp.enabled = !lamp.enabled;
            if (movingPart) enabled = true;
        }

        internal void SetOpen(bool value)
        {
            open = value;
            fraction = open ? 1 : 0;
            if (movingPart) movingPart.localRotation = closed * Quaternion.Euler(0, angle * fraction, 0);
        }

        void Update()
        {
            if (!movingPart) return;
            float target = open ? 1 : 0;
            if (fraction == target) return;
            fraction = Mathf.MoveTowards(fraction, target, Time.deltaTime * 1.55f);
            movingPart.localRotation = closed * Quaternion.Euler(0, angle * Mathf.SmoothStep(0, 1, fraction), 0);
        }
    }
}
