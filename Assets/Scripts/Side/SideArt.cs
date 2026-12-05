using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D.Side
{
    /// Everything the runtime builds levels from, loaded from Resources/Side (prepared by EditorTools.SideSetup).
    public static class SideArt
    {
        static readonly Dictionary<string, Object> cache = new Dictionary<string, Object>();
        static T Get<T>(string path) where T : Object
        {
            if (cache.TryGetValue(path, out var o)) return (T)o;
            var r = Resources.Load<T>("Side/" + path);
            if (!r) Debug.LogWarning("SideArt missing: " + path);
            cache[path] = r; return r;
        }

        public static Material Mat(string name) => Get<Material>("Materials/" + name);
        public static GameObject Prefab(string name) => Get<GameObject>("Prefabs/" + name);
        public static Texture2D Tex(string name) => Get<Texture2D>("Textures/" + name);
        public static AudioClip Clip(string name) => Get<AudioClip>("Audio/" + name);

        public static GameObject Spawn(string prefab, Transform parent, Vector3 pos, float scale = 1, float yaw = 0)
        {
            var p = Prefab(prefab);
            if (!p) { var g = new GameObject(prefab + " (missing)"); g.transform.SetParent(parent, false); g.transform.position = pos; return g; }
            var o = Object.Instantiate(p, parent);
            o.transform.position = pos; o.transform.rotation = Quaternion.Euler(0, yaw, 0); o.transform.localScale = Vector3.one * scale;
            o.name = prefab;
            return o;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, bool shadows = true)
        {
            var o = new GameObject(name);
            o.transform.SetParent(parent, false); o.transform.position = pos;
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return o;
        }

        public static readonly string[] Grass = { "Grass_Common_Short", "Grass_Wispy_Short", "Grass_Common_Tall", "Clover_1", "Clover_2" };
        public static readonly string[] Flowers = { "Flower_3_Group", "Flower_4_Group", "Flower_3_Group" };
        public static readonly string[] Bushes = { "Bush_Common", "Bush_Common_Flowers", "Fern_1", "Plant_1", "Plant_7" };
        public static readonly string[] Trees = { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5", "Pine_1", "Pine_3" };
        public static readonly string[] Rocks = { "Rock_Medium_1", "Rock_Medium_2", "Pebble_Round_1", "Pebble_Round_3", "Mushroom_Common" };
    }
}
