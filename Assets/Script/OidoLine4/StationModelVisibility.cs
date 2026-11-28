using UnityEngine;

namespace LineFour.Oido
{
    [DisallowMultipleComponent]
    public sealed class StationModelVisibility : MonoBehaviour
    {
        [SerializeField] GameObject model;
        [SerializeField] int station;
        Line4Drive drive;
        float previousDistance = float.PositiveInfinity;

        void Start()
        {
            drive = FindAnyObjectByType<Line4Drive>();
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!drive || !model || station < 0 || station >= RouteSchedule.Stops.Length) return;
            var path = CurveRoute.Path;
            float distance = path.TravelAt(drive.run.Distance);
            if (Mathf.Abs(distance - previousDistance) < 10) return;
            previousDistance = distance;
            float stationDistance = path.TravelAt(RouteSchedule.Stops[station]);
            bool visible = Mathf.Abs(distance - stationDistance) <= drive.cabCamera.farClipPlane + 280;
            if (model.activeSelf != visible) model.SetActive(visible);
        }
    }
}
