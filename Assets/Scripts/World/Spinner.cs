using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Slowly rotating / bobbing decoration (stars on display, pickups).
    public class Spinner : MonoBehaviour
    {
        public float degPerSec = 90, bob = .15f, bobSpeed = 2f;
        Vector3 basePos; float phase;
        void Start() { basePos = transform.localPosition; phase = Random.value * 6.28f; }
        void Update()
        {
            transform.Rotate(0, degPerSec * Time.deltaTime, 0, Space.World);
            if (bob > 0) transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * bobSpeed + phase) * bob;
        }
    }
}
