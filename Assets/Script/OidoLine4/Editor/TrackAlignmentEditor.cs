using UnityEditor;
using UnityEngine;
using System.Linq;

namespace LineFour.Oido.EditorTools
{
    [CustomEditor(typeof(TrackAlignment))]
    sealed class TrackAlignmentEditor : Editor
    {
        Vector3[] railLines;
        Vector3[] sleeperLines;
        bool editInScene;
        int selectedKnot = -1;
        int section;
        static readonly string[] Sections = RouteSchedule.Names.Take(RouteSchedule.Names.Length - 1)
            .Select((name, i) => name + " → " + RouteSchedule.Names[i + 1]).ToArray();

        void OnEnable()
        {
            if(RouteScenePreview.Enabled)section=RouteScenePreview.Section;
            SceneView.duringSceneGui += DrawPreview;
            Undo.undoRedoPerformed += Refresh;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawPreview;
            Undo.undoRedoPerformed -= Refresh;
        }

        public override void OnInspectorGUI()
        {
            if(RouteScenePreview.Enabled&&section!=RouteScenePreview.Section){section=RouteScenePreview.Section;railLines=sleeperLines=null;}
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (DrawDefaultInspector()) Refresh();
                if (GUILayout.Toggle(editInScene, "Edit route in Scene view", "Button") != editInScene)
                {
                    editInScene = !editInScene;
                    Refresh();
                }
                if (!editInScene) return;
                int selected = EditorGUILayout.Popup("Section", section, Sections);
                if (selected != section)
                {
                    section = selected;
                    if(RouteScenePreview.Enabled)RouteScenePreview.SetSection(section);
                    Refresh();
                }
                if (GUILayout.Button("선로 전방 보기"))
                {
                    var view = SceneView.lastActiveSceneView;
                    if (view)
                    {
                        var path=((TrackAlignment)target).Build();
                        var frame=path.Frame(RouteSchedule.Stops[section]+38);
                        var focus = RouteScenePreview.Enabled?frame.Point(0,2.9f):new Vector3(0,2.9f,RouteSchedule.Stops[section]+38);
                        view.in2DMode = false;
                        view.LookAt(focus,RouteScenePreview.Enabled?frame.Rotation:Quaternion.identity,18,false);
                    }
                }
                if (GUILayout.Button("Frame selected section"))
                {
                    var path = ((TrackAlignment)target).Build();
                    float from = path.TravelAt(RouteSchedule.Stops[section]);
                    float to = path.TravelAt(RouteSchedule.Stops[section + 1]);
                    var bounds = new Bounds(path.AtTravel(from).Position, Vector3.one);
                    for (float s = from + 10; s < to; s += 10)
                        bounds.Encapsulate(path.AtTravel(s).Position);
                    bounds.Encapsulate(path.AtTravel(to).Position);
                    var view = SceneView.lastActiveSceneView;
                    if (view)
                    {
                        Vector3 direction = path.AtTravel(to).Position - path.AtTravel(from).Position;
                        float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg - 25;
                        view.in2DMode = false;
                        view.LookAt(bounds.center, Quaternion.Euler(30, yaw, 0),
                            Mathf.Max(bounds.size.x, bounds.size.z) * .69f, false);
                    }
                }
            }
        }

        void Refresh()
        {
            railLines = sleeperLines = null;
            CurveRoute.ResetPath();
            if(RouteScenePreview.Enabled)RouteScenePreview.Invalidate();
            SceneView.RepaintAll();
        }

        void DrawPreview(SceneView view)
        {
            if (!editInScene || EditorApplication.isPlayingOrWillChangePlaymode || !target) return;
            serializedObject.Update();
            var knots = serializedObject.FindProperty("knots");
            if (knots.arraySize < 2) return;
            if (railLines == null) BuildPreview(((TrackAlignment)target).Build());

            Handles.color = new Color(.25f, .72f, 1f);
            Handles.DrawLines(railLines);
            Handles.color = new Color(.8f, .58f, .32f);
            Handles.DrawLines(sleeperLines);
            if (section != 0) return;
            Vector3 start = knots.GetArrayElementAtIndex(0).vector3Value;
            Handles.color = Color.white;
            for (int i = 1; i < knots.arraySize; i++)
            {
                var knot = knots.GetArrayElementAtIndex(i);
                Vector3 point = knot.vector3Value - start;
                if (i != selectedKnot)
                {
                    float size = HandleUtility.GetHandleSize(point) * .042f;
                    if (Handles.Button(point, Quaternion.identity, size, size, Handles.DotHandleCap)) selectedKnot = i;
                    continue;
                }
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(point, Quaternion.identity);
                if (EditorGUI.EndChangeCheck()) knot.vector3Value = moved + start;
            }
            if (serializedObject.ApplyModifiedProperties()) Refresh();
        }

        void BuildPreview(TrackPath path)
        {
            float start = path.TravelAt(RouteSchedule.Stops[section]);
            float end = path.TravelAt(RouteSchedule.Stops[section + 1]);
            int steps = Mathf.CeilToInt((end - start) / 2);
            railLines = new Vector3[steps * 8];
            int line = 0;
            TrackFrame previous = path.AtTravel(start);
            for (int i = 1; i <= steps; i++)
            {
                TrackFrame next = path.AtTravel(Mathf.Lerp(start, end, (float)i / steps));
                for (int track = 0; track < 2; track++)
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = track * TrackPath.ParallelOffset + side * TrackMesh.RailCenter;
                    railLines[line++] = previous.Point(x, TrackMesh.RailTop);
                    railLines[line++] = next.Point(x, TrackMesh.RailTop);
                }
                previous = next;
            }
            TrackMesh.SleeperRange(path, start, end, false, out int first, out int last);
            TrackMesh.SleeperRange(path, start, end, true, out int secondFirst, out int secondLast);
            sleeperLines = new Vector3[(last - first + secondLast - secondFirst) * 2];
            line = 0;
            for (int track = 0; track < 2; track++)
            {
                bool parallel = track == 1;
                for (int i = parallel ? secondFirst : first; i < (parallel ? secondLast : last); i++)
                {
                    TrackFrame frame = path.AtTravel(i * path.SleeperSpacing, parallel);
                    sleeperLines[line++] = frame.Point(-TrackMesh.SleeperWidth * .5f, TrackMesh.RailSeat);
                    sleeperLines[line++] = frame.Point(TrackMesh.SleeperWidth * .5f, TrackMesh.RailSeat);
                }
            }
        }
    }
}
