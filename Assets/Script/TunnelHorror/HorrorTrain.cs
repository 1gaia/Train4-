using System;
using System.Linq;
using LineFour.Oido;
using UnityEngine;

namespace LineFour.Horror
{
    internal sealed class TrainCondition
    {
        internal float Power { get; private set; } = 1;
        internal bool Fault { get; private set; }
        internal bool Radio { get; set; } = true;
        internal bool Doors { get; set; }
        internal bool EmergencyLight => Fault || Power < .33f;
        internal float CabinLevel => EmergencyLight ? .25f : Mathf.Lerp(.4f, 1, Power);
        internal bool CanMove => !Fault && !Doors && Power > .14f;

        internal void Fail() { Fault = true; Radio = false; Power = .26f; }
        internal void Repair() { Fault = false; Radio = true; Power = .88f; }
        internal void SetPower(float value) => Power = Mathf.Clamp01(value);
        internal void Restore(float power, bool fault)
        {
            Fault = fault;
            Radio = !fault;
            Power = Mathf.Clamp01(power);
            Doors = false;
        }
    }

    public sealed class HorrorTrain : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer[] doors;
        [SerializeField] int[] doorShapes;
        [SerializeField] float cabEyeZ = -2.04f;
        internal const float FloorHeight = 1.21f;
        internal const float ExitZ = -8.135f;

        sealed class Car
        {
            internal LODGroup lod;
            internal Vector3 restPosition;
            internal Quaternion restRotation, direction;
        }
        Car[] cars;
        float doorWeight;
        Light cabin, headlight;
        Light[] saloonLights;
        int litCar = -2;
        internal Vector3 CabEye => new Vector3(.36f, 2.89f, cabEyeZ);
        internal float CabDoor => -3.1f;
        internal float Back => cars[^1].restPosition.z - 8.7f;
        internal float Distance { get; private set; }
        internal float Speed { get; private set; }
        internal bool DoorClear => doorWeight >= 96;
        internal TrainCondition Condition { get; } = new TrainCondition();

        public void Configure(SkinnedMeshRenderer[] doorMeshes, int[] shapes, float eyeZ)
        { doors = doorMeshes; doorShapes = shapes; cabEyeZ = eyeZ - .16f; }

