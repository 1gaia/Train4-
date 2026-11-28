using System;
using UnityEngine;

namespace LineFour.Oido.EditorTools
{
    /// <summary>
    /// Adds only Ansan's upper crossing concourse, its two stairs, and platform supports.
    /// KRIC confirms a 2F concourse above 1F platforms. All dimensions here are game
    /// approximations, not surveyed station dimensions; 7.2 m is a game clearance choice.
    /// The caller retains the original platform/canopy/PSD and existing brick entrance.
    /// </summary>
    public static class AnsanUpperConcourse
    {
        const int Concrete = 0, TealSteel = 1, Cladding = 2, Glass = 4, Roof = 5;
        // Slot 3 is reserved for the existing brick hall; this mesh adds no new hall.
        const float PlatformTop = 1.265f;
        const float Floor = 7.2f, SlabBottom = 6.9f;
        const float Left = -11f, Right = 16.3f, Middle = 2.65f;
        const float StairWidth = 2.1f, DoorHalfWidth = 1.2f;
        const float GlassBottom = 7.44f, Eave = 10.29f, Ridge = 10.51f;
        const int StepCount = 35;

        public static Mesh Build(float stop, float[] platformCenters)
        {
            if (!Finite(stop)) throw new ArgumentOutOfRangeException(nameof(stop));
            if (platformCenters == null || platformCenters.Length != 2)
                throw new ArgumentException("Ansan needs exactly two platform centres.", nameof(platformCenters));
            float[] centers = (float[])platformCenters.Clone();
            Array.Sort(centers);
            foreach (float x in centers)
            {
                if (!Finite(x) || x - DoorHalfWidth <= Left || x + DoorHalfWidth >= Right)
                    throw new ArgumentException("Platform centres must leave room for the stairs inside the concourse.", nameof(platformCenters));
                // Concrete columns must never stand on the protected track centres.
                if (Mathf.Abs(x) < .7f || Mathf.Abs(x - 5.3f) < .7f)
                    throw new ArgumentException("A platform support would enter a track centre's clearance.", nameof(platformCenters));
            }
            if (centers[1] - centers[0] <= DoorHalfWidth * 2f)
                throw new ArgumentException("The two stair openings overlap.", nameof(platformCenters));

            var g = new StationStructureMesh();
            float front = stop - 106.7f, back = stop - 96.5f, middleZ = (front + back) * .5f;
            float span = Right - Left, depth = back - front;

            g.Box(new Vector3(Middle, (Floor + SlabBottom) * .5f, middleZ), new Vector3(span, Floor - SlabBottom, depth), Concrete);
            // Slender fascia closes the slab edge; no change to the platform or rails.
            foreach (float z in new[] { front, back })
                g.Box(new Vector3(Middle, Floor - .10f, z), new Vector3(span + .08f, .20f, .12f), Cladding);
            foreach (float x in new[] { Left, Right })
                g.Box(new Vector3(x, Floor - .10f, middleZ), new Vector3(.12f, .20f, depth), Cladding);

            foreach (float z in new[] { front + 1.25f, back - 1.25f })
            {
                // These two transverse H girders bear on the four platform columns.
                g.IBeam(new Vector3(Left, 6.67f, z), new Vector3(Right, 6.67f, z), .30f, .46f, .022f, .030f, TealSteel);
                foreach (float x in centers)
                {
                    g.Cylinder(new Vector3(x, PlatformTop, z), new Vector3(x, SlabBottom, z), .27f, Concrete);
                    g.Box(new Vector3(x, PlatformTop + .07f, z), new Vector3(.78f, .14f, .78f), Concrete);
                    g.Box(new Vector3(x, SlabBottom - .06f, z), new Vector3(.72f, .12f, .72f), Concrete);
                }
            }
            foreach (float x in new[] { Left + .18f, Right - .18f })
                g.IBeam(new Vector3(x, 6.74f, front), new Vector3(x, 6.74f, back), .22f, .32f, .018f, .024f, TealSteel);

            foreach (float x in centers) Stairs(g, x, stop - 117.1f, front);

            // Continuous glass sheets are overlaid with mullions, rather than split
            // into many small translucent boxes. Only the two stair doorways interrupt
            // the front wall. The existing exterior brick building stays with the caller.
            BackWall(g, front, back);
            float start = Left;
            foreach (float x in centers)
            {
                FrontWall(g, start, x - DoorHalfWidth, front);
                float transomBottom = Floor + 2.45f;
                g.Box(new Vector3(x, (transomBottom + Eave) * .5f, front),
                    new Vector3(DoorHalfWidth * 2f, Eave - transomBottom, .035f), Glass);
                foreach (float jamb in new[] { x - DoorHalfWidth, x + DoorHalfWidth })
                    Mullion(g, new Vector3(jamb, Floor, front), new Vector3(jamb, Eave, front));
                g.IBeam(new Vector3(x - DoorHalfWidth, transomBottom, front), new Vector3(x + DoorHalfWidth, transomBottom, front),
                    .075f, .10f, .012f, .014f, TealSteel);
                start = x + DoorHalfWidth;
            }
            FrontWall(g, start, Right, front);
            g.IBeam(new Vector3(Left, Eave, front), new Vector3(Right, Eave, front), .16f, .20f, .016f, .020f, TealSteel);

            foreach (float x in new[] { Left, Right })
            {
                g.Box(new Vector3(x, Floor + .12f, middleZ), new Vector3(.16f, .24f, depth), Cladding);
                g.Box(new Vector3(x, (GlassBottom + Eave) * .5f, middleZ), new Vector3(.035f, Eave - GlassBottom, depth), Glass);
                g.Gusset(new Vector3(x, Eave, front), new Vector3(x, Ridge, middleZ), new Vector3(x, Eave, back), .035f, Glass);
                g.Beam(new Vector3(x, GlassBottom, front), new Vector3(x, GlassBottom, back), .055f, .06f, TealSteel);
                int bays = Mathf.CeilToInt(depth / 3.2f);
                for (int i = 1; i < bays; i++)
                {
                    float z = Mathf.Lerp(front, back, i / (float)bays);
                    Mullion(g, new Vector3(x, GlassBottom, z), new Vector3(x, Eave, z));
                }
                foreach (float z in new[] { front, back })
                {
                    g.Cylinder(new Vector3(x, Floor, z), new Vector3(x, Eave, z), .065f, TealSteel);
                    g.Box(new Vector3(x, Floor + .025f, z), new Vector3(.24f, .05f, .24f), TealSteel);
                }
            }

            // Shallow metal roof: two uninterrupted slopes, supported by real H rafters.
            // The roof pitch, steel sections and support spacing are visual approximations.
            foreach (float x in new[] { Left, centers[0], centers[1], Right })
            {
                g.IBeam(new Vector3(x, Eave - .025f, front), new Vector3(x, Ridge - .025f, middleZ), .13f, .18f, .012f, .016f, TealSteel);
                g.IBeam(new Vector3(x, Ridge - .025f, middleZ), new Vector3(x, Eave - .025f, back), .13f, .18f, .012f, .016f, TealSteel);
            }
            const float overhang = .30f;
            float slope = (Ridge - Eave) / (depth * .5f);
            float outerEave = Eave - slope * overhang;
            g.Beam(new Vector3(Middle, outerEave + .10f, front - overhang), new Vector3(Middle, Ridge + .10f, middleZ), span + overhang * 2f, .12f, Roof);
            g.Beam(new Vector3(Middle, Ridge + .10f, middleZ), new Vector3(Middle, outerEave + .10f, back + overhang), span + overhang * 2f, .12f, Roof);
            return g.Build("Ansan upper crossing concourse | game approximation");
        }

