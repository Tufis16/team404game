// Şehrin Unity nesnelerini kurar. İki yerde kullanılır:
//  · Editör: "Kaiju Ekibi > Şehri Sahneye Kur" → şehir sahneye kaydedilir, Play'de yeniden kurulmaz.
//  · Oyun: sahnede şehir yoksa (yedek yol) tohumdan kurulur.
// Burada KETag/KEBillboard gibi oyun içi bileşenler EKLENMEZ; onları KEGame oyun başında ekler.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    public static class KECityBuilder
    {
        static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();
        public static void ClearCache() => mats.Clear();

        static Material Mat(Color c, bool unlit)
        {
            Color32 k = c; int key = (k.r << 24) ^ (k.g << 16) ^ (k.b << 8) ^ k.a ^ (unlit ? 0x55 : 0);
            if (mats.TryGetValue(key, out var m) && m) return m;
            var art = KEArt.I ? KEArt.I : Object.FindFirstObjectByType<KEArt>();
            var src = art ? (unlit ? art.unlit : art.lit) : null;
            if (src) m = new Material(src);
            else
            {
                var sh = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                if (!sh) sh = Shader.Find(unlit ? "Unlit/Color" : "Standard");
                m = new Material(sh);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            m.name = (unlit ? "KE_U_" : "KE_L_") + ColorUtility.ToHtmlStringRGBA(c);
            m = KEAssets.Persist(m, m.name);
            mats[key] = m; return m;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Color c, bool collider = false, bool unlit = false)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name;
            if (!collider) KEAssets.Kill(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mat(c, unlit);
            r.shadowCastingMode = unlit ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return g;
        }
        static Transform Group(Transform parent, string name) { var g = new GameObject(name).transform; g.SetParent(parent, false); return g; }

        /// <summary>Şehri root altına kurar ve root'a KECityScene ekler.</summary>
        public static KECityScene Build(KECity city, long seed, Transform root)
        {
            var cs = root.GetComponent<KECityScene>(); if (!cs) cs = root.gameObject.AddComponent<KECityScene>();
            cs.seed = seed;

            // --- zemin, kaldırımlar, yol çizgileri ---
            var gG = Group(root, "Zemin");
            float W = KE.BOUND * 2 + 400;
            Prim(PrimitiveType.Cube, gG, "Zemin", new Vector3(0, -0.5f, 0), new Vector3(W, 1, W), new Color(0.12f, 0.12f, 0.125f), true);
            int mid = KE.GRID / 2;
            for (int bx = 0; bx < KE.GRID; bx++)
                for (int bz = 0; bz < KE.GRID; bz++)
                {
                    float cx = (bx - mid) * KE.CELL, cz = (bz - mid) * KE.CELL;
                    bool plaza = bx == mid && bz == mid;
                    Prim(PrimitiveType.Cube, gG, "Kaldırım", new Vector3(cx, 0.05f, cz), new Vector3(KE.BLOCK + 4, 0.1f, KE.BLOCK + 4), plaza ? new Color(0.24f, 0.23f, 0.21f) : new Color(0.2f, 0.2f, 0.2f));
                    if (!plaza) Prim(PrimitiveType.Cube, gG, "Avlu", new Vector3(cx, 0.06f, cz), new Vector3(KE.BLOCK - 2, 0.1f, KE.BLOCK - 2), new Color(0.16f, 0.18f, 0.14f));
                }
            for (int i = 0; i <= KE.GRID; i++)
            {
                float o = (i - KE.GRID * 0.5f) * KE.CELL, L = KE.GRID * KE.CELL;
                Prim(PrimitiveType.Cube, gG, "Çizgi", new Vector3(o, 0.01f, 0), new Vector3(0.25f, 0.02f, L), new Color(0.35f, 0.3f, 0.12f));
                Prim(PrimitiveType.Cube, gG, "Çizgi", new Vector3(0, 0.01f, o), new Vector3(L, 0.02f, 0.25f), new Color(0.35f, 0.3f, 0.12f));
            }

            // --- uzak siluet binalar (kırılmaz) ---
            var rr = new System.Random((int)(seed & 0xffff) + 5);
            var gS = Group(root, "Siluet");
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2 + (float)rr.NextDouble() * 0.1f, d = KE.HALF + 55 + (float)rr.NextDouble() * 50;
                var holder = Group(gS, "Siluet " + i);
                holder.position = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                holder.rotation = Quaternion.Euler(0, rr.Next(4) * 90, 0);
                int pick = rr.Next(100);
                if (!KEAssets.SpawnBig(pick, holder, out _))
                {
                    float h = 15 + (float)rr.NextDouble() * 40, w = 14 + (float)rr.NextDouble() * 18;
                    Prim(PrimitiveType.Cube, holder, "Siluet", new Vector3(0, h * 0.5f, 0), new Vector3(w, h, w), new Color(0.09f, 0.09f, 0.1f));
                }
            }

            // --- binalar: döşeme + çatı + iç (kırılmaz), duvarlar binanın altında parça ---
            var gB = Group(root, "Binalar");
            var bts = new Transform[city.b.Count];
            foreach (var b in city.b)
            {
                var bt = Group(gB, "Bina " + b.id); bt.position = b.pos; bts[b.id] = bt;
                var kb = bt.gameObject.AddComponent<KEBuilding>();
                kb.floors = b.floors; kb.style = b.style; kb.size = b.size; kb.color = b.col;
                var gf = Group(bt, "Döşemeler");
                for (int f = 1; f <= b.floors; f++)
                {
                    bool roof = f == b.floors;
                    Prim(PrimitiveType.Cube, gf, roof ? "Çatı" : "Döşeme", new Vector3(0, f * KE.WALL - (roof ? 0 : 0.1f), 0),
                        new Vector3(b.size.x - 0.1f, roof ? 0.3f : 0.2f, b.size.z - 0.1f), roof ? b.col * 0.6f : new Color(0.25f, 0.24f, 0.22f), true);
                }
                Prim(PrimitiveType.Cube, gf, "İç", new Vector3(0, b.size.y * 0.5f, 0), new Vector3(b.size.x - 0.6f, b.size.y - 0.2f, b.size.z - 0.6f), new Color(0.06f, 0.06f, 0.06f));
            }

            // --- parçalar ---
            var gP = Group(root, "Sokak");
            var gC = Group(root, "Arabalar");
            foreach (var d in city.s)
            {
                Transform parent = d.bld >= 0 ? bts[d.bld] : d.k == SKind.Araba ? gC : gP;
                BuildPiece(d, parent);
            }

            // --- kamyon + doğma noktaları ---
            var tr = Group(root, "Çöp Kamyonu");
            tr.position = city.truckPos; tr.rotation = Quaternion.Euler(0, city.truckYaw, 0);
            BuildTruck(tr);
            cs.truck = tr;
            var gSp = Group(root, "Doğma Noktaları");
            cs.spawns = new Transform[city.spawns.Length];
            for (int i = 0; i < city.spawns.Length; i++) { var s = Group(gSp, "Oyuncu " + (i + 1)); s.position = city.spawns[i]; cs.spawns[i] = s; }
            return cs;
        }

        public static GameObject BuildPiece(SData d, Transform parent)
        {
            var root = Group(parent, KE.SNAME[(int)d.k] + " " + d.id);
            root.position = d.pos; root.rotation = Quaternion.Euler(0, d.rot, 0);
            var p = root.gameObject.AddComponent<KEPiece>();
            p.kind = d.k; p.variant = d.v; p.size = d.size; p.floor = d.floor; p.column = d.col; p.tint = d.col3;
            var col = root.gameObject.AddComponent<BoxCollider>(); col.size = d.size;
            var vis = Group(root, "Görüntü");
            if (!KEAssets.SpawnPiece(d, vis)) BuildPiecePrim(d, vis);
            return root.gameObject;
        }

        /// <summary>Model yoksa prototip görüntü (merkez orijinde).</summary>
        public static void BuildPiecePrim(SData d, Transform t)
        {
            var s = d.size; var c = d.col3; float by = -s.y * 0.5f;
            switch (d.k)
            {
                case SKind.Duvar:
                    {
                        int type = d.v % 8;
                        Prim(PrimitiveType.Cube, t, "Duvar", Vector3.zero, s, c);
                        if (type == 1 || type == 2)
                            Prim(PrimitiveType.Cube, t, "Pencere", new Vector3(0, 0.2f, s.z * 0.5f + 0.01f), new Vector3(1.3f, 1.4f, 0.04f), type == 1 ? new Color(0.95f, 0.78f, 0.4f) : new Color(0.12f, 0.15f, 0.18f), false, type == 1);
                        else if (type >= 3)
                            Prim(PrimitiveType.Cube, t, "Kapı", new Vector3(0, -0.3f, s.z * 0.5f + 0.01f), new Vector3(1.2f, 2.3f, 0.04f), new Color(0.12f, 0.09f, 0.07f));
                        break;
                    }
                case SKind.Lamba:
                    Prim(PrimitiveType.Cylinder, t, "Direk", Vector3.zero, new Vector3(0.18f, s.y * 0.5f, 0.18f), new Color(0.22f, 0.23f, 0.24f));
                    Prim(PrimitiveType.Cube, t, "Ampul", new Vector3(0, s.y * 0.5f - 0.2f, 0.5f), new Vector3(0.4f, 0.15f, 0.9f), new Color(1f, 0.85f, 0.5f), false, true);
                    break;
                case SKind.Trafik:
                    Prim(PrimitiveType.Cylinder, t, "Direk", Vector3.zero, new Vector3(0.16f, s.y * 0.5f, 0.16f), new Color(0.2f, 0.2f, 0.2f));
                    Prim(PrimitiveType.Cube, t, "Lamba", new Vector3(0, s.y * 0.5f - 0.6f, 0), new Vector3(0.35f, 1f, 0.35f), new Color(0.1f, 0.1f, 0.1f));
                    Prim(PrimitiveType.Cube, t, "Kırmızı", new Vector3(0, s.y * 0.5f - 0.35f, 0.18f), new Vector3(0.2f, 0.2f, 0.02f), new Color(1f, 0.2f, 0.15f), false, true);
                    break;
                case SKind.Cop:
                    Prim(PrimitiveType.Cylinder, t, "Teneke", Vector3.zero, new Vector3(s.x, s.y * 0.5f, s.z), new Color(0.25f, 0.32f, 0.26f));
                    break;
                case SKind.Konteyner:
                    Prim(PrimitiveType.Cube, t, "Konteyner", Vector3.zero, s, new Color(0.2f, 0.35f, 0.25f));
                    break;
                case SKind.Durak:
                    Prim(PrimitiveType.Cube, t, "Çatı", new Vector3(0, s.y * 0.5f - 0.1f, 0), new Vector3(s.x, 0.15f, s.z), new Color(0.3f, 0.3f, 0.32f));
                    Prim(PrimitiveType.Cube, t, "Arka", new Vector3(0, 0, -s.z * 0.45f), new Vector3(s.x, s.y, 0.08f), new Color(0.5f, 0.6f, 0.65f));
                    Prim(PrimitiveType.Cube, t, "Bank", new Vector3(0, by + 0.45f, -s.z * 0.2f), new Vector3(s.x * 0.8f, 0.1f, 0.5f), new Color(0.38f, 0.27f, 0.18f));
                    break;
                case SKind.Bariyer:
                    Prim(PrimitiveType.Cylinder, t, "Bariyer", Vector3.zero, new Vector3(s.x, s.y * 0.5f, s.z), new Color(0.9f, 0.45f, 0.1f));
                    break;
                default:
                    {
                        var rc = new System.Random(d.id); var car = new Color((float)rc.NextDouble() * 0.5f + 0.2f, (float)rc.NextDouble() * 0.4f + 0.15f, (float)rc.NextDouble() * 0.4f + 0.15f);
                        Prim(PrimitiveType.Cube, t, "Gövde", new Vector3(0, by + s.y * 0.35f, 0), new Vector3(s.x, s.y * 0.45f, s.z), car);
                        Prim(PrimitiveType.Cube, t, "Kabin", new Vector3(0, by + s.y * 0.78f, -s.z * 0.05f), new Vector3(s.x * 0.85f, s.y * 0.42f, s.z * 0.55f), car * 0.8f);
                        Prim(PrimitiveType.Cube, t, "Cam", new Vector3(0, by + s.y * 0.8f, s.z * 0.23f), new Vector3(s.x * 0.8f, s.y * 0.3f, 0.03f), new Color(0.12f, 0.15f, 0.18f));
                        for (int i = 0; i < 4; i++)
                        {
                            var w = Prim(PrimitiveType.Cylinder, t, "Teker", new Vector3((i % 2 == 0 ? -1 : 1) * s.x * 0.45f, by + 0.35f, (i < 2 ? 1 : -1) * s.z * 0.3f), new Vector3(0.7f, 0.15f, 0.7f), new Color(0.06f, 0.06f, 0.06f));
                            w.transform.localRotation = Quaternion.Euler(0, 0, 90);
                        }
                        break;
                    }
            }
        }

        static void BuildTruck(Transform truckT)
        {
            Color body = new Color(0.25f, 0.38f, 0.22f), dark = new Color(0.08f, 0.08f, 0.08f);
            Prim(PrimitiveType.Cube, truckT, "Şasi", new Vector3(0, 0.9f, 0), new Vector3(3.0f, 0.5f, 9f), dark, true);
            Prim(PrimitiveType.Cube, truckT, "Kabin", new Vector3(0, 2.3f, 3.3f), new Vector3(3.2f, 2.4f, 2.2f), body, true);
            Prim(PrimitiveType.Cube, truckT, "Cam", new Vector3(0, 2.8f, 4.42f), new Vector3(2.8f, 0.9f, 0.05f), new Color(0.15f, 0.2f, 0.22f));
            Prim(PrimitiveType.Cube, truckT, "Far", new Vector3(-1.1f, 1.6f, 4.42f), new Vector3(0.4f, 0.25f, 0.05f), new Color(1f, 0.95f, 0.7f), false, true);
            Prim(PrimitiveType.Cube, truckT, "Far", new Vector3(1.1f, 1.6f, 4.42f), new Vector3(0.4f, 0.25f, 0.05f), new Color(1f, 0.95f, 0.7f), false, true);
            var bc = KESim.BED_C; var bs = KESim.BED_S;
            Prim(PrimitiveType.Cube, truckT, "Kasa Taban", new Vector3(0, 1.2f, bc.z), new Vector3(bs.x, 0.2f, bs.z), new Color(0.2f, 0.2f, 0.18f), true);
            Prim(PrimitiveType.Cube, truckT, "Kasa Sol", new Vector3(-bs.x * 0.5f, 2.1f, bc.z), new Vector3(0.15f, 1.8f, bs.z), body, true);
            Prim(PrimitiveType.Cube, truckT, "Kasa Sağ", new Vector3(bs.x * 0.5f, 2.1f, bc.z), new Vector3(0.15f, 1.8f, bs.z), body, true);
            Prim(PrimitiveType.Cube, truckT, "Kasa Ön", new Vector3(0, 2.1f, bc.z + bs.z * 0.5f), new Vector3(bs.x, 1.8f, 0.15f), body, true);
            Prim(PrimitiveType.Cube, truckT, "Şerit", new Vector3(-bs.x * 0.5f - 0.08f, 2.4f, bc.z), new Vector3(0.02f, 0.25f, bs.z), new Color(0.9f, 0.7f, 0.1f), false, true);
            Prim(PrimitiveType.Cube, truckT, "Şerit", new Vector3(bs.x * 0.5f + 0.08f, 2.4f, bc.z), new Vector3(0.02f, 0.25f, bs.z), new Color(0.9f, 0.7f, 0.1f), false, true);
            for (int i = 0; i < 6; i++)
            {
                float z = i < 2 ? 3f : i < 4 ? -1.5f : -3.6f; float x = i % 2 == 0 ? -1.55f : 1.55f;
                var w = Prim(PrimitiveType.Cylinder, truckT, "Teker", new Vector3(x, 0.55f, z), new Vector3(1.1f, 0.2f, 1.1f), dark);
                w.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            Prim(PrimitiveType.Cube, truckT, "Satış Işığı", new Vector3(0, 1.32f, bc.z), new Vector3(bs.x - 0.4f, 0.02f, bs.z - 0.4f), new Color(0.15f, 0.45f, 0.2f), false, true);
        }
    }
}
