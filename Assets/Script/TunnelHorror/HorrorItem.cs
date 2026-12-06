using UnityEngine;

namespace LineFour.Horror
{
    public sealed class HorrorItem : ScriptableObject
    {
        public ItemKind kind;
        public string label;
        [TextArea] public string description;
    }
}
