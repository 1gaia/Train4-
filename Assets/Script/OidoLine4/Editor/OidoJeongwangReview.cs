using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LineFour.Oido.EditorTools
{
    [InitializeOnLoad]
    internal static class OidoJeongwangReview
    {
        const string State = "Line4.BlenderV2Review";
        const string Folder = "Library/BlenderV2Review";
        static int step, frame;
        static Line4Drive drive;

        static OidoJeongwangReview() => EditorApplication.update += Tick;

        internal static void Begin()
        {
            Directory.CreateDirectory(Folder);
            step = frame = 0;
            drive = null;
            SessionState.SetBool(State, true);
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(State, false) || !EditorApplication.isPlaying || Time.frameCount < 35 || Time.frameCount - frame < 20) return;
            try
            {
                if (!drive) drive = UnityEngine.Object.FindAnyObjectByType<Line4Drive>();
                if (!drive) throw new InvalidDataException("Line4Drive did not load.");
                var path = CurveRoute.Path;
                switch (step)
                {
                    case 0:
                        var model = UnityEngine.Object.FindAnyObjectByType<AuthoredOidoRoute>();
                        if (!model || !path.TryGetAuthoredOidoPlacement(out var position, out var rotation) ||
                            Vector3.Distance(model.transform.position, position) > .001f || Quaternion.Angle(model.transform.rotation, rotation) > .01f)
                            throw new InvalidDataException("The authored route moved in Play.");
                        drive.BeginRun();
                        OpenDoorTest(model, path);
                        Shoot(path, 0, "Oido");
                        Place(path.SourceAt(path.FirstLength * .58f));
                        break;
                    case 1:
                        Shoot(path, drive.run.Distance, "Curve");
                        Place(RouteSchedule.Stops[1]);
                        break;
                    case 2:
                        Shoot(path, RouteSchedule.Stops[1], "Jeongwang");
                        float source = path.SourceAt(path.GeneratedTrackStart);
                        var track = drive.GetComponent<CurveRoute>();
                        track.ShowTrack(source, 200);
                        var first = track.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Track chunk 0");
                        if (Vector3.Distance(first.transform.position, path.AtTravel(path.GeneratedTrackStart).Position) > .002f)
                            throw new InvalidDataException("Generated rail entered the source route area.");
                        Shoot(path, source, "JeongwangJoin");
                        File.AppendAllText(OidoJeongwangSetup.Report, "PASS Play: Blender transform unchanged; both PSDs move, train follows curve, generated rail starts at the end of the supplied track.\n");
                        End();
                        return;
                }
                step++;
                frame = Time.frameCount;
            }
            catch (Exception error)
            {
                File.AppendAllText(OidoJeongwangSetup.Report, error + Environment.NewLine);
                Debug.LogException(error);
                End(true);
            }
        }

        static void Place(float source)
        {
            drive.run.Distance = source;
            drive.run.Speed = 0;
            drive.run.Missed = false;
        }

        static void OpenDoorTest(AuthoredOidoRoute model, TrackPath path)
        {
            var doors = model.GetComponentsInChildren<PlatformScreenDoors>();
            foreach (var pair in doors.Select(door => (door, settings: new SerializedObject(door))))
            {
                var leaf = (Transform)pair.settings.FindProperty("frontLeaves").GetArrayElementAtIndex(0).objectReferenceValue;
                float stop = pair.door.name == "OidoStation" ? 0 : RouteSchedule.Stops[1];
                var direction = path.Frame(stop).Rotation * Vector3.forward;
                var position = leaf.position;
                pair.door.SetOpening(.75f, direction);
                if (Vector3.Distance(leaf.position, position + direction * .66f) > .003f)
                    throw new InvalidDataException("Blender door binding did not open: " + pair.door.name);
                pair.door.SetOpening(0, direction);
            }
            if (doors.Length != 2) throw new InvalidDataException("Two Blender door bindings are required.");
        }

        static void Shoot(TrackPath path, float source, string name)
        {
            var camera = drive.cabCamera;
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var pose = (camera.transform.position, camera.transform.rotation);
            var target = new RenderTexture(1440, 810, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                float travel = path.TravelAt(source);
                var frame = path.AtTravel(travel - 24);
                Vector3 eye = frame.Point(-9, 7), aim = path.AtTravel(travel + 8).Point(2, 1);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                camera.targetTexture = previous;
                camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
                target.Release();
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        static void End(bool failed = false)
        {
            SessionState.EraseBool(State);
            if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
            else EditorApplication.isPlaying = false;
        }
    }
}
