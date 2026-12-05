using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LineFour.Oido.EditorTools
{
    [InitializeOnLoad]
    internal static class BlenderUpgradeReview
    {
        const string State = "Line4.BlenderUpgradeReview";
        static Line4Drive drive;
        static int station, stage, frame;
        static PlatformScreenDoors[] doors;
        static BlenderUpgradeManifest source;

        static BlenderUpgradeReview() => EditorApplication.update += Tick;

        internal static void Begin()
        {
            station = stage = frame = 0;
            drive = null;
            SessionState.SetBool(State, true);
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(State, false) || !EditorApplication.isPlaying || Time.frameCount < 35 || Time.frameCount - frame < 8) return;
            try
            {
                if (!drive)
                {
                    source = JsonUtility.FromJson<BlenderUpgradeManifest>(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/BlenderUpgrade/RouteChain.json").text);
                    drive = UnityEngine.Object.FindAnyObjectByType<Line4Drive>();
                    if (!drive) throw new InvalidDataException("Line4Drive did not start.");
                    var atmosphere = drive.GetComponent<RouteAtmosphere>();
                    atmosphere.enabled = false;
                    atmosphere.Apply(150, RouteWeather.Clear, 30);
                    var bindings = new SerializedObject(drive).FindProperty("screenDoors");
                    doors = new PlatformScreenDoors[source.stations.Length];
                    for (int i = 0; i < doors.Length; i++)
                    {
                        doors[i] = (PlatformScreenDoors)bindings.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (!doors[i] || !doors[i].isActiveAndEnabled || doors[i].name != source.stations[i].name + "Station" ||
                            doors[i].transform.root.name != BlenderUpgradeSetup.RootName)
                            throw new InvalidDataException("Wrong active screen door binding at stop " + i);
                    }
                }
                var path = CurveRoute.Path;
                if (stage == 0)
                {
                    Place(RouteSchedule.Stops[station]);
                    stage = 1;
                }
                else if (stage == 1)
                {
                    var door = doors[station];
                    var leaves = new SerializedObject(door).FindProperty("frontLeaves");
                    var leaf = (Transform)leaves.GetArrayElementAtIndex(0).objectReferenceValue;
                    var here = leaf.position;
                    drive.run.Service();
                    if (!drive.run.Doors) throw new InvalidDataException("Cannot service stop " + station);
                    // Verify motion along the installed platform while the drive updates vehicle doors.
                    SessionState.SetFloat(State + ".Leaf", Vector3.Dot(here, path.Frame(RouteSchedule.Stops[station]).Rotation * Vector3.forward));
                    stage = 2;
                }
                else
                {
                    if (drive.run.DoorTravel < .15f) return;
                    int shift = source.stations[station].right ? 1 : 0;
                    for (int i = 0; i < drive.doorCars.Length; i++)
                    {
                        int selected = shift == 1 ? 1 - drive.platformShapes[i] : drive.platformShapes[i];
                        if (drive.doorCars[i].GetBlendShapeWeight(selected) <= 0 || drive.doorCars[i].GetBlendShapeWeight(1 - selected) != 0)
                            throw new InvalidDataException("Train opened the opposite platform side at stop " + station);
                    }
                    var door = doors[station];
                    var leaf = (Transform)new SerializedObject(door).FindProperty("frontLeaves").GetArrayElementAtIndex(0).objectReferenceValue;
                    float motion = Vector3.Dot(leaf.position, path.Frame(RouteSchedule.Stops[station]).Rotation * Vector3.forward) - SessionState.GetFloat(State + ".Leaf", 0);
                    if (motion < .02f || motion > .89f) throw new InvalidDataException("Supplied platform doors did not open at " + station);
                    var target = source.stations[station];
                    float platformSide = target.right ? 1 : -1;
                    Shoot(path, path.TravelAt(RouteSchedule.Stops[station]), target.name, -platformSide);
                    File.AppendAllText(BlenderUpgradeSetup.Report, $"PASS Play {target.name}: train and source station doors opened on the correct side.\n");
                    station++;
                    if (station == source.stations.Length)
                    {
                        var curve = drive.GetComponent<CurveRoute>();
                        float seam = path.GeneratedTrackStart;
                        curve.ShowTrack(path.SourceAt(seam), 200);
                        var first = curve.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Track chunk 0");
                        if (Vector3.Distance(first.transform.position, path.AtTravel(seam).Position) > .003f)
                            throw new InvalidDataException("Generated track entered BlenderUpgrade coverage.");
                        Shoot(path, seam, source.stations[^1].name + "Join", -1);
                        File.AppendAllText(BlenderUpgradeSetup.Report, "PASS Play: first generated rail chunk begins beyond the imported route.\n");
                        End(false);
                        return;
                    }
                    stage = 0;
                }
                frame = Time.frameCount;
            }
            catch (Exception error)
            {
                File.AppendAllText(BlenderUpgradeSetup.Report, error + Environment.NewLine);
                Debug.LogException(error);
                End(true);
            }
        }

        static void Place(float stop)
        {
            if (station == 0) drive.BeginRun();
            drive.run.Distance = stop;
            drive.run.Speed = 0;
            drive.run.Target = station;
            drive.run.Served = station - 1;
            drive.run.Missed = false;
            drive.run.Phase = DoorPhase.Closed;
            drive.run.DoorTravel = drive.run.Dwell = 0;
        }

        static void Shoot(TrackPath path, float at, string stationName, float side)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = drive.cabCamera;
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var pose = (camera.transform.position, camera.transform.rotation);
            var target = new RenderTexture(1440, 810, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                var eye = path.AtTravel(at - 30).Point(side * 12, 8);
                var aim = path.AtTravel(at + 10).Point(2, 1);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes($"Library/BlenderUpgrade/{stationName}.png", image.EncodeToPNG());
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

        static void End(bool failed)
        {
            SessionState.EraseBool(State);
            if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
            else EditorApplication.isPlaying = false;
        }
    }
}
