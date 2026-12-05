using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Kfitsa3D
{
    /// On launch: asks GitHub for the latest release; if it is newer than this build, offers the download
    /// for this platform (APK on Android, zip on Windows, tar.gz on Linux). The browser build is always current.
    public class UpdateChecker : MonoBehaviour
    {
        public const string Repo = "israelb014/kfitsa-gdola-3d";
        [Serializable] class Asset { public string name; public string browser_download_url; }
        [Serializable] class Release { public string tag_name; public string html_url; public bool draft; public bool prerelease; public Asset[] assets; }

        public static string LatestVersion { get; private set; }
        string url; bool offered;

        public static void Create()
        {
#if !UNITY_WEBGL
            var go = new GameObject("UpdateChecker"); DontDestroyOnLoad(go); go.AddComponent<UpdateChecker>();
#endif
        }

        IEnumerator Start()
        {
            if (Game.AutoTest) yield break;
            yield return new WaitForSecondsRealtime(1.5f);
            using var req = UnityWebRequest.Get($"https://api.github.com/repos/{Repo}/releases/latest");
            req.SetRequestHeader("Accept", "application/vnd.github+json");
            req.timeout = 10;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            Release r;
            try { r = JsonUtility.FromJson<Release>(req.downloadHandler.text); } catch { yield break; }
            if (r == null || string.IsNullOrEmpty(r.tag_name) || r.draft) yield break;
            LatestVersion = r.tag_name.TrimStart('v', 'V');
            if (Compare(LatestVersion, Application.version) <= 0) yield break;
            if (Game.Save.settings.skippedVersion == LatestVersion) yield break;
            url = r.html_url;
            string want = Application.platform == RuntimePlatform.Android ? ".apk" : Application.platform == RuntimePlatform.WindowsPlayer ? "windows" : Application.platform == RuntimePlatform.LinuxPlayer ? "linux" : "";
            if (r.assets != null && want != "")
                foreach (var a in r.assets) if (a.name.ToLowerInvariant().Contains(want)) { url = a.browser_download_url; break; }
            // offer in the main menu (never in the middle of a jump)
            while (SceneManager.GetActiveScene().name != Game.MenuScene || UIRoot.I == null) yield return new WaitForSecondsRealtime(1);
            yield return new WaitForSecondsRealtime(.8f);
            if (offered) yield break;
            offered = true;
            UIRoot.I.Menus.ShowUpdate(LatestVersion, url);
            Game.Save.settings.skippedVersion = LatestVersion;   // ask once per version
            Game.Save.Write();
        }

        /// Semantic version compare: "0.2.0" > "0.1.10" > "0.1.9".
        public static int Compare(string a, string b)
        {
            var pa = a.Split('.', '-'); var pb = b.Split('.', '-');
            for (int i = 0; i < Mathf.Max(pa.Length, pb.Length); i++)
            {
                int x = i < pa.Length && int.TryParse(pa[i], out var xa) ? xa : 0;
                int y = i < pb.Length && int.TryParse(pb[i], out var yb) ? yb : 0;
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }
    }
}
