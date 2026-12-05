using UnityEngine;

namespace Kfitsa3D
{
    /// Main-menu backdrop: the hero idles and waves now and then, the camera drifts slowly.
    public class MenuScene : MonoBehaviour
    {
        public Animator hero;
        public Transform cam;
        Vector3 basePos; Quaternion baseRot; float waveT = 2.5f;

        void Start()
        {
            if (cam) { basePos = cam.position; baseRot = cam.rotation; }
            Haptics.SetLightBar(new Color(.2f, .85f, .45f));
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (cam)
            {
                cam.position = basePos + new Vector3(Mathf.Sin(t * .23f) * .25f, Mathf.Sin(t * .31f) * .08f, Mathf.Sin(t * .17f) * .12f);
                cam.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * .27f) * .6f, Mathf.Sin(t * .19f) * 1.2f, 0);
            }
            if (!hero) return;
            waveT -= Time.unscaledDeltaTime;
            if (waveT <= 0)
            {
                waveT = Random.Range(7f, 11f);
                hero.CrossFadeInFixedTime(Random.value < .5f ? "Wave" : "Dance", .25f);
                Invoke(nameof(BackToIdle), 3.2f);
            }
        }

        void BackToIdle() { if (hero) hero.CrossFadeInFixedTime("Locomotion", .35f); }
    }
}
