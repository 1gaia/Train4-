using UnityEngine;

namespace LineFour.Horror
{
    internal sealed class HorrorCreature
    {
        internal enum Behavior { Waiting, Patrolling, Heard, Investigating, Chasing, Searching, Returning }
        readonly Transform model, service;
        readonly LayerMask blockers;
        readonly Vector3[] waypoints;
        readonly int[][] edges =
        {
            new[] {1}, new[] {0, 2, 4}, new[] {1, 3}, new[] {2, 7},
            new[] {1, 5}, new[] {4, 6}, new[] {5, 7}, new[] {6, 3}
        };
        readonly int[] route = new int[8];
        readonly int[] queue = new int[8];
        readonly int[] came = new int[8];
        Vector3 lastEvidence;
        int patrolIndex, targetNode, routeCount, routeIndex;
        float age, senseClock, pause, attention, replan;
        internal Behavior State { get; private set; }
        internal Vector3 Position => model.position;
        internal bool Visible => model.gameObject.activeSelf;
        internal bool Dangerous => State == Behavior.Chasing || State == Behavior.Investigating;
        internal bool Caught { get; private set; }

        internal HorrorCreature(Transform model, Transform service, LayerMask blockers)
        {
            this.model = model;
            this.service = service;
            this.blockers = blockers;
            waypoints = new[]
            {
                Point(5.3f, -116), Point(5.1f, -101), Point(5.08f, -78), Point(5.08f, -51),
                Point(8.5f, -101), Point(11.5f, -101), Point(11.5f, -78), Point(11.5f, -51)
            };
            Reset();
        }

        Vector3 Point(float x, float z) => service.TransformPoint(new Vector3(x, 1.16f, z));

        internal void Reset()
        {
            model.SetPositionAndRotation(waypoints[0], service.rotation);
            model.gameObject.SetActive(false);
            State = Behavior.Waiting;
            Caught = false;
            age = senseClock = pause = attention = replan = 0;
            routeCount = routeIndex = 0;
            targetNode = -1;
            patrolIndex = 1;
        }

        internal void Wake()
        {
            if (State != Behavior.Waiting) return;
            model.gameObject.SetActive(true);
            State = Behavior.Patrolling;
            Plan(patrolIndex);
        }

        internal void Tick(float dt, HorrorPlayer player, bool active, bool sheltered)
        {
            if (!active || Caught) return;
            age += dt;
            if (State == Behavior.Waiting)
            {
                if (age > 27 && !sheltered) Wake();
                return;
            }
            senseClock -= dt;
            replan -= dt;
            pause = Mathf.Max(0, pause - dt);
            Vector3 target = player.Position;
            Vector3 eye = Position + Vector3.up * 1.55f;
            target.y += .95f;
            float gap = Vector3.Distance(eye, target);
            bool direct = false;
            if (!sheltered && gap < 24)
            {
                bool close = gap < 3.2f;
                bool field = Vector3.Dot(model.forward, (target - eye).normalized) > .45f;
                float sight = player.Flashlight ? 23 : player.Crouching ? 6.8f : 12.5f;
                direct = (close || field || State == Behavior.Chasing) && gap < sight && Clear(eye, target);
            }
            if (senseClock <= 0)
            {
                senseClock = .18f;
                if (direct)
                {
                    attention = 4f;
                    lastEvidence = player.Position;
                    State = Behavior.Chasing;
                    pause = 0;
                }
                else if (!sheltered && player.Noise > .2f && gap < 2 + player.Noise * 13 &&
                    (gap < 4 || Clear(eye, target)))
                {
                    lastEvidence = player.Position;
                    attention = 4.3f;
                    if (State != Behavior.Chasing && State != Behavior.Investigating)
                    {
                        State = Behavior.Heard;
                        pause = .5f;
                    }
                }
            }
            if (gap < 1.05f && !sheltered && direct) { Caught = true; return; }
            if (State == Behavior.Heard)
            {
                if (pause > 0) return;
                State = Behavior.Investigating;
                Plan(Closest(lastEvidence));
            }
            if (State == Behavior.Chasing && !direct)
            {
                attention -= dt;
                if (attention <= 0 || sheltered)
                {
                    State = Behavior.Searching;
                    pause = 3.5f;
                    Plan(Closest(lastEvidence));
                }
            }

            if (direct && !sheltered)
            {
                Move(lastEvidence, 3.2f, dt);
                return;
            }
            if (State == Behavior.Chasing && replan < 0)
            {
                replan = .65f;
                Plan(Closest(lastEvidence));
            }
            if (routeIndex < routeCount)
            {
                Vector3 step = waypoints[route[routeIndex]];
                if ((step - Position).sqrMagnitude < .22f) routeIndex++;
                else Move(step, State == Behavior.Patrolling ? 1.05f : 1.52f, dt);
                return;
            }
            if (State == Behavior.Investigating)
            {
                State = Behavior.Searching;
                pause = 3.7f;
                return;
            }
            if (pause > 0) return;
            if (State == Behavior.Searching)
            {
                State = Behavior.Returning;
                Plan(1);
                return;
            }
            State = Behavior.Patrolling;
            patrolIndex = patrolIndex == 3 ? 6 : patrolIndex == 6 ? 1 : 3;
            Plan(patrolIndex);
        }

        bool Clear(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from, to, blockers, QueryTriggerInteraction.Ignore);

        void Move(Vector3 target, float metersPerSecond, float dt)
        {
            target.y = waypoints[0].y;
            Vector3 difference = target - Position;
            if (difference.sqrMagnitude < .001f) return;
            Vector3 direction = difference.normalized;
            float step = Mathf.Min(difference.magnitude, metersPerSecond * dt);
            Vector3 center = Position + Vector3.up * .66f;
            if (Physics.SphereCast(center, .22f, direction, out var hit, step,
                blockers, QueryTriggerInteraction.Ignore)) step = Mathf.Max(0, hit.distance - .016f);
            model.position += direction * step;
            model.rotation = Quaternion.RotateTowards(model.rotation, Quaternion.LookRotation(direction), dt * 185);
        }

        int Closest(Vector3 position)
        {
            int best = 0;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < waypoints.Length; i++)
            {
                float current = (waypoints[i] - position).sqrMagnitude;
                if (current >= distance) continue;
                best = i;
                distance = current;
            }
            return best;
        }

        void Plan(int goal)
        {
            if (goal == targetNode && routeIndex < routeCount) return;
            int start = Closest(Position);
            routeCount = routeIndex = 0;
            targetNode = goal;
            for (int i = 0; i < came.Length; i++) came[i] = -1;
            came[start] = start;
            int head = 0, count = 1;
            queue[0] = start;
            while (head < count && came[goal] < 0)
            {
                int node = queue[head++];
                foreach (int next in edges[node])
                {
                    if (came[next] >= 0) continue;
                    came[next] = node;
                    queue[count++] = next;
                }
            }
            for (int node = goal; node != start && node >= 0; node = came[node]) route[routeCount++] = node;
            for (int i = 0; i < routeCount / 2; i++)
                (route[i], route[routeCount - 1 - i]) = (route[routeCount - 1 - i], route[i]);
        }
    }
}

