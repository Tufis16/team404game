// Dünyanın sabit kısmı (zemin, kayalar, sütunlar, dağ halkası, çimen) — tohumdan üretilir.
// Hem editörde ("Ters Tepki > Dünyayı Sahneye Kur", sahneye kalıcı olarak) hem de sahnede
// TTLevel yoksa oyunda (eski davranış) kullanılır. Kayalara ve sütunlara TTBlocker eklenir.
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TersTepki
{
    public static class TTWorldGen
    {
        public class Mats { public Material ground, rock, rock2, pillar, grass; }

        public static Color GroundCol => new Color32(0x6a, 0xa8, 0x4a, 255);
        public static Color RockCol => new Color32(0x8a, 0x86, 0x80, 255);
        public static Color Rock2Col => new Color32(0x9a, 0x92, 0x88, 255);
        public static Color PillarCol => new Color32(0xc8, 0xc0, 0xb0, 255);
        public static Color GrassCol => new Color32(0x8a, 0xc0, 0x5a, 255);

        public static Material Lit(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.08f);
            return m;
        }
        static Mats runtimeMats;
        public static Mats RuntimeMats() => runtimeMats ??= new Mats { ground = Lit(GroundCol), rock = Lit(RockCol), rock2 = Lit(Rock2Col), pillar = Lit(PillarCol), grass = Lit(GrassCol) };

        // oyunda Destroy, editörde DestroyImmediate
        public static void Kill(Object o) { if (!o) return; if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        static GameObject Prim(PrimitiveType t, Transform parent, string name, Material m)
        {
            var g = GameObject.CreatePrimitive(t); Kill(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(parent, false); g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }
        static Transform Group(Transform root, string name) { var g = new GameObject(name).transform; g.SetParent(root, false); return g; }

        /// <summary>Sabit dünyayı root altına kurar. onMesh: üretilen her kaya mesh'i (editör bunları asset olarak kaydeder).</summary>
        public static void BuildDecor(Transform root, long seed, Layout L, Mats M, Action<Mesh> onMesh = null)
        {
            var rnd = TTSim.Rng(seed + 99);
            // zemin
            var ground = Prim(PrimitiveType.Cylinder, root, "Zemin", M.ground);
            ground.transform.localScale = new Vector3(TT.ARENA * 2 + 60, 0.05f, TT.ARENA * 2 + 60); ground.transform.position = new Vector3(0, -0.05f, 0);

            var gRocks = Group(root, "Kayalar"); var gPillars = Group(root, "Sütunlar");
            foreach (var r in L.rocks)
            {
                GameObject go; TTBlocker bl;
                if (r.pillar)
                {
                    go = new GameObject("Sütun"); go.transform.SetParent(gPillars, false);
                    var col = Prim(PrimitiveType.Cylinder, go.transform, "Gövde", M.pillar);
                    col.transform.localScale = new Vector3(r.r * 1.2f, r.h * 0.5f + 1, r.r * 1.2f); col.transform.localPosition = new Vector3(0, r.h * 0.5f + 1, 0);
                    var cap = Prim(PrimitiveType.Cube, go.transform, "Başlık", M.pillar);
                    cap.transform.localScale = new Vector3(r.r * 1.9f, 0.35f, r.r * 1.9f); cap.transform.localPosition = new Vector3(0, r.h + 2.1f, 0);
                    bl = go.AddComponent<TTBlocker>(); bl.radius = r.BlockR; bl.height = r.BlockTop;
                }
                else
                {
                    float h = r.BlockTop;
                    go = LowPolyRock(r.r, h, rnd, rnd() < 0.5 ? M.rock : M.rock2, onMesh);
                    go.transform.SetParent(gRocks, false);
                    bl = go.AddComponent<TTBlocker>(); bl.radius = r.BlockR; bl.height = h;
                }
                go.transform.position = new Vector3(r.x, 0, r.z); go.transform.rotation = Quaternion.Euler(0, r.rot * Mathf.Rad2Deg, 0);
            }
            // çevredeki dağlar (görsel sınır; asıl sınır TT.ARENA yarıçaplı çember)
            var gMount = Group(root, "Dağlar");
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2, d = TT.ARENA + 8 + (float)rnd() * 6;
                var m = LowPolyRock(6 + (float)rnd() * 6, 10 + (float)rnd() * 16, rnd, M.rock, onMesh);
                m.name = "Dağ"; m.transform.SetParent(gMount, false); m.transform.position = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
            }
            // çimen tutamları
            var gGrass = Group(root, "Çimen");
            for (int i = 0; i < 160; i++)
            {
                float a = (float)rnd() * Mathf.PI * 2, d = (float)rnd() * TT.ARENA;
                var g = Prim(PrimitiveType.Cube, gGrass, "Çimen", M.grass);
                g.transform.position = new Vector3(Mathf.Cos(a) * d, 0.2f, Mathf.Sin(a) * d);
                g.transform.localScale = new Vector3(0.12f, 0.5f + (float)rnd() * 0.4f, 0.12f); g.transform.rotation = Quaternion.Euler((float)rnd() * 20 - 10, (float)rnd() * 360, (float)rnd() * 20 - 10);
            }
        }

        // düşük poligonlu kaya: ikosahedron, köşeler rastgele itilir, düz gölgeleme
        public static GameObject LowPolyRock(float r, float h, Func<double> rnd, Material mat, Action<Mesh> onMesh = null)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int i = 0; i < v.Count; i++) { var p = v[i].normalized * (0.8f + (float)rnd() * 0.4f); v[i] = new Vector3(p.x * r, Mathf.Max(-0.2f, p.y) * h + h * 0.2f, p.z * r); }
            // Yüzler three.js sırasıyla kalmalı: Unity'de Cross(b-a, c-a) dışarı bakan taraf ön yüzdür.
            // (Eskiden b ile c yer değiştiriyordu; yüzler içe bakıyor, kayanın içi görünüyordu.)
            var verts = new Vector3[f.Length]; var tris = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { verts[i] = v[f[i]]; tris[i] = i; }
            var mesh = new Mesh { name = "Kaya", vertices = verts, triangles = tris }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            onMesh?.Invoke(mesh);
            var go = new GameObject("Kaya"); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