        internal void Prepare()
        {
            cars = GetComponentsInChildren<LODGroup>(true)
                .Select(lod => new Car { lod = lod, restPosition = transform.InverseTransformPoint(lod.transform.position),
                    restRotation = Quaternion.Inverse(transform.rotation) * lod.transform.rotation })
                .OrderByDescending(car => car.restPosition.z).ToArray();
            if (cars.Length < 2) throw new InvalidOperationException("The source train is missing its car LOD groups.");
            saloonLights = new Light[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                var light = MakeLamp("Saloon lighting", LightType.Point, 10.4f, new Color(.56f, .72f, .98f));
                light.transform.position = car.lod.transform.position + Vector3.up * (3.16f - car.restPosition.y);
                light.transform.SetParent(car.lod.transform, true);
                light.enabled = false;
                saloonLights[i] = light;
            }
            foreach (var car in cars)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var wall = new GameObject("Body side collision", typeof(BoxCollider));
                    wall.transform.SetPositionAndRotation(car.lod.transform.position +
                        new Vector3(side * 1.50f, 1.84f - car.restPosition.y, 0), Quaternion.identity);
                    wall.transform.SetParent(car.lod.transform, true);
                    wall.GetComponent<BoxCollider>().size = new Vector3(.12f, 2.54f, 19.65f);
                }
            }
            foreach (var serviceConsole in GetComponentsInChildren<MeshRenderer>(true))
                if (serviceConsole.name.StartsWith("Console_", StringComparison.Ordinal))
                    serviceConsole.transform.SetParent((serviceConsole.name.Contains("4954") ? cars[^1] : cars[0]).lod.transform, true);
            cabin = MakeLamp("Cab light", LightType.Point, 8, new Color(.64f, .79f, 1));
            headlight = MakeLamp("Beam ahead", LightType.Spot, 83, new Color(.82f, .90f, 1));
            headlight.spotAngle = 59;
            headlight.innerSpotAngle = 31;
        }

        Light MakeLamp(string title, LightType type, float range, Color color)
        {
            var obj = new GameObject(title, typeof(Light));
            obj.transform.SetParent(transform, false);
            var light = obj.GetComponent<Light>();
            light.type = type;
            light.color = color;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        internal void SetDistance(HorrorLine line, float distance, float speed = 0)
        {
            Distance = distance;
            Speed = speed;
            Place(line);
        }

        internal void Tick(HorrorLine line, float dt, bool power, bool brake, bool emergency, float cap, float limit, bool dock)
        {
            float previous = Speed;
            const float normalMaximum = LineFour.Oido.RunState.MaxSpeed;
            float acceleration = emergency ? -2.15f : brake || !Condition.CanMove ? -1.23f :
                power ? Mathf.Lerp(1.02f, .48f, Speed / normalMaximum) : -.09f;
            Speed = Mathf.Clamp(Speed + acceleration * dt, 0, cap);
            if (dock)
            {
                float remaining = Mathf.Max(0, limit - Distance);
                float target = Mathf.Sqrt(2 * 1.08f * remaining);
                Speed = Mathf.Min(Speed, target);
                if (remaining < 1.1f && Speed < 1.6f) Speed = Mathf.Min(1.4f, Mathf.Max(Speed, .85f));
            }
            float next = Mathf.Min(limit, Distance + (previous + Speed) * .5f * dt);
            if (next >= limit) Speed = 0;
            if (next != Distance) { Distance = next; Place(line); }
        }

        void Place(HorrorLine line)
        {
            const float bogies = 6.55f;
            foreach (var car in cars)
            {
                float center = Distance + car.restPosition.z;
                Vector3 front = line.At(center + bogies).Point(car.restPosition.x, car.restPosition.y);
                Vector3 rear = line.At(center - bogies).Point(car.restPosition.x, car.restPosition.y);
                car.direction = Quaternion.LookRotation(front - rear);
                car.lod.transform.SetPositionAndRotation((front + rear) * .5f, car.direction * car.restRotation);
            }
            var cab = CabinPose(new Vector3(.32f, 3.12f, cabEyeZ));
            cabin.transform.position = cab.position;
            var nose = line.At(Distance + .18f);
            headlight.transform.SetPositionAndRotation(nose.Point(0, 2.55f), nose.Rotation * Quaternion.Euler(5, 0, 0));
        }

        internal Pose CabinPose(Vector3 position)
        {
            // Blend only around vestibules so car boundaries do not create camera snaps on curves.
            for (int i = 1; i < cars.Length; i++)
            {
                var a = cars[i - 1];
                var b = cars[i];
                float middle = (a.restPosition.z + b.restPosition.z) * .5f;
                if (position.z > middle + 1) return PoseOn(a, position);
                if (position.z >= middle - 1)
                {
                    var before = PoseOn(a, position);
                    var after = PoseOn(b, position);
                    float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(middle + 1, middle - 1, position.z));
                    return new Pose(Vector3.Lerp(before.position, after.position, t),
                        Quaternion.Slerp(before.rotation, after.rotation, t));
                }
            }
            return PoseOn(cars[^1], position);
        }

        static Pose PoseOn(Car car, Vector3 position) =>
            new Pose(car.lod.transform.position + car.direction * (position - car.restPosition), car.direction);

        internal void SetViewingCar(float cabinZ, bool walking)
        {
            int closest = -1;
            if (walking)
            {
                float distance = float.PositiveInfinity;
                for (int i = 0; i < cars.Length; i++)
                {
                    float candidate = Mathf.Abs(cars[i].restPosition.z - cabinZ);
                    if (candidate >= distance) continue;
                    closest = i;
                    distance = candidate;
                }
            }
            if (closest == litCar) return;
            litCar = closest;
            for (int i = 0; i < cars.Length; i++)
            {
                bool close = walking && Mathf.Abs(i - closest) <= 1;
                cars[i].lod.ForceLOD(close ? 0 : -1);
                saloonLights[i].enabled = close;
            }
        }

        internal void StepDoors(float dt, bool phantom)
        {
            float desired = (Condition.Doors || (phantom && Speed < .04f)) ? 100 : 0;
            float weight = Mathf.MoveTowards(doorWeight, desired, 62 * dt);
            if (weight == doorWeight) return;
            doorWeight = weight;
            for (int i = 0; i < doors.Length; i++)
                doors[i].SetBlendShapeWeight(1 - doorShapes[i], weight);
        }

        internal void SetLighting(float effect)
        {
            cabin.intensity = Condition.CabinLevel * .9f * effect;
            cabin.color = Condition.EmergencyLight ? new Color(.81f, .15f, .085f) : new Color(.64f, .79f, 1);
            headlight.intensity = Mathf.Max(.48f, Condition.Power * 3.7f) * effect;
            foreach (var lamp in saloonLights)
            {
                if (!lamp.enabled) continue;
                lamp.color = Condition.EmergencyLight ? new Color(.94f, .27f, .10f) : new Color(.56f, .72f, .98f);
                lamp.intensity = Condition.CabinLevel * 1.7f * effect;
            }
        }
    }
}
