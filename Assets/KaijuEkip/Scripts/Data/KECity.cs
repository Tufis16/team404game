// Şehir verisi: tohumdan üretilen ızgara şehir (binalar + sokak objeleri). Unity nesnesi oluşturmaz;
// sunucu (KESim) hasar/çarpışma hesabı, istemci (KEGame) görüntü için aynı veriyi kullanır.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    public class SData
    {
        public int id; public SKind k;
        public Vector3 pos;      // zemindeki merkez (y=0)
        public Vector3 size;     // binalar eksene hizalı (rot=0); objeler döndürülebilir
        public float rot, max;
        public Color col;
    }

    public class KECity
    {
        public readonly List<SData> s = new List<SData>();
        public readonly List<int> buildings = new List<int>();
        public Vector3 truckPos; public float truckYaw;
        public Vector3[] spawns = new Vector3[KE.MAX_PLAYERS];
        public float totalMax;

        static readonly Color[] BCOL =
        {
            new Color(0.42f, 0.40f, 0.37f), new Color(0.35f, 0.33f, 0.31f), new Color(0.47f, 0.36f, 0.30f),
            new Color(0.30f, 0.33f, 0.35f), new Color(0.50f, 0.46f, 0.38f), new Color(0.38f, 0.30f, 0.27f),
        };

        public static KECity Make(long seed)
        {
            var c = new KECity();
            var r = new System.Random((int)(seed & 0x7fffffff));
            float R(float a, float b) => a + (float)r.NextDouble() * (b - a);
            int mid = KE.GRID / 2;
            for (int bx = 0; bx < KE.GRID; bx++)
                for (int bz = 0; bz < KE.GRID; bz++)
                {
                    float cx = (bx - mid) * KE.CELL, cz = (bz - mid) * KE.CELL;
                    int ring = Mathf.Max(Mathf.Abs(bx - mid), Mathf.Abs(bz - mid));
                    if (ring == 0)
                    {
                        // meydan: kamyon + doğuş noktaları + birkaç bank/lamba
                        c.truckPos = new Vector3(cx + 7, 0, cz); c.truckYaw = 0;
                        for (int i = 0; i < KE.MAX_PLAYERS; i++) c.spawns[i] = new Vector3(cx - 6, 0, cz - 4.5f + i * 3);
                        c.Add(SKind.Bank, new Vector3(cx - 11, 0, cz + 10), 0, r);
                        c.Add(SKind.Bank, new Vector3(cx - 11, 0, cz - 10), 180, r);
                        c.Add(SKind.Lamba, new Vector3(cx - 13, 0, cz), 90, r);
                        c.Add(SKind.Cop, new Vector3(cx + 12, 0, cz + 11), 0, r);
                    }
                    else
                    {
                        float hMax = Mathf.Max(14, 46 - ring * 9);
                        if (r.NextDouble() < 0.12)
                        {   // blok boyu tek büyük bina
                            float w = R(22, 28), d = R(22, 28);
                            c.AddBuilding(new Vector3(cx, 0, cz), new Vector3(w, R(hMax * 0.7f, hMax * 1.15f), d), r);
                        }
                        else
                            for (int lx = -1; lx <= 1; lx += 2)
                                for (int lz = -1; lz <= 1; lz += 2)
                                {
                                    if (r.NextDouble() > 0.88) continue;
                                    float w = R(9, 13.5f), d = R(9, 13.5f);
                                    var p = new Vector3(cx + lx * KE.BLOCK * 0.25f + R(-0.8f, 0.8f), 0, cz + lz * KE.BLOCK * 0.25f + R(-0.8f, 0.8f));
                                    c.AddBuilding(p, new Vector3(w, R(7, hMax), d), r);
                                }
                    }
                    // kaldırım objeleri (4 kenar)
                    float e = KE.BLOCK * 0.5f + 1.6f;
                    for (int side = 0; side < 4; side++)
                    {
                        int n = 0;
                        for (float t = -KE.BLOCK * 0.5f + 3; t <= KE.BLOCK * 0.5f - 3; t += 7.5f, n++)
                        {
                            Vector3 p; float yaw;
                            switch (side)
                            {
                                case 0: p = new Vector3(cx + t, 0, cz + e); yaw = 0; break;
                                case 1: p = new Vector3(cx + t, 0, cz - e); yaw = 180; break;
                                case 2: p = new Vector3(cx + e, 0, cz + t); yaw = 90; break;
                                default: p = new Vector3(cx - e, 0, cz + t); yaw = 270; break;
                            }
                            if (ring == 0 && Vector3.Distance(p, c.truckPos) < 9) continue;
                            SKind k;
                            if (n % 2 == 0) k = SKind.Lamba;
                            else
                            {
                                double q = r.NextDouble();
                                if (q < 0.3) continue;
                                k = q < 0.5 ? SKind.Cop : q < 0.68 ? SKind.Posta : q < 0.85 ? SKind.Bank : SKind.Hidrant;
                            }
                            c.Add(k, p, yaw, r);
                        }
                    }
                }
            foreach (var x in c.s) c.totalMax += x.max;
            return c;
        }

        void AddBuilding(Vector3 p, Vector3 size, System.Random r)
        {
            var d = new SData { id = s.Count, k = SKind.Bina, pos = p, size = size, rot = 0, col = BCOL[r.Next(BCOL.Length)] * (0.85f + (float)r.NextDouble() * 0.3f) };
            d.col.a = 1; d.max = KE.StructHp(SKind.Bina, size);
            buildings.Add(d.id); s.Add(d);
        }
        void Add(SKind k, Vector3 p, float yaw, System.Random r)
        {
            Vector3 size = k switch
            {
                SKind.Lamba => new Vector3(0.35f, 5.5f, 0.35f),
                SKind.Cop => new Vector3(0.8f, 1.1f, 0.8f),
                SKind.Posta => new Vector3(0.7f, 1.3f, 0.6f),
                SKind.Bank => new Vector3(2.0f, 0.9f, 0.7f),
                _ => new Vector3(0.45f, 0.9f, 0.45f),
            };
            Color col = k switch
            {
                SKind.Lamba => new Color(0.22f, 0.23f, 0.24f),
                SKind.Cop => new Color(0.25f, 0.32f, 0.26f),
                SKind.Posta => new Color(0.18f, 0.25f, 0.45f),
                SKind.Bank => new Color(0.38f, 0.27f, 0.18f),
                _ => new Color(0.6f, 0.14f, 0.12f),
            };
            var d = new SData { id = s.Count, k = k, pos = p, size = size, rot = yaw, col = col };
            d.max = KE.StructHp(k, size);
            s.Add(d);
        }

        // ---- hasar sonrası boyut (sunucu ve görüntü aynı formülü kullanır) ----
        public const float RUBBLE_H = 1.4f;
        public static float BuildingH(SData d, float frac) => frac <= 0 ? RUBBLE_H : d.size.y * (0.45f + 0.55f * frac);

        public bool InBuilding(int i, float x, float z, float pad = 0)
        {
            var d = s[i];
            return Mathf.Abs(x - d.pos.x) <= d.size.x * 0.5f + pad && Mathf.Abs(z - d.pos.z) <= d.size.z * 0.5f + pad;
        }
        /// <summary>Verilen noktadaki "zemin" yüksekliği: üstündeki binanın (ya da enkazın) çatısı, yoksa 0.</summary>
        public float GroundAt(float x, float z, float[] hp)
        {
            float g = 0;
            foreach (int i in buildings)
                if (InBuilding(i, x, z)) { float h = BuildingH(s[i], hp[i] / s[i].max); if (h > g) g = h; }
            return g;
        }
        /// <summary>Kaba yapı araması: (x,z) etrafında yarıçap içindeki yapılar.</summary>
        public IEnumerable<int> Near(Vector3 p, float r)
        {
            for (int i = 0; i < s.Count; i++)
            {
                var d = s[i];
                float ex = d.k == SKind.Bina ? d.size.x * 0.5f : 0.5f, ez = d.k == SKind.Bina ? d.size.z * 0.5f : 0.5f;
                float dx = Mathf.Max(0, Mathf.Abs(p.x - d.pos.x) - ex), dz = Mathf.Max(0, Mathf.Abs(p.z - d.pos.z) - ez);
                if (dx * dx + dz * dz <= r * r) yield return i;
            }
        }
    }
}
