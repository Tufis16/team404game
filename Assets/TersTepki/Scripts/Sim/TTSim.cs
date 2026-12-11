// Ters Tepki — host simülasyonu (yalnızca sunucuda çalışır): düşmanlar, yönetmen, mermiler, sandıklar,
// ışınlayıcı, hasar, element durumları ve tepkimeler. Web sürümündeki sim.js'in birebir karşılığı.
// Oyuncular kendi konumlarını yönetir; vuruşlarını sunucuya bildirir, hasarı sunucu hesaplar.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TersTepki
{
    public enum FxK : byte { Spawn, Hurt, Down, Revive, Over, Swing, Cast, Pop, Dmg, React, Zap, Kill, Boom, BossDown, Alt, Quake, NoGold, Offer, Item, Reroll, Tele, Clear, Stage, Heal, Shot, Wave }

    // görsel olay: sunucudan herkese gider (ağ mesajının içinde dizi olarak)
    [Serializable]
    public struct FxEvent
    {
        public byte k;
        public int id, pid, a, b, amt;
        public float x, y, z, yaw, mul;
        public byte el;
        public string s;
    }

    public class SimPlayer
    {
        public int id, look, rr = 10, gold = 15, hits, kills;
        public string name;
        public float hp = TT.P_HP, max = TT.P_HP, rev, still, yaw;
        public bool down;
        public Vector3 pos;
        public Dictionary<string, int> items = new Dictionary<string, int>();
        public List<string[]> offers = new List<string[]>();
        public int Cnt(string k) => items.TryGetValue(k, out var n) ? n : 0;
    }
    public class SimFoe
    {
        public int id, killer = -1;
        public FoeKind k;
        public El el;
        public float x, y, z, ry, hp, max, cd, burn, burnT;
        public bool elite, boss, dead;
        public readonly Dictionary<int, float> st = new Dictionary<int, float>();   // durum biti -> kalan süre
        public bool Has(int bit) => st.ContainsKey(bit);
        public int Mask { get { int m = 0; foreach (var kv in st) m |= kv.Key; return m; } }
    }
    public class SimShot { public int id, tgt; public float x, y, z, vx, vy, vz, dmg, life; public El el; }
    public class SimPool { public float x, z, t; }
    public class SimChest { public int id, cost; public float x, z; public bool open; }
    public class SimTele { public float x, z, charge; public bool on, done; public int boss = -1; }

    public struct Rock
    {
        public float x, z, r, h, rot; public bool pillar;
        // çarpışma silindiri (yarıçap, üst yükseklik) — görsel kaya/sütunla aynı ölçü
        public float BlockR => pillar ? r * 0.65f : r * 0.9f;
        public float BlockTop => pillar ? h + 2.2f : h * 0.6f + 0.6f;
    }
    public class Layout
    {
        public List<Rock> rocks = new List<Rock>(); public List<Vector2> chests = new List<Vector2>(); public List<float> chestYaw = new List<float>(); public Vector2 tele;
        // mermileri durduran engeller: (x, z, yarıçap, üst yükseklik). Zemin y=0 kabul edilir.
        public List<(float x, float z, float r, float top)> blockers = new List<(float, float, float, float)>();
    }

    public static class Stats
    {
        public struct S { public float max, dmg, rate, spd, jump, dashCd, dashLen, armor, regen; }
        public static S Of(SimPlayer p) => Of(p.Cnt);
        public static S Of(Func<string, int> cnt)
        {
            int glass = cnt("glass"), rock = cnt("rock"), boots = cnt("boots"), rain = cnt("rain");
            return new S
            {
                max = Mathf.Max(30, Mathf.Round((TT.P_HP + rock * 35) * Mathf.Pow(0.75f, glass))),
                dmg = TT.P_DMG * (1 + 0.4f * glass),
                rate = TT.P_RATE * (1 + TT.RATE_PER_ITEM * ItemTotal(cnt)) * (1 + 0.2f * cnt("magnet")),
                spd = TT.P_SPD * (1 + 0.25f * boots) * Mathf.Pow(0.92f, rain) * Mathf.Pow(0.88f, rock),
                jump = TT.P_JUMP * Mathf.Pow(0.8f, cnt("wave")),
                dashCd = TT.P_DASHCD * (1 + 0.5f * rock) / (1 + 0.2f * boots),
                dashLen = 7 * (1 + 0.35f * boots),
                armor = 1 - Mathf.Min(0.6f, 0.12f * rock),
                regen = TT.P_REGEN * Mathf.Pow(0.5f, cnt("kidney")),
            };
        }
        public static int ItemTotal(Func<string, int> cnt) { int n = 0; foreach (var it in Items.All) n += cnt(it.key); return n; }
        public static int ElCount(Func<string, int> cnt, El e) { int n = 0; foreach (var it in Items.All) if (it.el == e) n += cnt(it.key); return n; }
        // baskın element: en çok eşyası olan
        public static El Dom(Func<string, int> cnt)
        {
            El best = El.None; int bn = 0;
            foreach (var e in Elements.All) { int n = ElCount(cnt, e); if (n > bn) { bn = n; best = e; } }
            return best;
        }
        // oyuncunun aldığı hasar çarpanı: kendi elementini yenen elemente karşı kırılgan
        public static float WeakMult(Func<string, int> cnt, El atk)
        {
            float m = 1;
            foreach (var e in Elements.All) if (atk != El.None && Elements.Beats(atk) == e) m += 0.25f * ElCount(cnt, e);
            return m;
        }
    }

    public class TTSim
    {
        // ---------- tohumdan harita düzeni (herkes aynısını kurar) ----------
        public static Func<double> Rng(long seed) { long x = seed % 2147483647; if (x == 0) x = 7; return () => (x = x * 16807 % 2147483647) / 2147483647.0; }
        // Sahnede elle kurulmuş bir dünya (TTLevel) varsa sandık/ışınlayıcı yerleri oradan gelir.
        // Sim Unity'den bağımsız kalsın diye sahneye doğrudan bakmaz; TTGame bu kancayı bağlar.
        public static Func<long, Layout> LayoutOverride;
        public static Layout MakeLayout(long seed) => LayoutOverride != null ? LayoutOverride(seed) : MakeProcLayout(seed);
        // tohumdan rastgele düzen (web sürümüyle aynı)
        public static Layout MakeProcLayout(long seed)
        {
            var R = Rng(seed); var L = new Layout(); float A = TT.ARENA;
            for (int i = 0; i < 34; i++)
            {
                double a = R() * Math.PI * 2, d = 7 + R() * (A - 10);
                var rk = new Rock { x = (float)(Math.Cos(a) * d), z = (float)(Math.Sin(a) * d), r = (float)(0.8 + R() * 1.8), h = (float)(1 + R() * 5) };
                rk.pillar = R() < 0.3; rk.rot = (float)(R() * 6);
                L.rocks.Add(rk);
                L.blockers.Add((rk.x, rk.z, rk.BlockR, rk.BlockTop));
            }
            bool free(double x, double z, double m) { foreach (var r in L.rocks) if (Math.Sqrt((r.x - x) * (r.x - x) + (r.z - z) * (r.z - z)) <= r.r + m) return false; return true; }
            int t = 0; bool has = false;
            while (!has && t++ < 200) { double a = R() * Math.PI * 2, d = 24 + R() * 12, x = Math.Cos(a) * d, z = Math.Sin(a) * d; if (free(x, z, 6)) { L.tele = new Vector2((float)x, (float)z); has = true; } }
            t = 0;
            while (L.chests.Count < 9 && t++ < 600)
            {
                double a = R() * Math.PI * 2, d = 6 + R() * (A - 8), x = Math.Cos(a) * d, z = Math.Sin(a) * d;
                if (!free(x, z, 2)) continue;
                bool ok = true; foreach (var c in L.chests) if (Math.Sqrt((c.x - x) * (c.x - x) + (c.y - z) * (c.y - z)) <= 6) { ok = false; break; }
                if (ok && Math.Sqrt((L.tele.x - x) * (L.tele.x - x) + (L.tele.y - z) * (L.tele.y - z)) > 6) L.chests.Add(new Vector2((float)x, (float)z));
            }
            return L;
        }

        // ---------- durum ----------
        public long seed; public int stage = 1, nid = 1; public float t, credits = 25;
        public string phase = "play";   // play (dalgalar), tele (titan), clear (bölge temiz), over
        public int wave;                // şu anki dalga (1..TT.WAVES); 0 = bölüm yeni başladı
        public bool over;
        public List<SimPlayer> players = new List<SimPlayer>();
        public List<SimFoe> foes = new List<SimFoe>();
        public List<SimShot> shots = new List<SimShot>();
        List<(float x, float z, float r, float top)> blockers = new List<(float, float, float, float)>();

        // mermi bu karede (ax,ay,az)->(bx,by,bz) giderken bir engele girdi mi? Hızlı mermi içinden atlamasın diye doğru parçası ile bakılır.
        bool HitsBlocker(float ax, float ay, float az, float bx, float by, float bz, out Vector3 at)
        {
            at = default;
            float sx = bx - ax, sz = bz - az, len2 = sx * sx + sz * sz;
            foreach (var c in blockers)
            {
                float u = len2 > 1e-6f ? Mathf.Clamp01(((c.x - ax) * sx + (c.z - az) * sz) / len2) : 1;
                float px = ax + sx * u, pz = az + sz * u, py = ay + (by - ay) * u;
                if (py > c.top) continue;
                float dx = px - c.x, dz = pz - c.z;
                if (dx * dx + dz * dz < c.r * c.r) { at = new Vector3(px, py, pz); return true; }
            }
            return false;
        }
        public List<SimPool> pools = new List<SimPool>();
        public List<SimChest> chests = new List<SimChest>();
        public SimTele tele = new SimTele();
        public List<int> choosing = new List<int>();
        FoeKind? nextFoe;
        readonly System.Random rnd = new System.Random();
        float Rnd(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        float R01() => (float)rnd.NextDouble();
        T Pick<T>(IList<T> a) => a[rnd.Next(a.Count)];
        static float D2(float ax, float az, float bx, float bz) => Mathf.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        static float D2(SimPlayer p, SimFoe f) => D2(p.pos.x, p.pos.z, f.x, f.z);
        static float D2(SimFoe a, SimFoe b) => D2(a.x, a.z, b.x, b.z);
        static float D2(SimPlayer a, SimPlayer b) => D2(a.pos.x, a.pos.z, b.pos.x, b.pos.z);
        public float Diff => 1 + (stage - 1) * 0.7f + t / 160f;

        readonly List<FxEvent> outFx = new List<FxEvent>();
        void Fx(FxK k, int id = 0, int pid = -1, float x = 0, float y = 0, float z = 0, El el = El.None, int amt = 0, int a = 0, int b = 0, float yaw = 0, float mul = 0, string s = null)
            => outFx.Add(new FxEvent { k = (byte)k, id = id, pid = pid, x = x, y = y, z = z, el = (byte)el, amt = amt, a = a, b = b, yaw = yaw, mul = mul, s = s ?? "" });
        public List<FxEvent> TakeFx() { var l = new List<FxEvent>(outFx); outFx.Clear(); return l; }

        public TTSim(IList<(string name, int look)> ps)
        {
            seed = 1 + rnd.Next(1, 1000000000);
            for (int i = 0; i < ps.Count; i++) players.Add(new SimPlayer { id = i, name = ps[i].name, look = ps[i].look });
            SetupStage();
        }
        void SetupStage()
        {
            var L = MakeLayout(seed);
            blockers = L.blockers;
            t = 0; wave = 0; phase = "play"; foes.Clear(); shots.Clear(); pools.Clear(); credits = 25; nextFoe = null;
            float pm = 1 + 0.5f * (players.Count - 1);              // herkese eşya çıktığı için kalabalıkta sandık pahalı
            chests.Clear();
            for (int i = 0; i < L.chests.Count; i++) chests.Add(new SimChest { id = i, x = L.chests[i].x, z = L.chests[i].y, cost = Mathf.RoundToInt(TT.ChestCost(stage) * pm) });
            foreach (var p in players) p.rr = Mathf.RoundToInt(10 * (1 + (stage - 1) * 0.6f));
            tele = new SimTele { x = L.tele.x, z = L.tele.y };
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i]; float a = i * 1.6f;
                p.pos = new Vector3(Mathf.Cos(a) * 2.5f, 0, Mathf.Sin(a) * 2.5f);
                if (p.down) { p.down = false; p.hp = 1; }
                var st = Stats.Of(p); p.max = st.max; p.hp = Mathf.Max(p.hp, Mathf.Round(st.max * 0.6f));
            }
        }

        // ---------- düşman doğur ----------
        SimFoe SpawnFoe(FoeKind k, float nx, float nz, bool boss = false, float rad = 0)
        {
            var F = Foes.Get(k); float D = Diff; int np = players.Count;
            float x = 0, z = 0; int tr = 0;
            do { float a = R01() * Mathf.PI * 2, r = rad > 0 ? rad : Rnd(16, 28); x = nx + Mathf.Cos(a) * r; z = nz + Mathf.Sin(a) * r; } while (Mathf.Sqrt(x * x + z * z) > TT.ARENA - 2 && tr++ < 20);
            float h = Mathf.Sqrt(x * x + z * z); if (h > TT.ARENA - 2) { float s = (TT.ARENA - 3) / h; x *= s; z *= s; }
            bool elite = !boss && D > 1.6f && R01() < Mathf.Min(0.25f, (D - 1.4f) * 0.12f);
            float hpMul = D * (1 + 0.35f * (np - 1)) * (elite ? 3 : 1);
            var f = new SimFoe { id = nid++, k = k, el = F.rotate ? Pick(Elements.All) : F.el, x = x, y = F.fly ? 2.5f : 0, z = z, hp = Mathf.Round(F.hp * hpMul), cd = Rnd(0.5f, 1.5f), elite = elite, boss = boss };
            f.max = f.hp;
            foes.Add(f);
            Fx(FxK.Spawn, f.id, x: x, z: z, el: f.el);
            return f;
        }

        // ---------- ana tik ----------
        public void Tick(float dt, Dictionary<int, (Vector3 pos, float yaw)> ppos)
        {
            if (phase == "over") return;
            // sandık seçimi açıkken dünya durur (herkes seçene kadar)
            foreach (var p in players) if (ppos.TryGetValue(p.id, out var q)) { p.pos = q.pos; p.yaw = q.yaw; }
            choosing = players.Where(p => p.offers.Count > 0).Select(p => p.id).ToList();
            if (choosing.Count > 0) return;
            t += dt;
            float D = Diff;
            var alive = players.Where(p => !p.down).ToList();
            foreach (var p in players)
            {
                if (!ppos.TryGetValue(p.id, out var q)) continue;
                float moved = D2(q.pos.x, q.pos.z, p.pos.x, p.pos.z);
                p.still = moved < 0.02f ? p.still + dt : 0;
            }
            // oyuncu: yenilenme, eşya yan etkileri, canlandırma
            foreach (var p in players)
            {
                var st = Stats.Of(p); p.max = st.max;
                if (p.down)
                {
                    bool helper = alive.Any(o => D2(o, p) < 2.2f);
                    p.rev = helper ? p.rev + dt : Mathf.Max(0, p.rev - dt * 0.5f);
                    if (p.rev >= 3) { p.down = false; p.rev = 0; p.hp = Mathf.Round(p.max * 0.4f); Fx(FxK.Revive, pid: p.id); }
                    continue;
                }
                p.hp = Mathf.Min(p.max, p.hp + st.regen * dt);
                // Şimşek Ayakkabı: durursan statik
                if (p.Cnt("boots") > 0 && p.still > 1.2f) { p.still = 0.6f; HurtP(p, 3 * p.Cnt("boots"), El.Shock, "Statik!"); }
                // Kan Bağı: uzaklaşınca ikiniz de can kaybı
                if (p.Cnt("bond") > 0) foreach (var o in alive) if (o != p && D2(p, o) > 18) { p.hp -= 1.6f * p.Cnt("bond") * dt; o.hp -= 1.6f * p.Cnt("bond") * dt; }
                if (p.hp <= 0) DownP(p);
            }
            if (!players.Any(p => !p.down)) { phase = "over"; over = true; Fx(FxK.Over); return; }
            // yönetmen: krediyle düşman çağır
            int cap = 14 + players.Count * 5 + Mathf.FloorToInt(D * 2);
            credits += dt * (0.8f + 0.4f * players.Count) * D * (phase == "tele" ? 1.6f : 1);
            if (foes.Count < cap && credits > 1)
            {
                // sıradaki düşman bir kez seçilir ve kredi yetene kadar beklenir (ucuz olan hep öne geçmesin)
                if (nextFoe == null)
                {
                    var w = new List<(FoeKind k, float w)> { (FoeKind.Imp, 3), (FoeKind.Blob, 3), (FoeKind.Wisp, 3), (FoeKind.Golem, D > 1.25f ? 2 : 0) };
                    for (int i = 0; i < w.Count; i++) { int c = foes.Count(f => f.k == w[i].k); w[i] = (w[i].k, w[i].w / (1 + c * 0.35f)); }   // sahada çok olanın şansı düşer
                    float r = R01() * w.Sum(x => x.w);
                    foreach (var x in w) { r -= x.w; if (r < 0) { nextFoe = x.k; break; } }
                    if (nextFoe == null) nextFoe = FoeKind.Imp;
                }
                float cost = Foes.Get(nextFoe.Value).cost * 6;
                var al = players.Where(p => !p.down).ToList();
                if (credits >= cost && al.Count > 0) { credits -= cost; var near = Pick(al); SpawnFoe(nextFoe.Value, near.pos.x, near.pos.z); nextFoe = null; }
            }
            // düşmanlar
            foreach (var f in foes.ToArray()) FoeTick(f, dt);
            // düşman mermileri
            foreach (var s in shots)
            {
                var tgt = players.FirstOrDefault(p => p.id == s.tgt);
                if (tgt != null && !tgt.down && tgt.Cnt("magnet") > 0)        // Mıknatıs Kalp: mermi sana kayar
                {
                    float dx = tgt.pos.x - s.x, dy = tgt.pos.y + 1 - s.y, dz = tgt.pos.z - s.z, l = Mathf.Max(0.001f, Mathf.Sqrt(dx * dx + dy * dy + dz * dz)), sp = Mathf.Sqrt(s.vx * s.vx + s.vy * s.vy + s.vz * s.vz);
                    float k = Mathf.Min(1, dt * 1.6f * tgt.Cnt("magnet"));
                    s.vx += (dx / l * sp - s.vx) * k; s.vy += (dy / l * sp - s.vy) * k; s.vz += (dz / l * sp - s.vz) * k;
                }
                float ox = s.x, oy = s.y, oz = s.z;
                s.x += s.vx * dt; s.y += s.vy * dt; s.z += s.vz * dt; s.life -= dt;
                // kaya/sütun: mermi içinden geçmez, çarptığı yerde patlar
                if (HitsBlocker(ox, oy, oz, s.x, s.y, s.z, out var hit)) { s.life = 0; Fx(FxK.Pop, x: hit.x, y: hit.y, z: hit.z, el: s.el); continue; }
                foreach (var p in players)
                {
                    if (p.down) continue;
                    float dx = p.pos.x - s.x, dy = p.pos.y + 1 - s.y, dz = p.pos.z - s.z;
                    if (dx * dx + dy * dy + dz * dz < 0.64f) { HurtP(p, s.dmg, s.el); s.life = 0; Fx(FxK.Pop, x: s.x, y: s.y, z: s.z, el: s.el); break; }
                }
                if (s.y < 0) s.life = 0;
            }
            shots.RemoveAll(s => s.life <= 0);
            // lav birikintileri
            foreach (var l in pools) { l.t -= dt; foreach (var f in foes) if (D2(f.x, f.z, l.x, l.z) < 2.2f && !Foes.Get(f.k).fly) DamageFoe(f, 18 * dt, El.Fire, -1, true); }
            pools.RemoveAll(l => l.t <= 0);
            // ölüler
            foreach (var f in foes.ToArray()) if (f.hp <= 0 && !f.dead) KillFoe(f);
            foes.RemoveAll(f => f.dead);
            // dalgalar: her WAVE_TIME saniyede yeni dalga (başında bir yığın düşman), son dalga bitince titan
            if (phase == "play")
            {
                int w = Mathf.Min(TT.WAVES, Mathf.FloorToInt(t / TT.WAVE_TIME) + 1);
                if (w != wave) { wave = w; credits += (4 + 2.5f * wave) * (0.7f + 0.3f * players.Count); Fx(FxK.Wave, amt: wave); }
                if (t >= TT.WAVES * TT.WAVE_TIME) StartBoss();
            }
            // titan ölünce bölge temizlenir, ışınlayıcı açılır
            else if (phase == "tele" && !foes.Any(f => f.boss))
            {
                phase = "clear"; tele.done = true; foreach (var f in foes) f.hp = 0; Fx(FxK.Clear);
            }
        }

        void StartBoss()
        {
            phase = "tele"; tele.on = true;
            var al = players.Where(p => !p.down).ToList();
            var near = al.Count > 0 ? Pick(al) : players[0];
            var b = SpawnFoe(FoeKind.Titan, near.pos.x, near.pos.z, true, 16);   // titan oyuncuların yakınında doğar
            tele.boss = b.id;
            Fx(FxK.Tele);
        }

        SimPlayer Nearest(SimFoe f, out float bd)
        {
            SimPlayer best = null; bd = 1e9f;
            foreach (var p in players) { if (p.down) continue; float d = D2(p, f); if (d < bd) { bd = d; best = p; } }
            return best;
        }
        // uçan yaratık engelin üstündeyse engel onu etkilemez
        static bool Clears(SimFoe f, FoeDef F, (float x, float z, float r, float top) c) => F.fly && f.y > c.top;

        // Önündeki engelin yanından dolaş: gidiş yönü (mx,mz) engel merkezinden uzaklaşan yana bükülür.
        void SteerAround(SimFoe f, FoeDef F, ref float mx, ref float mz)
        {
            const float LOOK = 2.5f;                     // engelin ne kadar yakınından itibaren dönmeye başlasın (m)
            float px = -mz, pz = mx;                     // yönün solu
            float ax = 0, az = 0;
            foreach (var c in blockers)
            {
                if (Clears(f, F, c)) continue;
                float cx = c.x - f.x, cz = c.z - f.z, cd = Mathf.Sqrt(cx * cx + cz * cz), rr = c.r + F.r;
                if (cd > rr + LOOK || cd < 0.001f) continue;
                if (cx * mx + cz * mz <= 0) continue;    // engel arkada
                float lat = cx * px + cz * pz;           // engel yolun ne kadar yanında (+ sol)
                if (Mathf.Abs(lat) > rr + 0.3f) continue; // yolu kesmiyor
                float side = lat > 0.05f ? -1 : lat < -0.05f ? 1 : (f.id % 2 == 0 ? 1 : -1);   // tam karşıdaysa id'ye göre bir yan seç
                float w = Mathf.Clamp01(1 - (cd - rr) / LOOK) * 1.6f;
                ax += px * side * w; az += pz * side * w;
            }
            if (ax == 0 && az == 0) return;
            mx += ax; mz += az;
            float n = Mathf.Max(0.001f, Mathf.Sqrt(mx * mx + mz * mz)); mx /= n; mz /= n;
        }

        // engelin içine girdiyse dışarı it (doğarken içinde çıkarsa da düzelir)
        void PushOutOfBlockers(SimFoe f, FoeDef F)
        {
            foreach (var c in blockers)
            {
                if (Clears(f, F, c)) continue;
                float ox = f.x - c.x, oz = f.z - c.z, d = Mathf.Sqrt(ox * ox + oz * oz), rr = c.r + F.r;
                if (d >= rr) continue;
                if (d < 0.001f) { ox = 1; oz = 0; d = 1; }
                f.x = c.x + ox / d * rr; f.z = c.z + oz / d * rr;
            }
        }

        void FoeTick(SimFoe f, float dt)
        {
            var F = Foes.Get(f.k); float D = Diff;
            foreach (var key in f.st.Keys.ToArray()) { f.st[key] -= dt; if (f.st[key] <= 0) f.st.Remove(key); }
            if (f.burn > 0) { DamageFoe(f, f.burn * dt, El.Fire, -1, true); f.burnT -= dt; if (f.burnT <= 0) f.burn = 0; }
            if (f.hp <= 0) return;
            var p = Nearest(f, out float d); if (p == null) return;
            float slow = (f.Has(Elements.ST_MUD) ? 0.55f : 1) * (f.Has(Elements.ST_SLOW) ? 0.3f : 1);
            f.cd -= dt;
            float dx = p.pos.x - f.x, dz = p.pos.z - f.z, l = Mathf.Max(0.001f, Mathf.Sqrt(dx * dx + dz * dz));
            f.ry = Mathf.Atan2(dx, dz);
            float keep = F.kind != AtkKind.Melee ? F.rng * 0.65f : F.rng * 0.8f;
            float mv = d > keep ? 1 : F.kind == AtkKind.Ranged && d < keep * 0.5f ? -0.6f : 0;
            if (f.Has(Elements.ST_BLIND)) mv = 0;
            float sp = F.spd * slow * (f.elite ? 1.15f : 1);
            float mx = dx / l, mz = dz / l;
            if (mv > 0) SteerAround(f, F, ref mx, ref mz);
            f.x += mx * sp * mv * dt; f.z += mz * sp * mv * dt;
            // ayrışma
            foreach (var o in foes)
            {
                if (o == f) continue;
                float ox = f.x - o.x, oz = f.z - o.z, ol = Mathf.Sqrt(ox * ox + oz * oz), rr = F.r + Foes.Get(o.k).r;
                if (ol < rr && ol > 0.001f) { f.x += ox / ol * (rr - ol) * 0.5f; f.z += oz / ol * (rr - ol) * 0.5f; }
            }
            if (F.fly) f.y = 2.5f + Mathf.Sin(t * 2 + f.id) * 0.4f;
            PushOutOfBlockers(f, F);
            float h = Mathf.Sqrt(f.x * f.x + f.z * f.z); if (h > TT.ARENA) { float s = TT.ARENA / h; f.x *= s; f.z *= s; }
            // saldırı
            if (f.cd <= 0 && !f.Has(Elements.ST_BLIND))
            {
                float dmg = F.dmg * Mathf.Pow(D, 0.65f) * (f.elite ? 1.6f : 1);
                if (F.kind == AtkKind.Melee && d < F.rng + 0.4f)
                {
                    f.cd = f.k == FoeKind.Golem ? 2.4f : 1.2f;
                    Fx(FxK.Swing, f.id);
                    HurtP(p, dmg, f.el);
                }
                else if (F.kind != AtkKind.Melee && d < F.rng)
                {
                    f.cd = F.kind == AtkKind.Boss ? 1.1f : Rnd(1.8f, 2.6f);
                    int n = F.kind == AtkKind.Boss ? 3 : 1;
                    for (int i = 0; i < n; i++)
                    {
                        float sy = f.y + (F.fly ? 0 : F.h * 0.6f), ty = p.pos.y + 1;
                        float ang = (i - (n - 1) / 2f) * 0.18f, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang), vx0 = dx / l, vz0 = dz / l;
                        float vx = vx0 * ca - vz0 * sa, vz = vx0 * sa + vz0 * ca, tt = d / F.shot;
                        shots.Add(new SimShot { id = nid++, x = f.x, y = sy, z = f.z, vx = vx * F.shot, vy = (ty - sy) / Mathf.Max(0.3f, tt), vz = vz * F.shot, el = f.boss ? Pick(Elements.All) : f.el, dmg = dmg * (F.kind == AtkKind.Boss ? 0.6f : 1), life = 3, tgt = p.id });
                    }
                    Fx(FxK.Cast, f.id);
                    if (F.kind == AtkKind.Boss && R01() < 0.25f) f.el = Pick(Elements.All);   // titanın elementi değişir
                }
            }
        }

        void HurtP(SimPlayer p, float amt, El el, string why = null)
        {
            if (p.down) return;
            var st = Stats.Of(p);
            float wm = Stats.WeakMult(p.Cnt, el), a = amt * wm * st.armor;
            p.hp -= a;
            Fx(FxK.Hurt, pid: p.id, amt: Mathf.RoundToInt(a), el: el, a: wm > 1 ? 1 : 0, s: why);
            // Fedakâr Serum: ortağın hasar alınca sen de alırsın
            foreach (var q in players) if (q != p && !q.down && q.Cnt("martyr") > 0) { q.hp -= a * 0.2f * q.Cnt("martyr"); if (q.hp <= 0) DownP(q); }
            if (p.hp <= 0) DownP(p);
        }
        void DownP(SimPlayer p) { if (p.down) return; p.down = true; p.hp = 0; p.rev = 0; Fx(FxK.Down, pid: p.id); }

        // düşmana hasar (element çarpanı + eşyalar)
        float DamageFoe(SimFoe f, float amt, El el, int pid, bool dot = false)
        {
            if (f.hp <= 0) return 0;
            float mul = Elements.Mult(el, f.el), a = amt * mul;
            var p = pid >= 0 && pid < players.Count ? players[pid] : null;
            if (!dot && p != null)
            {
                if (p.Cnt("wave") > 0 && f.Has(Elements.ST_WET)) a *= 1 + 0.4f * p.Cnt("wave");
                if (p.Cnt("bond") > 0 && players.Any(q => q != p && !q.down && D2(q, p) < 12)) a *= 1 + 0.25f * p.Cnt("bond");
            }
            f.hp -= a;
            if (!dot) Fx(FxK.Dmg, f.id, pid, f.x, f.y, f.z, el, Mathf.RoundToInt(a), mul: mul);
            if (p != null && !dot && p.Cnt("martyr") > 0) foreach (var q in players) if (q != p && !q.down) q.hp = Mathf.Min(q.max, q.hp + a * 0.08f * p.Cnt("martyr"));
            if (f.hp <= 0) f.killer = pid;
            return a;
        }
        // element durumu uygula; farklı element varsa tepkime
        void ApplyEl(SimFoe f, El el, int pid, float power = 1)
        {
            if (el == El.None || f.hp <= 0) return;
            foreach (var e in Elements.All)
                if (e != el && f.Has(Elements.StatusBit(e))) { f.st.Remove(Elements.StatusBit(e)); DoReact(f, Reactions.Of(el, e), pid, power); return; }
            f.st[Elements.StatusBit(el)] = 4;
        }
        void DoReact(SimFoe f, React R, int pid, float power)
        {
            if (R == React.None) return;
            float b = (14 + 6 * stage) * power;
            Fx(FxK.React, f.id, pid, f.x, f.y + 1, f.z, a: (int)R);
            List<SimFoe> near(float r) => foes.Where(o => o.hp > 0 && D2(o, f) < r).ToList();
            switch (R)
            {
                case React.Sok: foreach (var o in near(7).Take(6)) { DamageFoe(o, b * 1.4f, El.Shock, pid); Fx(FxK.Zap, a: f.id, b: o.id); } break;
                case React.Buhar: DamageFoe(f, b * 3, El.None, pid); foreach (var o in near(4)) o.st[Elements.ST_BLIND] = 2; break;
                case React.Camur: foreach (var o in near(6)) o.st[Elements.ST_SLOW] = 4; DamageFoe(f, b, El.None, pid); break;
                case React.Patlama: foreach (var o in near(5)) DamageFoe(o, b * 2, El.None, pid); break;
                case React.Lav: pools.Add(new SimPool { x = f.x, z = f.z, t = 6 }); DamageFoe(f, b, El.Fire, pid); break;
                case React.Miknatis:
                    foreach (var o in near(9)) { float l = Mathf.Max(1, D2(o, f)); float m = Mathf.Min(l, 4); o.x += (f.x - o.x) / l * m; o.z += (f.z - o.z) / l * m; }
                    DamageFoe(f, b, El.None, pid); break;
            }
        }
        void KillFoe(SimFoe f)
        {
            f.dead = true;
            var F = Foes.Get(f.k);
            int g = Mathf.RoundToInt(F.gold * (1 + (stage - 1) * 0.5f) * (f.elite ? 3 : 1));
            foreach (var p in players) p.gold += g;
            var kp = f.killer >= 0 && f.killer < players.Count ? players[f.killer] : null;
            if (kp != null) kp.kills++;
            Fx(FxK.Kill, f.id, f.killer, f.x, f.y, f.z, f.el, g, a: f.boss ? 1 : 0);
            // Kor Kalp: öldürülen düşman patlar; yakındaki sahibi de yanar
            if (kp != null && kp.Cnt("ember") > 0)
            {
                int n = kp.Cnt("ember");
                Fx(FxK.Boom, x: f.x, y: f.y + 0.6f, z: f.z, el: El.Fire);
                foreach (var o in foes.ToArray()) if (!o.dead && o.hp > 0 && D2(o, f) < 4 + n) { DamageFoe(o, 25 * n * (1 + (stage - 1) * 0.4f), El.Fire, kp.id); ApplyEl(o, El.Fire, kp.id); }
                foreach (var p in players) if (!p.down && D2(p, f) < 3.5f) HurtP(p, 6 * n, El.Fire, "Kor Kalp!");
            }
            if (f.boss) Fx(FxK.BossDown);
        }

        // ---------- oyuncu eylemleri ----------
        public enum ActT : byte { Hit, Alt, Quake, Chest, PickItem, Reroll, Tele, Next }
        string[] RollOffer() { var pool = Items.All.Select(i => i.key).ToList(); var o = new string[3]; for (int i = 0; i < 3; i++) { int j = rnd.Next(pool.Count); o[i] = pool[j]; pool.RemoveAt(j); } return o; }

        public void Act(int pid, ActT t, int fid = -1, float yaw = 0, float h = 0, int id = -1, string k = null)
        {
            if (pid < 0 || pid >= players.Count || phase == "over") return;
            var p = players[pid];
            if (p.down && t != ActT.Next) return;
            var st = Stats.Of(p); var el = Stats.Dom(p.Cnt);
            switch (t)
            {
                case ActT.Hit:
                    {
                        var f = foes.FirstOrDefault(x => x.id == fid && x.hp > 0); if (f == null) break;
                        p.hits++;
                        DamageFoe(f, st.dmg, el, pid);
                        ApplyEl(f, el, pid);
                        Procs(p, f);
                        break;
                    }
                case ActT.Alt:
                    {
                        float fwx = -Mathf.Sin(yaw), fwz = -Mathf.Cos(yaw);
                        Fx(FxK.Alt, pid: pid, el: el, x: p.pos.x, z: p.pos.z, yaw: yaw);
                        bool inCone(SimFoe f, float r, float cos) { float dx = f.x - p.pos.x, dz = f.z - p.pos.z, l = Mathf.Max(0.001f, Mathf.Sqrt(dx * dx + dz * dz)); return l < r && (dx * fwx + dz * fwz) / l > cos; }
                        var live = foes.Where(f => f.hp > 0).ToList();
                        if (el == El.None) { var f = live.FirstOrDefault(x => x.id == fid); if (f != null) { DamageFoe(f, st.dmg * 3.2f, El.None, pid); Procs(p, f); } }
                        else if (el == El.Fire) foreach (var f in live.Where(f => inCone(f, 8, 0.6f))) { DamageFoe(f, st.dmg * 1.6f, El.Fire, pid); f.burn = Mathf.Max(f.burn, 8 + 4 * p.Cnt("kidney")); f.burnT = 4; ApplyEl(f, El.Fire, pid); }
                        else if (el == El.Water) foreach (var f in live.Where(f => inCone(f, 10, 0.4f))) { DamageFoe(f, st.dmg * 1.2f, El.Water, pid); if (!f.boss) { f.x += fwx * 4; f.z += fwz * 4; } ApplyEl(f, El.Water, pid); }
                        else if (el == El.Earth) foreach (var f in live.Where(f => D2(p, f) < 7 && !Foes.Get(f.k).fly)) { DamageFoe(f, st.dmg * 2, El.Earth, pid); ApplyEl(f, El.Earth, pid); }
                        else if (el == El.Shock)
                        {
                            int i = 0;
                            foreach (var f in live.Where(f => inCone(f, 22, 0.75f)).OrderBy(f => D2(p, f)).Take(4).ToList())
                            { DamageFoe(f, st.dmg * 1.5f, El.Shock, pid); ApplyEl(f, El.Shock, pid); Fx(FxK.Zap, pid: i == 0 ? pid : -1, b: f.id, a: -1); i++; }
                        }
                        break;
                    }
                case ActT.Quake:
                    {
                        int n = p.Cnt("quake"); if (n == 0) break;
                        float hh = Mathf.Min(12, h);
                        Fx(FxK.Quake, pid: pid, x: p.pos.x, z: p.pos.z, amt: n);
                        foreach (var f in foes.Where(f => f.hp > 0 && D2(p, f) < 4 + n * 1.5f && !Foes.Get(f.k).fly).ToList()) { DamageFoe(f, (10 + hh * 4) * n, El.Earth, pid); ApplyEl(f, El.Earth, pid); }
                        break;
                    }
                case ActT.Chest:
                    {
                        var c = chests.FirstOrDefault(x => x.id == id);
                        if (c == null || c.open || p.gold < c.cost || D2(p.pos.x, p.pos.z, c.x, c.z) > 3.5f) { Fx(FxK.NoGold, pid: pid); break; }
                        p.gold -= c.cost; c.open = true;
                        // herkes aynı 3 eşyayı görür, her oyuncu kendine birini alır
                        var opts = RollOffer();
                        foreach (var q in players) q.offers.Add((string[])opts.Clone());
                        Fx(FxK.Offer, pid: pid, id: c.id, s: string.Join(",", opts));
                        break;
                    }
                case ActT.PickItem:
                    {
                        if (p.offers.Count == 0 || Array.IndexOf(p.offers[0], k) < 0) break;
                        p.offers.RemoveAt(0);
                        p.items[k] = p.Cnt(k) + 1;
                        var ns = Stats.Of(p); if (ns.max > p.max) p.hp += ns.max - p.max; p.max = ns.max; p.hp = Mathf.Min(p.hp, p.max);
                        Fx(FxK.Item, pid: pid, amt: p.items[k], s: k);
                        break;
                    }
                case ActT.Reroll:
                    {
                        if (p.offers.Count == 0) break;
                        if (p.gold < p.rr) { Fx(FxK.NoGold, pid: pid); break; }
                        p.gold -= p.rr; p.rr *= 2;                     // her seferinde fiyat ikiye katlanır
                        p.offers[0] = RollOffer();
                        Fx(FxK.Reroll, pid: pid);
                        break;
                    }
                case ActT.Tele:
                    break;   // titan artık son dalgadan sonra kendiliğinden gelir (StartBoss)
                case ActT.Next:
                    if (phase != "clear" || D2(p.pos.x, p.pos.z, tele.x, tele.z) > 5) break;
                    stage++; seed = 1 + rnd.Next(1, 1000000000);
                    SetupStage();
                    Fx(FxK.Stage, amt: stage);
                    break;
            }
        }
        // vuruş eşyaları
        void Procs(SimPlayer p, SimFoe f)
        {
            int k = p.Cnt("kidney");
            if (k > 0) { f.burn = Mathf.Max(f.burn, 4 * k); f.burnT = 3; if (!f.Has(Elements.ST_BURN)) ApplyEl(f, El.Fire, p.id, 0.6f); }
            int r = p.Cnt("rain");
            if (r > 0) { ApplyEl(f, El.Water, p.id, 0.6f); if (p.hits % 6 == 0) { p.hp = Mathf.Min(p.max, p.hp + 4 * r); Fx(FxK.Heal, pid: p.id, amt: 4 * r); } }
            int c = p.Cnt("coil");
            if (c > 0)
            {
                foreach (var o in foes.Where(o => o != f && o.hp > 0 && D2(o, f) < 6).Take(2).ToList())
                { DamageFoe(o, Stats.Of(p).dmg * 0.5f * c, El.Shock, p.id); ApplyEl(o, El.Shock, p.id, 0.6f); Fx(FxK.Zap, a: f.id, b: o.id); }
                // yan etki: arada ortağını çarpar
                foreach (var q in players) if (q != p && !q.down && D2(q, f) < 6 && R01() < 0.12f * c) { HurtP(q, 4 * c, El.Shock, "Bobin çarptı!"); Fx(FxK.Zap, a: f.id, pid: q.id, b: -1); }
            }
        }
    }
}
