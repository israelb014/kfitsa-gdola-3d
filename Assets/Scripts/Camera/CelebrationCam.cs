using Unity.Cinemachine;
using UnityEngine;

namespace Kfitsa3D
{
    /// Close-up camera for the big-star celebration and boss intro (raises its Cinemachine priority while active).
    public class CelebrationCam : MonoBehaviour
    {
        public static CelebrationCam I { get; private set; }
        public CinemachineCamera vcam;
        Transform target; float t; bool on;

        void Awake() { I = this; if (vcam) vcam.Priority = 0; }

        public void Begin(Transform who, float distance = 3.6f, float height = 1.3f)
        {
            target = who; on = true; t = 0;
            Vector3 f = who.forward; f.y = 0; f.Normalize();
            transform.position = who.position + f * distance + Vector3.up * height + Vector3.Cross(Vector3.up, f) * .8f;
            transform.LookAt(who.position + Vector3.up * 1.4f);
            if (vcam) vcam.Priority = 50;
        }

        public void Look(Vector3 from, Vector3 at)
        {
            target = null; on = true; transform.position = from; transform.LookAt(at);
            if (vcam) vcam.Priority = 50;
        }

        public void End() { on = false; if (vcam) vcam.Priority = 0; }

        void LateUpdate()
        {
            if (!on || !target) return;
            t += Time.deltaTime;
            // slow orbit around the hero
            Vector3 c = target.position + Vector3.up * 1.4f;
            Vector3 off = transform.position - c;
            off = Quaternion.Euler(0, 14 * Time.deltaTime, 0) * off;
            transform.position = c + off;
            transform.LookAt(c);
        }
    }
}
