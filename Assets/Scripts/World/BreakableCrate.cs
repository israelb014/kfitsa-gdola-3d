using System.Collections;
using UnityEngine;

namespace Kfitsa3D
{
    /// Crate that breaks by punch, dive, ground pound, or stomp from above; drops coins.
    public class BreakableCrate : MonoBehaviour, IPunchable, IGroundPoundable, IHeadBonkable
    {
        public int coins = 3;
        public GameObject coinPrefab;
        public string revealStar;          // optional star id to reveal
        bool broken;
        public void OnPunch(PlayerController p, Vector3 dir) => Break();
        public void OnGroundPound(PlayerController p) => Break();
        public void OnHeadBonk(PlayerController p) => Break();
        public void Break()
        {
            if (broken) return; broken = true;
            AudioManager.PlayAt("breakable_crate", transform.position, 1f);
            FX.Poof(transform.position + Vector3.up * .6f, new Color(.85f, .65f, .4f));
            FX.Sparks(transform.position + Vector3.up * .6f, new Color(.9f, .7f, .4f), 14);
            CameraRig.Shake(.1f);
            for (int i = 0; i < coins && coinPrefab; i++)
            {
                var c = Instantiate(coinPrefab, transform.position + Vector3.up * .8f, Quaternion.identity).GetComponent<Coin>();
                float a = i * Mathf.PI * 2 / Mathf.Max(1, coins);
                c.Launch(new Vector3(Mathf.Cos(a) * 3f, 9f, Mathf.Sin(a) * 3f));
            }
            if (!string.IsNullOrEmpty(revealStar)) foreach (var s in Object.FindObjectsByType<BigStar>(FindObjectsInactive.Include)) if (s.id == revealStar) s.Reveal();
            Destroy(gameObject);
        }
    }
}
