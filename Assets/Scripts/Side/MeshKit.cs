using System.Collections.Generic;
using UnityEngine;

namespace Kfitsa3D.Side
{
    /// Procedural meshes for the play line: soft rounded blocks and the terrain (box cells merged into chunks, with a
    /// bulging mossy lip along every top edge facing the camera). Vertex colours carry the earth/stone tint.
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// A box of the given size (centred) with rounded edges; each face gets a full 0..1 UV square.
        public static Mesh RoundedBox(float radius = .12f, int seg = 4) => RoundedBox(Vector3.one, radius, seg);

        public static Mesh RoundedBox(Vector3 size, float radius, int seg)
        {
            string key = $"rb{size}_{radius}_{seg}";
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3 e = size * .5f, ei = e - Vector3.one * radius;
            int res = seg * 2 + 4;
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in axes)
            {
                Vector3 u = Mathf.Abs(f.y) > .5f ? Vector3.right : Vector3.Cross(Vector3.up, f).normalized;
                Vector3 vv = Vector3.Cross(f, u);
                int start = v.Count;
                for (int j = 0; j <= res; j++)
                    for (int i = 0; i <= res; i++)
                    {
                        float a = i / (float)res, b = j / (float)res;
                        // spread samples so the rounded band gets enough of them
                        float sa = Spread(a), sb = Spread(b);
                        Vector3 p = Vector3.Scale(f * .5f + u * (sa - .5f) + vv * (sb - .5f), size);
                        Vector3 inner = new Vector3(Mathf.Clamp(p.x, -ei.x, ei.x), Mathf.Clamp(p.y, -ei.y, ei.y), Mathf.Clamp(p.z, -ei.z, ei.z));
                        Vector3 d = p - inner; Vector3 nn = d.sqrMagnitude > 1e-8f ? d.normalized : f;
                        v.Add(inner + nn * radius); n.Add(nn); uv.Add(new Vector2(sa, sb));
                    }
                for (int j = 0; j < res; j++)
                    for (int i = 0; i < res; i++)
                    {
                        int k = start + j * (res + 1) + i;
                        Vector3 p0 = v[k], p1 = v[k + res + 1], p2 = v[k + 1];
                        bool outward = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), f) > 0;
                        if (outward) { tri.Add(k); tri.Add(k + res + 1); tri.Add(k + 1); tri.Add(k + 1); tri.Add(k + res + 1); tri.Add(k + res + 2); }
                        else { tri.Add(k); tri.Add(k + 1); tri.Add(k + res + 1); tri.Add(k + 1); tri.Add(k + res + 2); tri.Add(k + res + 1); }
                    }
            }
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return cache[key] = m;
        }

        static float Spread(float t)
        {
            // more samples near the edges (where the rounding is)
            float k = t * 2 - 1;
            return (Mathf.Sign(k) * Mathf.Pow(Mathf.Abs(k), .65f) + 1) * .5f;
        }

        /// A flat-topped floating ledge (moving platforms, the magic path): a rounded slab, top at y = 0.
        public static Mesh Slab(float width, float height = .5f, float depth = 2.2f) => RoundedBox(new Vector3(width, height, depth), .16f, 4);

        public delegate bool CellTest(int c, int r);

        /// Terrain chunk: every solid cell in columns [c0,c1) is a box from zFront to zBack; faces between two solid cells
        /// are skipped. Exposed top edges at the front get a rounded, bumpy moss lip (green vertex colour).
        /// Ground cells as one mesh: front, top and open sides of each solid cell (faces between solid cells are skipped).
        /// Submesh 0 is the earth (front and sides, vertex-colour gradient by depth), submesh 1 the moss on top, which
        /// drapes over the front edge as a bumpy rounded lip. UVs are world-based so the textures tile seamlessly.
        public static Mesh Terrain(CellTest solid, int c0, int c1, int rows, float zFront, float zBack, Color earthTop, Color earthDeep,
                                   Color moss, bool lip, int seed)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>();
            var earthTri = new List<int>(); var mossTri = new List<int>();
            const float T = .5f;   // texture repeats every 2 tiles
            void Quad(List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Color ca, Color cb, Color cc, Color cd)
            {
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(nrm); n.Add(nrm); n.Add(nrm); n.Add(nrm);
                col.Add(ca); col.Add(cb); col.Add(cc); col.Add(cd);
                foreach (var p in new[] { a, b, c, d })
                    uv.Add(Mathf.Abs(nrm.y) > .5f ? new Vector2(p.x * T, p.z * T) : Mathf.Abs(nrm.x) > .5f ? new Vector2(p.z * T, p.y * T) : new Vector2(p.x * T, p.y * T));
                tri.Add(s); tri.Add(s + 1); tri.Add(s + 2); tri.Add(s); tri.Add(s + 2); tri.Add(s + 3);
            }
            int Depth(int c, int r) { int d = 0; while (d < 6 && solid(c, r + d + 1)) d++; return d; }
            Color Earth(int c, int r, float sub) { float k = Mathf.Clamp01((Depth(c, r) + sub) / 3.5f); var e = Color.Lerp(earthTop, earthDeep, k); e.a = 1; return e; }
            Color Moss(float x, float z) { float k = Mathf.PerlinNoise(x * .35f + seed, z * .5f) * .35f + .8f; var m = moss * k; m.a = 1; return m; }

            for (int c = c0; c < c1; c++)
                for (int r = 0; r < rows; r++)
                {
                    if (!solid(c, r)) continue;
                    bool up = solid(c, r + 1), dn = solid(c, r - 1), lf = solid(c - 1, r), rt = solid(c + 1, r);
                    Color top = Earth(c, r, 0), bot = Earth(c, r, 1);
                    float lipH = (!up && lip) ? .34f : 0;
                    Quad(earthTri, new Vector3(c, r, zFront), new Vector3(c, r + 1 - lipH, zFront), new Vector3(c + 1, r + 1 - lipH, zFront), new Vector3(c + 1, r, zFront), Vector3.back, bot, top, top, bot);
                    if (!up) Quad(lip ? mossTri : earthTri, new Vector3(c, r + 1, zFront + lipH), new Vector3(c, r + 1, zBack), new Vector3(c + 1, r + 1, zBack), new Vector3(c + 1, r + 1, zFront + lipH), Vector3.up,
                        Moss(c, zFront), Moss(c, zBack), Moss(c + 1, zBack), Moss(c + 1, zFront));
                    if (!dn) Quad(earthTri, new Vector3(c, r, zFront), new Vector3(c + 1, r, zFront), new Vector3(c + 1, r, zBack), new Vector3(c, r, zBack), Vector3.down, bot, bot, bot, bot);
                    if (!lf) Quad(earthTri, new Vector3(c, r, zBack), new Vector3(c, r + 1 - lipH, zBack), new Vector3(c, r + 1 - lipH, zFront), new Vector3(c, r, zFront), Vector3.left, bot, top, top, bot);
                    if (!rt) Quad(earthTri, new Vector3(c + 1, r, zFront), new Vector3(c + 1, r + 1 - lipH, zFront), new Vector3(c + 1, r + 1 - lipH, zBack), new Vector3(c + 1, r, zBack), Vector3.right, bot, top, top, bot);
                    if (!up && lip)
                    {
                        // side strips of moss on open ends, from the lip back to the rear edge
                        if (!lf) Quad(mossTri, new Vector3(c, r + 1 - lipH, zBack), new Vector3(c, r + 1, zBack), new Vector3(c, r + 1, zFront + lipH), new Vector3(c, r + 1 - lipH, zFront + lipH), Vector3.left, Moss(c, zBack) * .8f, Moss(c, zBack), Moss(c, zFront), Moss(c, zFront) * .8f);
                        if (!rt) Quad(mossTri, new Vector3(c + 1, r + 1 - lipH, zFront + lipH), new Vector3(c + 1, r + 1, zFront + lipH), new Vector3(c + 1, r + 1, zBack), new Vector3(c + 1, r + 1 - lipH, zBack), Vector3.right, Moss(c + 1, zFront) * .8f, Moss(c + 1, zFront), Moss(c + 1, zBack), Moss(c + 1, zBack) * .8f);
                        const int segs = 6, steps = 4;
                        for (int sx = 0; sx < steps; sx++)
                        {
                            float x0 = c + sx / (float)steps, x1 = c + (sx + 1) / (float)steps;
                            float b0 = Bump(x0, seed), b1 = Bump(x1, seed);
                            for (int k = 0; k < segs; k++)
                            {
                                float a0 = k / (float)segs * Mathf.PI * .5f, a1 = (k + 1) / (float)segs * Mathf.PI * .5f;
                                Vector3 P(float x, float a, float b) { float rr = lipH * (1.1f + b); return new Vector3(x, r + 1 - lipH + Mathf.Sin(a) * rr - (rr - lipH) * .3f, zFront + lipH - Mathf.Cos(a) * rr); }
                                Vector3 N(float a) => new Vector3(0, Mathf.Sin(a), -Mathf.Cos(a));
                                int s = v.Count;
                                v.Add(P(x0, a0, b0)); v.Add(P(x0, a1, b0)); v.Add(P(x1, a1, b1)); v.Add(P(x1, a0, b1));
                                n.Add(N(a0)); n.Add(N(a1)); n.Add(N(a1)); n.Add(N(a0));
                                Color m0 = Moss(x0, zFront) * Mathf.Lerp(.72f, 1, a0 / 1.57f), m1 = Moss(x0, zFront) * Mathf.Lerp(.72f, 1, a1 / 1.57f);
                                m0.a = m1.a = 1; col.Add(m0); col.Add(m1); col.Add(m1); col.Add(m0);
                                uv.Add(new Vector2(x0 * T, a0 * .25f)); uv.Add(new Vector2(x0 * T, a1 * .25f)); uv.Add(new Vector2(x1 * T, a1 * .25f)); uv.Add(new Vector2(x1 * T, a0 * .25f));
                                mossTri.Add(s); mossTri.Add(s + 1); mossTri.Add(s + 2); mossTri.Add(s); mossTri.Add(s + 2); mossTri.Add(s + 3);
                            }
                        }
                        if (!lf || solid(c - 1, r + 1)) LipCap(c, r, lipH, zFront, Moss(c, zFront), v, n, col, uv, mossTri, -1, Bump(c, seed));
                        if (!rt || solid(c + 1, r + 1)) LipCap(c + 1, r, lipH, zFront, Moss(c + 1, zFront), v, n, col, uv, mossTri, 1, Bump(c + 1, seed));
                    }
                }
            var m = new Mesh { name = "Terrain" + c0, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(col); m.SetUVs(0, uv);
            m.subMeshCount = 2; m.SetTriangles(earthTri, 0); m.SetTriangles(mossTri, 1);
            m.RecalculateBounds();
            return m;
        }

        static float Bump(float x, int seed) => (Mathf.PerlinNoise(x * 1.7f + seed, seed * .37f) - .5f) * .5f;

        static void LipCap(float x, int r, float lipH, float zFront, Color moss, List<Vector3> v, List<Vector3> n, List<Color> col, List<Vector2> uv, List<int> tri, int side, float b)
        {
            int s = v.Count; const int segs = 6;
            float rr = lipH * (1.1f + b);
            var c0 = moss * .85f; c0.a = 1;
            v.Add(new Vector3(x, r + 1 - lipH, zFront + lipH)); n.Add(new Vector3(side, 0, 0)); col.Add(c0); uv.Add(new Vector2(zFront * .5f, r * .5f));
            for (int k = 0; k <= segs; k++)
            {
                float a = k / (float)segs * Mathf.PI * .5f;
                var p = new Vector3(x, r + 1 - lipH + Mathf.Sin(a) * rr - (rr - lipH) * .3f, zFront + lipH - Mathf.Cos(a) * rr);
                v.Add(p); n.Add(new Vector3(side, 0, 0)); col.Add(c0); uv.Add(new Vector2(p.z * .5f, p.y * .5f));
            }
            for (int k = 0; k < segs; k++)
            {
                if (side < 0) { tri.Add(s); tri.Add(s + k + 2); tri.Add(s + k + 1); }
                else { tri.Add(s); tri.Add(s + k + 1); tri.Add(s + k + 2); }
            }
        }
    }
}