        static void Stairs(StationStructureMesh g, float x, float lowerZ, float upperZ)
        {
            float rise = (Floor - PlatformTop) / StepCount;
            float run = (upperZ - lowerZ) / StepCount;
            // Both flights stay inside source openings stop-117.24..stop-106.449.
            // All 35 risers are identical; the last tread is flush with the upper floor.
            for (int step = 0; step < StepCount; step++)
            {
                float top = PlatformTop + (step + 1) * rise;
                float z = lowerZ + (step + .5f) * run;
                g.Box(new Vector3(x, top - rise * .5f, z), new Vector3(StairWidth, rise, run + .004f), Concrete);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float edge = x + side * (StairWidth * .5f + .065f);
                g.IBeam(new Vector3(edge, PlatformTop - .12f, lowerZ), new Vector3(edge, Floor - .12f, upperZ),
                    .10f, .24f, .012f, .016f, TealSteel);
                g.Cylinder(new Vector3(edge, PlatformTop + 1f, lowerZ), new Vector3(edge, Floor + 1f, upperZ), .027f, TealSteel, 8);
                g.Cylinder(new Vector3(edge, PlatformTop + .48f, lowerZ), new Vector3(edge, Floor + .48f, upperZ), .018f, TealSteel, 8);
                for (int step = 0; step <= StepCount; step += 5)
                {
                    float t = step / (float)StepCount;
                    float z = Mathf.Lerp(lowerZ, upperZ, t), y = Mathf.Lerp(PlatformTop, Floor, t);
                    g.Cylinder(new Vector3(edge, y - .08f, z), new Vector3(edge, y + 1f, z), .022f, TealSteel, 8);
                }
            }
        }

        static void FrontWall(StationStructureMesh g, float fromX, float toX, float z)
        {
            if (toX - fromX < .02f) return;
            float x = (fromX + toX) * .5f, width = toX - fromX;
            g.Box(new Vector3(x, Floor + .12f, z), new Vector3(width, .24f, .16f), Cladding);
            g.Box(new Vector3(x, (GlassBottom + Eave) * .5f, z), new Vector3(width, Eave - GlassBottom, .035f), Glass);
            g.Beam(new Vector3(fromX, GlassBottom, z), new Vector3(toX, GlassBottom, z), .055f, .06f, TealSteel);
            int bays = Mathf.CeilToInt(width / 3.2f);
            for (int i = 1; i < bays; i++)
            {
                float postX = Mathf.Lerp(fromX, toX, i / (float)bays);
                Mullion(g, new Vector3(postX, GlassBottom, z), new Vector3(postX, Eave, z));
            }
        }

        static void BackWall(StationStructureMesh g, float front, float back)
        {
            float span = Right - Left;
            g.Box(new Vector3(Middle, Floor + .12f, back), new Vector3(span, .24f, .16f), Cladding);
            g.Box(new Vector3(Middle, (GlassBottom + Eave) * .5f, back), new Vector3(span, Eave - GlassBottom, .035f), Glass);
            g.Beam(new Vector3(Left, GlassBottom, back), new Vector3(Right, GlassBottom, back), .055f, .06f, TealSteel);
            g.IBeam(new Vector3(Left, Eave, back), new Vector3(Right, Eave, back), .16f, .20f, .016f, .020f, TealSteel);
            int bays = Mathf.CeilToInt(span / 3.2f);
            for (int i = 1; i < bays; i++)
            {
                float x = Mathf.Lerp(Left, Right, i / (float)bays);
                Mullion(g, new Vector3(x, GlassBottom, back), new Vector3(x, Eave, back));
            }
        }

        static void Mullion(StationStructureMesh g, Vector3 a, Vector3 b)
        {
            g.IBeam(a, b, .075f, .105f, .010f, .012f, TealSteel);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
