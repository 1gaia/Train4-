using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LineFour.Horror
{
    internal enum ChapterStage { Approach, Search, Repair, Escape, Complete }
    public enum TunnelUse { Straight, GentleCurve, TightCurve, DoubleTrack, SingleTrack, Wide, Junction,
        Walkway, Refuge, Maintenance, ClosedPlatform, Flooded, DeadEnd }
    public enum HorrorEffect { Flicker, PhantomStation, Silhouette, Footsteps, PowerDip, Radio,
        Door, ChangedTunnel }
    public enum ItemKind { Lamp, Battery, Radio, Relay, Key, Record }
    public enum HorrorBus { Master, Train, Environment, Horror, Creature, Voice, UI, Music }

    public static class HorrorLayers
    {
        public const int Interactable = 8;
        public const int Player = 9;
    }

    [Serializable]
    public sealed class TunnelSegment
    {
        public TunnelUse use;
        [Min(48)] public float length = 96;
        [Range(-65, 65)] public float turnDegrees;
        [Range(4.5f, 17)] public float halfWidth = 5.8f;
        public bool secondTrack;
    }

    internal sealed class HorrorInput : IDisposable
    {
        readonly InputActionMap cab = new InputActionMap("Cab");
        readonly InputActionMap foot = new InputActionMap("OnFoot");
        internal readonly InputAction Power, Brake, Emergency, CabLook, CabUse, Stand;
        internal readonly InputAction Move, Look, Run, Crouch, Lamp, Use, Select, UseSlot;
        internal HorrorInput()
        {
            Power = cab.AddAction("Power", binding: "<Keyboard>/w");
            Brake = cab.AddAction("Brake", binding: "<Keyboard>/s");
            Emergency = cab.AddAction("EmergencyBrake", binding: "<Keyboard>/space");
            CabLook = cab.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            CabUse = cab.AddAction("Interact", binding: "<Keyboard>/e");
            Stand = cab.AddAction("Stand", binding: "<Keyboard>/c");
            Move = foot.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Look = foot.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            Run = foot.AddAction("Run", binding: "<Keyboard>/leftShift");
            Crouch = foot.AddAction("Crouch", binding: "<Keyboard>/leftCtrl");
            Lamp = foot.AddAction("Flashlight", binding: "<Keyboard>/f");
            Use = foot.AddAction("Interact", binding: "<Keyboard>/e");
            UseSlot = foot.AddAction("Use selected item", binding: "<Keyboard>/q");
            Select = foot.AddAction("Slot", InputActionType.Value, "<Mouse>/scroll/y");
        }

        internal bool CabEnabled => cab.enabled;
        internal bool FootEnabled => foot.enabled;

        internal void Mode(bool? seated)
        {
            if (seated == null || !seated.Value) cab.Disable();
            if (seated == null || seated.Value) foot.Disable();
            if (seated == true && !cab.enabled) cab.Enable();
            if (seated == false && !foot.enabled) foot.Enable();
        }

        public void Dispose() { cab.Dispose(); foot.Dispose(); }
    }

    internal sealed class Inventory
    {
        internal const int Capacity = 6;
        readonly List<HorrorItem> items = new List<HorrorItem>(Capacity);
        internal IList<HorrorItem> Items => items;
        internal int Selected { get; private set; }
        internal HorrorItem Current => items.Count == 0 ? null : items[Selected];
        internal bool Has(ItemKind kind) => items.Exists(item => item.kind == kind);

        internal bool Add(HorrorItem item)
        {
            if (!item || items.Count == Capacity || Has(item.kind)) return false;
            items.Add(item);
            return true;
        }

        internal bool Consume(ItemKind kind)
        {
            int i = items.FindIndex(item => item.kind == kind);
            if (i < 0) return false;
            items.RemoveAt(i);
            Selected = Mathf.Clamp(Selected, 0, Mathf.Max(0, items.Count - 1));
            return true;
        }

        internal void Select(int slot) => Selected = Mathf.Clamp(slot, 0, Mathf.Max(0, items.Count - 1));
        internal void Reset() { items.Clear(); Selected = 0; }
    }
}
