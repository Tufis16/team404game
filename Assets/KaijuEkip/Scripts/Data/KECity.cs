// Şehir verisi: tohumdan üretilen ızgara şehir. Binalar 3x3 m'lik duvar parçalarından oluşur; her parça,
// sokak objesi ve araba ayrı bir "parça"dır (SData): vurulunca yerinden kopar, taşınır, yerine takılır.
// Unity nesnesi oluşturmaz; sunucu (KESim) ve istemci (KEGame) aynı tohum + aynı KEKit ile aynı şehri üretir.
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    /// <summary>Asset ölçüleri (saf veri). Kataloğa göre KEAssets doldurur; katalog yoksa varsayılan kutular.</summary>
    public class KEKit
    {
        public int wallSets = 3;
        public Vector3[][] sizes = new Vector3[KE.SKINDS][];
        public int Variants(SKind k) => sizes[(int)k] != null ? sizes[(int)k].Length : 0;
        public Vector3 Size(SKind k, int v)
        {
            if (k == SKind.Duvar) return new Vector3(KE.WALL, KE.WALL, KE.WALL_T);
            var a = sizes[(int)k]; return a != null && a.Length > 0 ? a[Mathf.Abs(v) % a.Length] : Vector3.one;
        }
        public static KEKit Default()
        {
            var k = new KEKit();
            k.sizes[(int)SKind.Lamba] = new[] { new Vector3(0.4f, 6f, 1.6f) };
            k.sizes[(int)SKind.Trafik] = new[] { new Vector3(0.5f, 5.5f, 0.5f) };
            k.sizes[(int)SKind.Cop] = new[] { new Vector3(0.8f, 1.1f, 0.8f) };
            k.sizes[(int)SKind.Konteyner] = new[] { new Vector3(2.2f, 1.6f, 1.4f) };
            k.sizes[(int)SKind.Durak] = new[] { new Vector3(3.6f, 2.6f, 1.5f) };
            k.sizes[(int)SKind.Bariyer] = new[] { new Vector3(0.5f, 0.9f, 0.5f) };
            k.sizes[(int)SKind.Araba] = new[] { new Vector3(1.9f, 1.5f, 4.3f), new Vector3(2f, 1.8f, 4.8f) };
            return k;
        }
    }

    /// <summary>Tek parça: duvar modülü, sokak objesi ya da araba. pos = merkez (evdeyken), rot = y açısı.</summary>
    public class SData
    {
        public int id; public SKind k; public int v;          // v: duvarda stil*8+tip, diğerlerinde model çeşidi
        public int bld = -1, floor, col, above = -1;
        public Vector3 pos, size, normal;
        public float rot, max;
        public Color col3;
    }
    public class BData
    {
        public int id, floors, style, w, d;   // w,d: modül sayısı
        public Vector3 pos, size;             // pos: zemin merkezi, size: (genişlik, yükseklik, derinlik)
        public readonly List<int> pieces = new List<int>();
        public Color col;
    }

    public class KECity
    {
        public readonly List<SData> s = new List<SData>();
        public readonly List<BData> b = new List<BData>();
        public Vector3 truckPos; public float truckYaw;
        public Vector3[] spawns = new Vector3[KE.MAX_PLAYERS];
        public float totalMax;

        static readonly Color[] BCOL =
        {
            new Color(0.42f, 0.40f, 0.37f), new Color(0.35f, 0.33f, 0.31f), new Color(0.47f, 0.36f, 0.30f),
            new Color(0.30f, 0.33f, 0.35f), new Color(0.50f, 0.46f, 0.38f), new Color(0.38f, 0.30f, 0.27f),
        };

        public static KECity Make(long seed, KEKit kit)
        {
            var c = new KECity();
            var r = new System.Random((int)(seed & 0x7fffffff));
            float R(float a, float bb) => a + (float)r.NextDouble() * (bb - a);
            int mid = KE.GRID / 2;
            for (int bx = 0; bx < KE.GRID; bx++)
                for (int bz = 0; bz < KE.GRID; bz++)
                {
                    float cx = (bx - mid) * KE.CELL, cz = (bz - mid) * KE.CELL;
                    int ring = Mathf.Max(Mathf.Abs(bx - mid), Mathf.Abs(bz - mid));
                    if (ring == 0)
                    {
                        c.truckPos = new Vector3(cx + 7, 0, cz); c.truckYaw = 0;
                        for (int i = 0; i < KE.MAX_PLAYERS; i++) c.spawns[i] = new Vector3(cx - 6, 0, cz - 4.5f + i * 3);
                        c.Prop(SKind.Durak, new Vector3(cx - 12, 0, cz + 11), 0, r, kit);
                        c.Prop(SKind.Lamba, new Vector3(cx - 13, 0, cz), 90, r, kit);
                        c.Prop(SKind.Konteyner, new Vector3(cx + 13, 0, cz + 11), 0, r, kit);
                        c.Prop(SKind.Cop, new Vector3(cx + 12, 0, cz - 11), 0, r, kit);
                    }
                    else
                    {
                        int maxF = ring == 1 ? 6 : 4;
                        for (int lx = -1; lx <= 1; lx += 2)
                            for (int lz = -1; lz <= 1; lz += 2)
                            {
                                double q = r.NextDouble();
                                var lot = new Vector3(cx + lx * KE.BLOCK * 0.25f, 0, cz + lz * KE.BLOCK * 0.25f);
                                if (q < 0.12) { c.Prop(SKind.Konteyner, lot + new Vector3(R(-3, 3), 0, R(-3, 3)), r.Next(4) * 90, r, kit); continue; }
                                int w = 3 + r.Next(2), d = 3 + r.Next(2), f = 2 + r.Next(maxF - 1);
                                // kapı yola baksın
                                int doorSide = Mathf.Abs(lx) > 0 && r.NextDouble() < 0.5 ? (lx > 0 ? 2 : 3) : (lz > 0 ? 0 : 1);
                                c.Building(lot, w, d, f, r.Next(Mathf.Max(1, kit.wallSets)), doorSide, r);
                            }
                    }
                    // kaldırım objeleri + park etmiş arabalar
                    float e = KE.BLOCK * 0.5f + 1.6f;
                    for (int side = 0; side < 4; side++)
                    {
                        int n = 0;
                        for (float t = -KE.BLOCK * 0.5f + 3; t <= KE.BLOCK * 0.5f - 3; t += 7.5f, n++)
                        {
                            var (p, yaw) = Edge(cx, cz, side, t, e);
                            if (ring == 0 && Vector3.Distance(p, c.truckPos) < 9) continue;
                            SKind k;
                            if (n % 2 == 0) k = SKind.Lamba;
                            else
                            {
                                double q = r.NextDouble();
                                if (q < 0.35) continue;
                                k = q < 0.55 ? SKind.Cop : q < 0.67 ? SKind.Konteyner : q < 0.8 ? SKind.Durak : SKind.Bariyer;
                            }
                            c.Prop(k, p, yaw, r, kit);
                        }
                        // trafik lambası köşede
                        if (r.NextDouble() < 0.5) { var (p, yaw) = Edge(cx, cz, side, KE.BLOCK * 0.5f + 0.8f, e); c.Prop(SKind.Trafik, p, yaw, r, kit); }
                        // yol kenarında arabalar
                        int cars = r.Next(3);
                        for (int i = 0; i < cars; i++)
                        {
                            float t = R(-KE.BLOCK * 0.4f, KE.BLOCK * 0.4f);
                            var (p, yaw) = Edge(cx, cz, side, t, e + 3.2f);
                            if (Vector3.Distance(p, c.truckPos) < 12) continue;
                            bool clash = false;
                            foreach (var o in c.s) if (o.k == SKind.Araba && (o.pos - p).sqrMagnitude < 36) { clash = true; break; }
                            if (!clash) c.Prop(SKind.Araba, p, yaw + 90 + (r.NextDouble() < 0.5 ? 180 : 0), r, kit);
                        }
                    }
                }
            foreach (var x in c.s) if (x.k != SKind.Araba) c.totalMax += x.max;
            return c;
        }
        /// <summary>Hazır parça/bina listesinden şehir (sahnedeki şehir için). id, bina listeleri, üst parça bağları ve toplam can burada kurulur.</summary>
        public static KECity Assemble(List<SData> parts, List<BData> blds, Vector3 truckPos, float truckYaw, Vector3[] spawns)
        {
            var c = new KECity { truckPos = truckPos, truckYaw = truckYaw };
            for (int i = 0; i < blds.Count; i++) { blds[i].id = i; c.b.Add(blds[i]); }
            var grid = new Dictionary<(int, int, int), int>();
            for (int i = 0; i < parts.Count; i++)
            {
                var d = parts[i]; d.id = i; d.above = -1; c.s.Add(d);
                if (d.bld >= 0 && d.bld < blds.Count)
                {
                    blds[d.bld].pieces.Add(i);
                    if (d.k == SKind.Duvar) grid[(d.bld, d.col, d.floor)] = i;
                }
                if (d.k != SKind.Araba) c.totalMax += d.max;
            }
            foreach (var kv in grid)
                if (grid.TryGetValue((kv.Key.Item1, kv.Key.Item2, kv.Key.Item3 + 1), out int up)) parts[kv.Value].above = up;
            for (int i = 0; i < c.spawns.Length && spawns != null && spawns.Length > 0; i++) c.spawns[i] = spawns[i % spawns.Length];
            return c;
        }

        static (Vector3, float) Edge(float cx, float cz, int side, float t, float e) => side switch
        {
            0 => (new Vector3(cx + t, 0, cz + e), 0f),
            1 => (new Vector3(cx + t, 0, cz - e), 180f),
            2 => (new Vector3(cx + e, 0, cz + t), 90f),
            _ => (new Vector3(cx - e, 0, cz + t), 270f),
        };

        void Building(Vector3 center, int w, int d, int floors, int style, int doorSide, System.Random r)
        {
            float W = w * KE.WALL, D = d * KE.WALL, H = floors * KE.WALL;
            var bd = new BData { id = b.Count, pos = center, size = new Vector3(W, H, D), floors = floors, style = style, w = w, d = d, col = BCOL[r.Next(BCOL.Length)] };
            b.Add(bd);
            var grid = new Dictionary<(int, int), int>();   // (sütun, kat) -> parça
            int doorCol = r.Next(doorSide < 2 ? w : d);
            for (int side = 0; side < 4; side++)
            {
                int n = side < 2 ? w : d;
                Vector3 nrm = side switch { 0 => Vector3.forward, 1 => Vector3.back, 2 => Vector3.right, _ => Vector3.left };
                Vector3 along = side < 2 ? Vector3.right : Vector3.forward;
                float off = side < 2 ? D * 0.5f : W * 0.5f, span = n * KE.WALL;
                float yaw = Mathf.Atan2(nrm.x, nrm.z) * Mathf.Rad2Deg;
                for (int i = 0; i < n; i++)
                    for (int f = 0; f < floors; f++)
                    {
                        int type;
                        if (f == 0 && side == doorSide && i == doorCol) type = r.NextDouble() < 0.5 ? 3 : 4;
                        else { double q = r.NextDouble(); type = q < 0.3 ? 0 : q < 0.65 ? 1 : 2; }
                        var p = center + nrm * off + along * (-span * 0.5f + KE.WALL * (i + 0.5f)) + Vector3.up * (KE.WALL * (f + 0.5f));
                        var sd = new SData
                        {
                            id = s.Count, k = SKind.Duvar, v = style * 8 + type, bld = bd.id, floor = f, col = side * 16 + i,
                            pos = p, size = new Vector3(KE.WALL, KE.WALL, KE.WALL_T), normal = nrm, rot = yaw, col3 = bd.col,
                        };
                        sd.max = KE.StructHp(SKind.Duvar);
                        grid[(sd.col, f)] = sd.id;
                        bd.pieces.Add(sd.id); s.Add(sd);
                    }
            }
            foreach (var kv in grid) if (grid.TryGetValue((kv.Key.Item1, kv.Key.Item2 + 1), out int up)) s[kv.Value].above = up;
        }
        void Prop(SKind k, Vector3 ground, float yaw, System.Random r, KEKit kit)
        {
            int nv = kit.Variants(k);
            int v = nv > 0 ? r.Next(nv) : 0;
            var size = kit.Size(k, v);
            var sd = new SData { id = s.Count, k = k, v = v, pos = ground + Vector3.up * size.y * 0.5f, size = size, rot = yaw, col3 = Color.grey };
            sd.max = KE.StructHp(k);
            s.Add(sd);
        }

        // ---------------- sorgular ----------------
        public bool InBuilding(int bi, float x, float z, float pad = 0)
        {
            var d = b[bi];
            return Mathf.Abs(x - d.pos.x) <= d.size.x * 0.5f + pad && Mathf.Abs(z - d.pos.z) <= d.size.z * 0.5f + pad;
        }
        /// <summary>Zemin yüksekliği: bina çatısının üstü ya da 0. (Çatılar kırılmaz.)</summary>
        public float GroundAt(float x, float z)
        {
            float g = 0;
            for (int i = 0; i < b.Count; i++) if (InBuilding(i, x, z, -0.2f) && b[i].size.y > g) g = b[i].size.y;
            return g;
        }
        /// <summary>Altındaki zemin: yalnızca nesnenin ÜSTÜNDE olduğu çatılar sayılır (yanından çarpan çatıya ışınlanmaz).</summary>
        public float GroundBelow(float x, float z, float bottom)
        {
            float g = 0;
            for (int i = 0; i < b.Count; i++)
                if (b[i].size.y > g && b[i].size.y <= bottom + 0.6f && InBuilding(i, x, z, -0.2f)) g = b[i].size.y;
            return g;
        }

        /// <summary>Nokta etrafındaki parçalar (yatay yarıçap + dikey aralık).</summary>
        public IEnumerable<int> Near(Vector3 p, float r, float y0 = -1, float y1 = 1000)
        {
            for (int i = 0; i < s.Count; i++)
            {
                var d = s[i];
                float ext = Mathf.Max(d.size.x, d.size.z) * 0.5f;
                float dx = p.x - d.pos.x, dz = p.z - d.pos.z;
                float h = Mathf.Sqrt(dx * dx + dz * dz) - ext;
                if (h > r) continue;
                if (d.pos.y + d.size.y * 0.5f < y0 || d.pos.y - d.size.y * 0.5f > y1) continue;
                yield return i;
            }
        }
    }
}
