using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Kinematic platform following waypoints (or spinning). Players standing on it are carried via Delta / YawDelta.
    [DefaultExecutionOrder(-100)]
    public class MovingPlatform : MonoBehaviour
    {
        public Vector3[] points = { Vector3.zero, new Vector3(0, 0, 6) };   // local offsets from start
        public float speed = 2.5f;
        public float pause = .6f;
        public float spinDegPerSec;
        public bool waitForPlayer;
        public Vector3 Delta { get; private set; }
        public float YawDelta { get; private set; }
        public Vector3 Velocity { get; private set; }
        [System.NonSerialized] public bool PlayerOn;
        Vector3 origin; int target = 1; float wait; bool started;

        void Start() { origin = transform.position; started = !waitForPlayer; }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 before = transform.position;
            if (PlayerOn) started = true;
            PlayerOn = false;
            if (started && points.Length > 1)
            {
                if (wait > 0) wait -= dt;
                else
                {
                    Vector3 goal = origin + points[target];
                    transform.position = Vector3.MoveTowards(transform.position, goal, speed * dt);
                    if ((transform.position - goal).sqrMagnitude < 1e-5f) { target = (target + 1) % points.Length; wait = pause; }
                }
            }
            YawDelta = spinDegPerSec * dt;
            if (YawDelta != 0) transform.Rotate(0, YawDelta, 0, Space.World);
            Delta = transform.position - before;
            Velocity = dt > 0 ? Delta / dt : Vector3.zero;
        }
    }
}
