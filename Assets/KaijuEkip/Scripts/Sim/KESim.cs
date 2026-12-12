// Kaiju Ekibi — oyun mantığı. Yalnızca oda sahibinde çalışır (otoriter sunucu).
// Unity sahnesine dokunmaz: yalnızca Vector3/Quaternion/Mathf kullanır. Parça fiziği basit ve kendine ait
// (yerçekimi + zemin/çatı + sürtünme), böylece ağdan kolayca yayınlanır.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KaijuEkip
{
    public class SPlayer
    {
        public int id; public string name;
        public Vector3 pos; public float yaw, pitch;
        public float hp, max; public bool down, gone; public float rev;
        public byte wpn; public bool firing;
        public int hold = -1, holdP = -1; public float lastHit = -9, rocketT;
    }
    public class SPart
    {
        public int id, tier, kt; public Vector3 pos, vel, size; public Quaternion rot = Quaternion.identity; public Vector3 spin;
        public int holder = -1; public float cutHp, cutMax; public bool grounded; public float rotT;
        public int limb = -1;   // kopan uzvun indeksi (görüntü için); 200/201 = gövde sol/sağ yarısı; -1 = kesilmiş parça
    }
    /// <summary>Yerinden kopmuş şehir parçası (duvar, obje, araba): serbest fizik.</summary>
    public class SLoose
    {
        public Vector3 pos, vel, spin; public Quaternion rot; public int holder = -1; public bool grounded, moved = true; public float hitCd;
    }
    public class SBlood { public int id; public Vector3 pos; public float amt; }
    public class SRocket { public int id, pid; public Vector3 pos, vel; public float life; }
    public class SKaiju
    {
        public bool alive; public int type; public Vector3 pos; public float yaw, scale = 1, hp, max;
        public bool[] on; public float[] lhp; public float lmax;
        public int target = -1; public float atkCd = 2, atkT = -1, walk, trampleT, bloodAcc; public Vector3 atkAt; public bool atkPlayer;
        public KaijuDef Def => Kaijus.ALL[type];
        public Quaternion Rot => Quaternion.Euler(0, yaw, 0);
        public Vector3 Fwd => Rot * Vector3.forward;
    }

    public class KESim
    {
        public readonly long seed;
        public readonly KECity city;
        public readonly float[] hp;          // evdeki parçanın canı (koptuysa 0)
        public readonly SLoose[] loose;      // null = yerinde
        public readonly float[] rebuild;     // tamir aletiyle yeniden kurma ilerlemesi 0..1
        public readonly List<int> looseList = new List<int>();
        readonly List<(int i, float t)> breakQ = new List<(int, float)>();
        public bool structDirty = true;
        public readonly List<SPlayer> players = new List<SPlayer>();
        public readonly List<SPart> parts = new List<SPart>();
        public readonly List<SBlood> blood = new List<SBlood>();
        public readonly List<SRocket> rockets = new List<SRocket>();
        public readonly SKaiju kaiju = new SKaiju();
        public readonly int[] upg = new int[KE.UCOUNT];
        public int money, wave;
        public byte phase;               // 0 hazırlık, 1 saldırı, 2 bitti
        public float timer, time;
        public string overWhy = "";
        float moneyAcc, rotT;
        int nextId = 1;
        readonly System.Random rnd;
        readonly List<FxEv> fx = new List<FxEv>();

        public bool Over => phase == 2;
        public int U(Upg u) => upg[(int)u];

        public KESim(long seed, List<string> names, KECity city)
        {
            this.seed = seed;
            rnd = new System.Random((int)(seed * 31 & 0x7fffffff));
            this.city = city;
            hp = city.s.Select(x => x.max).ToArray();
            loose = new SLoose[hp.Length]; rebuild = new float[hp.Length];
            for (int i = 0; i < names.Count; i++)
                players.Add(new SPlayer { id = i, name = names[i], pos = city.spawns[i % city.spawns.Length], hp = KE.P_HP, max = KE.P_HP, yaw = -90 });
            phase = 0; timer = KE.FIRST_PREP; wave = 0;
        }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        void Fx(FxK k, Vector3 a, float f = 0, int i = -1, string s = "") => fx.Add(new FxEv { k = (byte)k, a = a, f = f, i = i, s = s ?? "" });
        public List<FxEv> TakeFx() { var r = new List<FxEv>(fx); fx.Clear(); return r; }

        public float CityFrac()
        {
            float sum = 0; for (int i = 0; i < hp.Length; i++) if (city.s[i].k != SKind.Araba && loose[i] == null) sum += hp[i];
            return city.totalMax > 0 ? sum / city.totalMax : 1;
        }

        // ================= TICK =================
        public void Tick(float dt)
        {
            if (Over) return;
            time += dt;
            foreach (var p in players) if (p.rocketT > 0) p.rocketT -= dt;

            if (phase == 0)
            {
                timer -= dt;
                if (timer <= 0) SpawnKaiju();
            }
            else if (phase == 1) KaijuTick(dt);

            PartsTick(dt);
            PiecesTick(dt);
            RocketsTick(dt);
            for (int n = breakQ.Count - 1; n >= 0; n--)
            {
                var q = breakQ[n]; q.t -= dt; breakQ[n] = q;
                if (q.t <= 0) { breakQ.RemoveAt(n); if (loose[q.i] == null) BreakPiece(q.i, city.s[q.i].pos + city.s[q.i].normal); }
            }
            rotT -= dt;
            if (rotT <= 0) { rotT = 0.5f; RotTick(0.5f); }

            if (CityFrac() < KE.LOSE_CITY) End("ŞEHİR YIKILDI");
            else if (players.Count > 0 && players.All(p => p.down || p.gone)) End("EKİP DÜŞTÜ");
        }
        void End(string why) { phase = 2; overWhy = why; Fx(FxK.Msg, Vector3.zero, 0, -1, why); }

        // ================= KAİJU =================
        void SpawnKaiju()
        {
            wave++;
            var k = kaiju; k.type = (wave - 1) % Kaijus.ALL.Length; var D = k.Def;
            int alive = Mathf.Max(1, players.Count(p => !p.gone));
            k.max = k.hp = D.hp * (1 + 0.45f * (wave - 1)) * (1 + 0.5f * (alive - 1));
            k.scale = 1 + 0.07f * (wave - 1);
            k.on = new bool[D.limbs.Length]; k.lhp = new float[D.limbs.Length];
            k.lmax = k.max * Kaijus.LIMB_HP_FRAC;
            for (int i = 0; i < k.on.Length; i++) { k.on[i] = true; k.lhp[i] = k.lmax * (D.limbs[i].tier == 3 ? 1.4f : D.limbs[i].tier == 1 ? 0.6f : 1f); }
            float a = R(0, 360) * Mathf.Deg2Rad, rr = KE.HALF + 25;
            k.pos = new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
            k.yaw = Mathf.Atan2(-k.pos.x, -k.pos.z) * Mathf.Rad2Deg;
            k.target = -1; k.atkCd = 3; k.atkT = -1; k.alive = true; k.bloodAcc = 0;
            phase = 1;
            Fx(FxK.Wave, k.pos, wave, k.type, D.name);
        }

        public Vector3 LimbWorld(int i)
        {
            var k = kaiju; var L = k.Def.limbs[i];
            return k.pos + k.Rot * (L.pos * k.scale);
        }
        Vector3 BodyWorld() => kaiju.pos + kaiju.Rot * (kaiju.Def.bodyPos * kaiju.scale);

        void KaijuTick(float dt)
        {
            var k = kaiju; if (!k.alive) return; var D = k.Def;
            int legs = 0, legsCut = 0, arms = 0, armsCut = 0;
            for (int i = 0; i < D.limbs.Length; i++)
            {
                if (D.limbs[i].leg) { legs++; if (!k.on[i]) legsCut++; }
                if (D.limbs[i].arm) { arms++; if (!k.on[i]) armsCut++; }
            }
            float spd = D.speed * Mathf.Sqrt(k.scale) * (legs > 0 ? 1 - 0.6f * legsCut / legs : 1);
            float reach = D.reach * k.scale;

            // hedef: en yakın ayakta bina (uzun binalar biraz daha çekici)
            if (k.target < 0 || BuildingIntact(k.target) < 0.25f)
            {
                float best = float.MaxValue; k.target = -1;
                for (int bi = 0; bi < city.b.Count; bi++)
                {
                    if (BuildingIntact(bi) < 0.25f) continue;
                    var b = city.b[bi];
                    float d = Vector2.Distance(new Vector2(b.pos.x, b.pos.z), new Vector2(k.pos.x, k.pos.z)) - b.size.y * 0.6f + R(0, 12);
                    if (d < best) { best = d; k.target = bi; }
                }
            }
            // yakındaki oyuncuya saldırı önceliği
            SPlayer near = null; float nd = reach * 1.25f;
            foreach (var p in players)
            {
                if (p.down || p.gone) continue;
                float d = Flat(p.pos - k.pos).magnitude; if (d < nd) { nd = d; near = p; }
            }
            Vector3 dest = near != null ? near.pos : k.target >= 0 ? city.b[k.target].pos : Vector3.zero;

            if (k.atkT >= 0)
            {
                k.atkT += dt;
                if (k.atkT >= 0.9f)
                {
                    float dmg = D.atkDmg * (1 + 0.1f * (wave - 1)) * (arms > 0 && armsCut == arms ? 0.5f : 1f);
                    Smash(k.atkAt, reach * 0.55f, dmg, 25 + 2 * wave);
                    k.atkT = -1; k.atkCd = D.atkCd;
                }
            }
            else
            {
                var to = Flat(dest - k.pos); float dist = to.magnitude;
                if (dist > 0.1f)
                {
                    float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    k.yaw = Mathf.MoveTowardsAngle(k.yaw, want, 55 * dt);
                }
                float stopAt = near != null ? reach * 0.6f : reach * 0.75f;
                if (dist > stopAt) { k.pos += k.Fwd * spd * dt; k.walk += dt * spd * 0.5f; }
                k.atkCd -= dt;
                if (k.atkCd <= 0 && dist <= reach * 1.1f)
                {
                    k.atkT = 0; k.atkPlayer = near != null;
                    k.atkAt = near != null ? new Vector3(near.pos.x, 0, near.pos.z) : k.pos + k.Fwd * reach * 0.8f;
                }
            }
            // ezme: ayakları altındaki her şey zarar görür
            k.trampleT -= dt;
            if (k.trampleT <= 0)
            {
                k.trampleT = 0.25f;
                foreach (int i in city.Near(k.pos, D.bodyR * k.scale, -1, 22 * k.scale)) DamagePiece(i, city.s[i].k == SKind.Duvar ? 14 : 999, k.pos);
                foreach (int i in looseList)
                {
                    var L = loose[i]; if (L.holder >= 0) continue;
                    var dd = Flat(L.pos - k.pos);
                    if (dd.magnitude < D.bodyR * k.scale) { L.vel += dd.normalized * 7 + Vector3.up * 4; L.grounded = false; }
                }
                foreach (var p in players)
                    if (!p.down && !p.gone && Flat(p.pos - k.pos).magnitude < D.bodyR * k.scale * 0.8f) Hurt(p, 6, k.pos);
            }
        }

        void Smash(Vector3 at, float r, float dmgStruct, float dmgPlayer)
        {
            foreach (int i in city.Near(at, r, -1, 30)) DamagePiece(i, dmgStruct, at);
            foreach (int i in looseList) { var L = loose[i]; if (L.holder < 0 && Flat(L.pos - at).magnitude < r) { L.vel += Flat(L.pos - at).normalized * 6 + Vector3.up * 5; L.grounded = false; } }
            foreach (var p in players)
                if (!p.down && !p.gone) { float d = Flat(p.pos - at).magnitude; if (d < r) Hurt(p, dmgPlayer * (1 - 0.5f * d / r), at); }
            foreach (var pt in parts) if (pt.holder < 0 && Flat(pt.pos - at).magnitude < r) { pt.vel += (Flat(pt.pos - at).normalized * 6 + Vector3.up * 5) / pt.tier; pt.grounded = false; }
            Fx(FxK.Stomp, at, r);
        }

        public void DamageKaiju(int limb, float dmg, int pid)
        {
            var k = kaiju; if (!k.alive || dmg <= 0) return;
            Vector3 at;
            if (limb >= 0 && limb < k.on.Length && k.on[limb])
            {
                k.lhp[limb] -= dmg; at = LimbWorld(limb);
                if (k.lhp[limb] <= 0) Detach(limb);
            }
            else at = BodyWorld();
            k.hp -= dmg;
            k.bloodAcc += dmg;
            if (k.bloodAcc > 220) { k.bloodAcc = 0; AddBlood(new Vector3(at.x + R(-3, 3), 0, at.z + R(-3, 3)), 1.5f); }
            if (k.hp <= 0) KaijuDie();
        }
        void Detach(int i)
        {
            var k = kaiju; k.on[i] = false;
            var L = k.Def.limbs[i]; var at = LimbWorld(i);
            var pt = AddPart(L.tier, at, L.size * k.scale, k.Rot);
            pt.limb = i;
            pt.vel = k.Rot * new Vector3(Mathf.Sign(L.pos.x + 0.01f) * R(2, 5), R(3, 7), R(-2, 2));
            pt.spin = new Vector3(R(-90, 90), R(-60, 60), R(-90, 90));
            AddBlood(new Vector3(at.x, 0, at.z), 5);
            Fx(FxK.Detach, at, L.size.magnitude * k.scale, i, L.name);
        }
        void KaijuDie()
        {
            var k = kaiju; k.alive = false; var D = k.Def;
            for (int i = 0; i < k.on.Length; i++) if (k.on[i]) Detach(i);
            // gövde iki dev parçaya ayrılır
            var bs = D.bodySize * k.scale; var bw = BodyWorld();
            var half = new Vector3(bs.x * 0.5f, bs.y, bs.z);
            for (int s = -1; s <= 1; s += 2)
            {
                var pt = AddPart(3, bw + k.Rot * new Vector3(s * bs.x * 0.27f, 0, 0), half, k.Rot);
                pt.limb = s < 0 ? 200 : 201;
                pt.vel = k.Rot * new Vector3(s * 3, 2, 0); pt.spin = new Vector3(0, 0, -s * 40);
            }
            AddBlood(new Vector3(k.pos.x, 0, k.pos.z), KE.BLOOD_MAX);
            int bonus = 150 * wave; money += bonus;
            Fx(FxK.KaijuDie, bw, bonus, k.type, D.name);
            phase = 0; timer = KE.PREP;
            foreach (var p in players)
            {
                if (p.gone) continue;
                if (p.down) { p.down = false; p.rev = 0; Fx(FxK.Revived, p.pos, 0, p.id); }
                p.hp = p.max;
            }
        }

        // ================= PARÇALAR =================
        SPart AddPart(int tier, Vector3 pos, Vector3 size, Quaternion rot)
        {
            var pt = new SPart { id = nextId++, tier = Mathf.Clamp(tier, 1, 3), kt = kaiju.type, pos = pos, size = size, rot = rot };
            pt.cutMax = pt.cutHp = KE.PartCutHp(pt.tier, Mathf.Max(1, wave));
            parts.Add(pt); return pt;
        }
        static float HalfHeight(SPart p)
        {
            var r = p.rot; var s = p.size * 0.5f;
            return Mathf.Abs((r * new Vector3(s.x, 0, 0)).y) + Mathf.Abs((r * new Vector3(0, s.y, 0)).y) + Mathf.Abs((r * new Vector3(0, 0, s.z)).y);
        }
        /// <summary>Parçayı yatırır: en kısa kenarı dikey olacak şekilde, mevcut yönüne en yakın açıda.</summary>
        static Quaternion LieRot(SPart p)
        {
            float yaw = p.rot.eulerAngles.y;
            var s = p.size;
            if (s.y <= s.x && s.y <= s.z) return Quaternion.Euler(0, yaw, 0);
            if (s.x <= s.z) return Quaternion.Euler(0, yaw, 90);
            return Quaternion.Euler(90, yaw, 0);
        }
        public static float PartReach(SPart p) => Mathf.Max(p.size.x, Mathf.Max(p.size.y, p.size.z));

        void PartsTick(float dt)
        {
            for (int n = parts.Count - 1; n >= 0; n--)
            {
                var pt = parts[n];
                if (pt.holder >= 0)
                {
                    var hp_ = pt.holder < players.Count ? players[pt.holder] : null;
                    if (hp_ == null || hp_.down || hp_.gone || hp_.hold != pt.id) { pt.holder = -1; if (hp_ != null && hp_.hold == pt.id) hp_.hold = -1; }
                    else
                    {
                        var target = hp_.pos + Vector3.up * (KE.P_EYE - 0.2f) + KE.Fwd(hp_.yaw, hp_.pitch) * (2.2f + PartReach(pt) * 0.55f);
                        float floor = city.GroundBelow(target.x, target.z, target.y - HalfHeight(pt)) + HalfHeight(pt);
                        if (target.y < floor) target.y = floor;
                        pt.vel = Vector3.ClampMagnitude((target - pt.pos) * 10f, 30f);
                        pt.pos += pt.vel * dt;
                        pt.rot = Quaternion.Slerp(pt.rot, Quaternion.Euler(0, hp_.yaw, 0) * LieRot(new SPart { size = pt.size, rot = Quaternion.identity }), 6 * dt);
                        pt.grounded = false;
                        continue;
                    }
                }
                var pp0 = pt.pos;
                pt.vel.y -= 22f * dt;
                pt.pos += pt.vel * dt;
                if (!pt.grounded && pt.spin.sqrMagnitude > 0) pt.rot = Quaternion.Euler(pt.spin * dt) * pt.rot;
                float hh = HalfHeight(pt);
                {
                    float rad = Mathf.Min(pt.size.x, pt.size.z) * 0.4f;
                    int wb = WallHit(ref pt.pos, ref pt.vel, pp0, rad, pt.pos.y - hh, out var wat, out float wsp);
                    if (wb >= 0 && wsp > 6) SmashWall(wb, wat, 1.2f + rad, 6 * pt.tier * wsp * 0.5f);
                }
                float g = city.GroundBelow(pt.pos.x, pt.pos.z, pt.pos.y - hh);
                if (pt.pos.y - hh <= g)
                {
                    if (!pt.grounded)
                    {
                        float impact = -pt.vel.y;
                        pt.rot = LieRot(pt); pt.spin = Vector3.zero;
                        hh = HalfHeight(pt);
                        if (impact > 7f) Impact(pt, impact);
                    }
                    pt.pos.y = g + hh;
                    pt.vel.y = 0;
                    float fr = Mathf.Clamp01(1 - 5f * dt);
                    pt.vel.x *= fr; pt.vel.z *= fr;
                    pt.grounded = true;
                }
                else pt.grounded = false;
                float b = KE.BOUND + 10;
                pt.pos.x = Mathf.Clamp(pt.pos.x, -b, b); pt.pos.z = Mathf.Clamp(pt.pos.z, -b, b);
                if (pt.pos.y < -20) pt.pos.y = 5;

                if (pt.grounded && TrySell(pt)) parts.RemoveAt(n);
            }
        }
        /// <summary>Hareket eden nesne bir binanın yan duvarına girdiyse dışarı iter, hızını yansıtır.
        /// Dönen: bina indeksi (yoksa -1); hit = çarpma noktası, spd = çarpma anındaki yatay hız.</summary>
        int WallHit(ref Vector3 pos, ref Vector3 vel, Vector3 p0, float rad, float bottom, out Vector3 hit, out float spd)
        {
            hit = pos; spd = 0;
            for (int bi = 0; bi < city.b.Count; bi++)
            {
                var b = city.b[bi];
                if (bottom >= b.size.y - 0.25f) continue;              // çatının üstünde
                if (!city.InBuilding(bi, pos.x, pos.z, rad)) continue;
                float hx = b.size.x * 0.5f + rad, hz = b.size.z * 0.5f + rad;
                float dx0 = Mathf.Abs(p0.x - b.pos.x) - hx, dz0 = Mathf.Abs(p0.z - b.pos.z) - hz;
                spd = new Vector2(vel.x, vel.z).magnitude;
                if (dx0 > dz0)
                {
                    float sg = p0.x >= b.pos.x ? 1 : -1;
                    pos.x = b.pos.x + sg * hx; vel.x = -vel.x * 0.3f; vel.z *= 0.6f;
                    hit = new Vector3(b.pos.x + sg * b.size.x * 0.5f, pos.y, pos.z);
                }
                else
                {
                    float sg = p0.z >= b.pos.z ? 1 : -1;
                    pos.z = b.pos.z + sg * hz; vel.z = -vel.z * 0.3f; vel.x *= 0.6f;
                    hit = new Vector3(pos.x, pos.y, b.pos.z + sg * b.size.z * 0.5f);
                }
                return bi;
            }
            return -1;
        }
        /// <summary>Çarpma noktasındaki duvar parçalarına hasar (fırlatılan nesne binaya çarptı).</summary>
        void SmashWall(int bi, Vector3 at, float r, float dmg, int except = -1)
        {
            foreach (int i in city.Near(at, r, at.y - r, at.y + r))
                if (i != except && city.s[i].bld == bi && loose[i] == null) DamagePiece(i, dmg, at - (at - city.b[bi].pos).normalized);
            Fx(FxK.Impact, at, Mathf.Min(3, r));
        }

        void Impact(SPart pt, float speed)
        {
            float r = PartReach(pt) * 0.6f + 1.5f;
            foreach (int i in city.Near(pt.pos, r, pt.pos.y - r, pt.pos.y + r)) DamagePiece(i, 22 * pt.tier, pt.pos);
            foreach (var p in players)
                if (!p.down && !p.gone && (p.pos - pt.pos).magnitude < r + 1) Hurt(p, 14 * pt.tier, pt.pos);
            Fx(FxK.Impact, new Vector3(pt.pos.x, 0, pt.pos.z), r);
        }

        // kamyonun kasası: yerel uzayda
        public static readonly Vector3 BED_C = new Vector3(0, 1.8f, -2.2f), BED_S = new Vector3(3.4f, 3.2f, 5.6f);
        public bool InTruckBed(Vector3 p, float pad)
        {
            var q = Quaternion.Euler(0, city.truckYaw, 0);
            var l = Quaternion.Inverse(q) * (p - city.truckPos) - BED_C;
            return Mathf.Abs(l.x) <= BED_S.x * 0.5f + pad && Mathf.Abs(l.z) <= BED_S.z * 0.5f + pad && l.y > -3 && l.y < 4.5f;
        }
        bool TrySell(SPart pt)
        {
            if (!InTruckBed(pt.pos, 1.2f)) return false;
            int v = Mathf.RoundToInt(KE.PartValue(pt.tier, Mathf.Max(1, wave)) * KE.SellMul(U(Upg.Kamyon)));
            money += v;
            Fx(FxK.Sell, city.truckPos + Vector3.up * 3, v, pt.tier);
            return true;
        }

        void Split(SPart pt, int pieces, int pid)
        {
            if (pt.tier <= 1) { pt.cutHp = pt.cutMax; return; }
            parts.Remove(pt);
            if (pt.holder >= 0 && pt.holder < players.Count && players[pt.holder].hold == pt.id) players[pt.holder].hold = -1;
            // en uzun kenar boyunca böl
            var s = pt.size; int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            for (int i = 0; i < pieces; i++)
            {
                var ns = s; float f = (i + 0.5f) / pieces - 0.5f;
                Vector3 off = Vector3.zero;
                if (ax == 0) { ns.x = s.x / pieces; off.x = f * s.x; } else if (ax == 1) { ns.y = s.y / pieces; off.y = f * s.y; } else { ns.z = s.z / pieces; off.z = f * s.z; }
                if (pieces > 2) ns *= 0.9f;
                var np = AddPart(pt.tier - 1, pt.pos + pt.rot * off + Vector3.up * 0.3f, ns, pt.rot);
                np.kt = pt.kt;
                np.vel = (pt.rot * off).normalized * 2.5f + Vector3.up * 3.5f;
                np.spin = new Vector3(R(-60, 60), R(-60, 60), R(-60, 60));
            }
            AddBlood(new Vector3(pt.pos.x, 0, pt.pos.z), 1.5f * pt.tier);
            Fx(FxK.Split, pt.pos, pt.tier, pid);
        }

        // ================= KAN + ÇÜRÜME =================
        void AddBlood(Vector3 at, float amt)
        {
            at.y = 0;
            foreach (var b in blood)
                if (Flat(b.pos - at).magnitude < KE.BloodRadius(b.amt) * 0.8f)
                {
                    float add = Mathf.Min(amt, KE.BLOOD_MAX - b.amt);
                    b.amt += add; amt -= add;
                    if (amt <= 0.01f) return;
                }
            while (amt > 0.01f)
            {
                float a = Mathf.Min(amt, KE.BLOOD_MAX);
                blood.Add(new SBlood { id = nextId++, pos = at, amt = a });
                amt -= a; at += new Vector3(R(-4, 4), 0, R(-4, 4));
            }
        }
        /// <summary>Yerde duran parçalar ve kan birikintileri çevresini yavaş yavaş çürütür.</summary>
        void RotTick(float dt)
        {
            foreach (var pt in parts)
            {
                if (!pt.grounded || pt.holder >= 0) continue;
                float r = PartReach(pt) * 0.55f + 1.5f;
                foreach (int i in city.Near(pt.pos, r, pt.pos.y - 3, pt.pos.y + 3)) DamagePiece(i, KE.PART_ROT_DPS * pt.tier * dt, pt.pos, true);
            }
            foreach (var b in blood)
            {
                float r = KE.BloodRadius(b.amt);
                foreach (int i in city.Near(b.pos, r, -1, 2.5f)) DamagePiece(i, KE.BLOOD_ROT_DPS * Mathf.Sqrt(b.amt) * dt, b.pos, true);
            }
        }

        // ================= ROKETLER =================
        void RocketsTick(float dt)
        {
            for (int n = rockets.Count - 1; n >= 0; n--)
            {
                var r = rockets[n];
                r.life -= dt;
                var from = r.pos; r.pos += r.vel * dt;
                bool boom = r.life <= 0 || r.pos.y <= 0.1f || Mathf.Abs(r.pos.x) > KE.BOUND + 60 || Mathf.Abs(r.pos.z) > KE.BOUND + 60;
                int hitLimb = -2;
                if (!boom && kaiju.alive)
                {
                    hitLimb = KaijuPointHit(r.pos, 1.0f);
                    if (hitLimb != -2) boom = true;
                }
                if (!boom)
                    for (int bi = 0; bi < city.b.Count; bi++)
                        if (city.InBuilding(bi, r.pos.x, r.pos.z) && r.pos.y < city.b[bi].size.y) { boom = true; break; }
                if (boom) { rockets.RemoveAt(n); Explode(r.pos, r.pid, hitLimb); }
            }
        }
        /// <summary>Nokta kaijunun içinde mi? -2 değil, -1 gövde, 0.. uzuv.</summary>
        public int KaijuPointHit(Vector3 p, float pad)
        {
            var k = kaiju; var D = k.Def; var inv = Quaternion.Inverse(k.Rot);
            var l = inv * (p - k.pos) / k.scale; pad /= k.scale;
            for (int i = 0; i < D.limbs.Length; i++)
            {
                if (!k.on[i]) continue;
                var d = l - D.limbs[i].pos; var h = D.limbs[i].size * 0.5f;
                if (Mathf.Abs(d.x) <= h.x + pad && Mathf.Abs(d.y) <= h.y + pad && Mathf.Abs(d.z) <= h.z + pad) return i;
            }
            var bd = l - D.bodyPos; var bh = D.bodySize * 0.5f;
            if (Mathf.Abs(bd.x) <= bh.x + pad && Mathf.Abs(bd.y) <= bh.y + pad && Mathf.Abs(bd.z) <= bh.z + pad) return -1;
            return -2;
        }
        void Explode(Vector3 at, int pid, int hitLimb)
        {
            float R_ = KE.ROCKET_R, dmg = KE.RocketDmg(U(Upg.Roket));
            if (kaiju.alive)
            {
                if (hitLimb != -2) DamageKaiju(hitLimb, dmg, pid);
                else
                {   // en yakın uzuv/gövde menzildeyse azaltılmış hasar
                    int best = -2; float bd = R_ * 1.4f;
                    float db = (BodyWorld() - at).magnitude - kaiju.Def.bodySize.magnitude * 0.5f * kaiju.scale;
                    if (db < bd) { bd = db; best = -1; }
                    for (int i = 0; i < kaiju.on.Length; i++)
                    {
                        if (!kaiju.on[i]) continue;
                        float d = (LimbWorld(i) - at).magnitude - kaiju.Def.limbs[i].size.magnitude * 0.5f * kaiju.scale;
                        if (d < bd) { bd = d; best = i; }
                    }
                    if (best != -2) DamageKaiju(best, dmg * Mathf.Clamp01(1 - Mathf.Max(0, bd) / (R_ * 1.4f)) * 0.8f, pid);
                }
            }
            // yan etki: şehir de hasar alır
            foreach (int i in city.Near(at, R_, at.y - R_, at.y + R_)) DamagePiece(i, dmg * 0.25f, at);
            foreach (int i in looseList)
            {
                var L = loose[i]; if (L.holder >= 0) continue;
                var d = L.pos - at; float m = d.magnitude;
                if (m < R_) { L.vel += (d.normalized * 10 + Vector3.up * 6) * (1 - m / R_) / KE.Mass(city.s[i].k); L.grounded = false; }
            }
            foreach (var p in players)
                if (!p.down && !p.gone) { float d = (p.pos + Vector3.up - at).magnitude; if (d < R_ * 0.6f) Hurt(p, 15, at); }
            foreach (var pt in parts)
            {
                if (pt.holder >= 0) continue;
                var d = pt.pos - at; float m = d.magnitude;
                if (m < R_) { pt.vel += (d.normalized * 9 + Vector3.up * 6) * (1 - m / R_) / pt.tier; pt.grounded = false; pt.cutHp -= dmg * 0.3f * (1 - m / R_); if (pt.cutHp <= 0) { Split(pt, 2, pid); break; } }
            }
            Fx(FxK.Explosion, at, R_, pid);
        }

        // ================= HASAR =================
        /// <summary>Yerindeki parçaya hasar. rot=true: çürüme (parçayı koparmaz, en az 1 can bırakır).</summary>
        void DamagePiece(int i, float dmg, Vector3 from, bool rot = false)
        {
            if (loose[i] != null || dmg <= 0) return;
            if (city.s[i].k == SKind.Araba) { if (!rot && dmg > 40) BreakPiece(i, from); return; }
            if (rot) { if (hp[i] > 1) { hp[i] = Mathf.Max(1, hp[i] - dmg); structDirty = true; } return; }
            hp[i] = Mathf.Max(0, hp[i] - dmg);
            structDirty = true;
            if (hp[i] <= 0) BreakPiece(i, from);
        }
        /// <summary>Parça yerinden kopar ve serbest kalır. Üstündeki duvar desteksiz kalıp biraz sonra düşebilir.</summary>
        void BreakPiece(int i, Vector3 from)
        {
            if (loose[i] != null) return;
            var d = city.s[i];
            hp[i] = 0; rebuild[i] = 0; structDirty = true;
            var L = new SLoose { pos = d.pos, rot = Quaternion.Euler(0, d.rot, 0) };
            var away = d.k == SKind.Duvar ? d.normal : Flat(d.pos - from).normalized;
            L.vel = away * R(3, 6) + Vector3.up * R(1, 4);
            L.spin = new Vector3(R(-120, 120), R(-60, 60), R(-120, 120));
            loose[i] = L; looseList.Add(i);
            Fx(FxK.Collapse, d.pos, d.k == SKind.Duvar ? 2 : 1, i);
            if (d.above >= 0 && loose[d.above] == null && rnd.NextDouble() < 0.75) breakQ.Add((d.above, R(0.25f, 0.7f)));
        }
        /// <summary>Kopmuş parça yerine döner (gravity ile takma ya da tamir aletiyle yeniden kurma).</summary>
        void ReturnHome(int i, float hpFrac, int pid)
        {
            var L = loose[i]; if (L == null) return;
            if (L.holder >= 0 && L.holder < players.Count && players[L.holder].holdP == i) players[L.holder].holdP = -1;
            loose[i] = null; looseList.Remove(i);
            hp[i] = city.s[i].max * hpFrac; rebuild[i] = 0; structDirty = true;
            Fx(FxK.Rebuilt, city.s[i].pos, 0, pid);
        }
        float BuildingIntact(int bi)
        {
            var b = city.b[bi]; if (b.pieces.Count == 0) return 0;
            int n = 0; foreach (int i in b.pieces) if (loose[i] == null) n++;
            return n / (float)b.pieces.Count;
        }

        // ================= KOPMUŞ PARÇALAR =================
        static float HalfH(Quaternion r, Vector3 size)
        {
            var s = size * 0.5f;
            return Mathf.Abs((r * new Vector3(s.x, 0, 0)).y) + Mathf.Abs((r * new Vector3(0, s.y, 0)).y) + Mathf.Abs((r * new Vector3(0, 0, s.z)).y);
        }
        /// <summary>Kopmuş parçanın yarı yüksekliği; yatan duvar zeminden biraz yukarıda durur (kaldırımın içine gömülmesin).</summary>
        static float LooseHH(Quaternion r, SData d)
        {
            float h = HalfH(r, d.size);
            return d.k == SKind.Duvar ? Mathf.Max(h, 0.3f) : h;
        }
        static Quaternion Lie(Quaternion cur, Vector3 s)
        {
            float yaw = cur.eulerAngles.y;
            if (s.y <= s.x && s.y <= s.z) return Quaternion.Euler(0, yaw, 0);
            if (s.x <= s.z) return Quaternion.Euler(0, yaw, 90);
            return Quaternion.Euler(90, yaw, 0);
        }
        void PiecesTick(float dt)
        {
            for (int n = looseList.Count - 1; n >= 0; n--)
            {
                int i = looseList[n]; var L = loose[i]; var d = city.s[i];
                var p0 = L.pos; var r0 = L.rot;
                if (L.hitCd > 0) L.hitCd -= dt;
                if (L.holder >= 0)
                {
                    var hp_ = L.holder < players.Count ? players[L.holder] : null;
                    if (hp_ == null || hp_.down || hp_.gone || hp_.holdP != i) { L.holder = -1; if (hp_ != null && hp_.holdP == i) hp_.holdP = -1; }
                    else
                    {
                        float reach = Mathf.Max(d.size.x, Mathf.Max(d.size.y, d.size.z));
                        var target = hp_.pos + Vector3.up * (KE.P_EYE - 0.2f) + KE.Fwd(hp_.yaw, hp_.pitch) * (2.2f + reach * 0.55f);
                        float floor = city.GroundBelow(target.x, target.z, target.y - LooseHH(L.rot, d)) + LooseHH(L.rot, d);
                        if (target.y < floor) target.y = floor;
                        L.vel = Vector3.ClampMagnitude((target - L.pos) * 10f, 30f);
                        L.pos += L.vel * dt;
                        // yerine yakınsa evdeki yönüne dön (takmayı kolaylaştırır)
                        bool nearHome = (L.pos - d.pos).magnitude < KE.SNAP_DIST * 1.6f;
                        var want = nearHome ? Quaternion.Euler(0, d.rot, 0) : Quaternion.Euler(0, hp_.yaw, 0);
                        L.rot = Quaternion.Slerp(L.rot, want, 6 * dt);
                        L.grounded = false;
                        L.moved = true;
                        continue;
                    }
                }
                if (L.grounded && L.vel.sqrMagnitude < 0.01f) continue;
                L.vel.y -= 22f * dt;
                L.pos += L.vel * dt;
                if (!L.grounded && L.spin.sqrMagnitude > 0) L.rot = Quaternion.Euler(L.spin * dt) * L.rot;
                // fırlatılan parça kaijuya çarptı mı
                float spd = L.vel.magnitude;
                if (kaiju.alive && spd > 8 && L.hitCd <= 0)
                {
                    int lh = KaijuPointHit(L.pos, Mathf.Max(d.size.x, d.size.z) * 0.4f);
                    if (lh != -2)
                    {
                        float dmg = KE.ThrowDmg(d.k, spd);
                        DamageKaiju(lh, dmg, -1);
                        Fx(FxK.Impact, L.pos, 2, -1);
                        Fx(FxK.ThrowHit, L.pos, dmg, (int)d.k);
                        L.vel = -L.vel * 0.25f + Vector3.up * 2; L.hitCd = 0.6f;
                    }
                }
                float hh = LooseHH(L.rot, d);
                {   // binanın yan duvarına çarpma
                    float rad = Mathf.Min(d.size.x, d.size.z) * 0.4f;
                    int wb = WallHit(ref L.pos, ref L.vel, p0, rad, L.pos.y - hh, out var wat, out float wsp);
                    if (wb >= 0 && wsp > 6 && L.hitCd <= 0)
                    {
                        SmashWall(wb, wat, 1.2f + rad, KE.ThrowDmg(d.k, wsp) * 0.5f, i);
                        L.hitCd = 0.3f; L.spin *= 0.5f;
                    }
                }
                float g = city.GroundBelow(L.pos.x, L.pos.z, L.pos.y - hh);
                if (L.pos.y - hh <= g)
                {
                    if (!L.grounded)
                    {
                        float impact = -L.vel.y;
                        L.rot = Lie(L.rot, d.size); L.spin = Vector3.zero;
                        hh = LooseHH(L.rot, d);
                        if (impact > 10f)
                        {
                            float r = Mathf.Max(d.size.x, d.size.z) * 0.5f + 1f;
                            foreach (var p in players) if (!p.down && !p.gone && (p.pos - L.pos).magnitude < r + 0.5f) Hurt(p, 6 * KE.Mass(d.k), L.pos);
                            Fx(FxK.Impact, new Vector3(L.pos.x, 0, L.pos.z), r * 0.5f);
                        }
                    }
                    L.pos.y = g + hh; L.vel.y = 0;
                    float fr = Mathf.Clamp01(1 - 5f * dt); L.vel.x *= fr; L.vel.z *= fr;
                    if (L.vel.sqrMagnitude < 0.04f) L.vel = Vector3.zero;
                    L.grounded = true;
                }
                else L.grounded = false;
                float bnd = KE.BOUND + 10;
                L.pos.x = Mathf.Clamp(L.pos.x, -bnd, bnd); L.pos.z = Mathf.Clamp(L.pos.z, -bnd, bnd);
                if ((L.pos - p0).sqrMagnitude > 1e-4f || Quaternion.Angle(L.rot, r0) > 0.1f) L.moved = true;
            }
        }
        void Hurt(SPlayer p, float dmg, Vector3 from)
        {
            if (p.down || p.gone) return;
            p.hp -= dmg;
            Fx(FxK.Hurt, from, dmg, p.id);
            if (p.hp <= 0)
            {
                p.hp = 0; p.down = true; p.rev = 0;
                DropAll(p);
                Fx(FxK.Down, p.pos, 0, p.id, p.name);
            }
        }

        // ================= OYUNCU EYLEMLERİ =================
        public void SetPose(int pid, Vector3 pos, float yaw, float pitch, byte wpn, bool firing)
        {
            if (pid < 0 || pid >= players.Count) return;
            var p = players[pid]; if (p.gone) return;
            if (!p.down) p.pos = pos;
            p.yaw = yaw; p.pitch = Mathf.Clamp(pitch, -89, 89); p.wpn = (byte)Mathf.Min(wpn, KE.WCOUNT - 1); p.firing = firing && !p.down;
        }

        public void Act(int pid, KActMsg m)
        {
            if (pid < 0 || pid >= players.Count || Over) return;
            var p = players[pid];
            var t = (ActT)m.t;
            if (t == ActT.Buy) { Buy(pid, m.id); return; }
            if (p.down || p.gone) return;
            switch (t)
            {
                case ActT.Hit: Hit(p, (HitK)m.kind, m.id); break;
                case ActT.Rocket:
                    if (p.wpn != (byte)Wpn.Roket || p.rocketT > 0) return;
                    p.rocketT = KE.RocketCd(U(Upg.Roket)) * 0.9f;
                    var dir = m.d.sqrMagnitude > 0.01f ? m.d.normalized : KE.Fwd(p.yaw, p.pitch);
                    var org = (m.v - (p.pos + Vector3.up * KE.P_EYE)).magnitude < 4 ? m.v : p.pos + Vector3.up * KE.P_EYE;
                    rockets.Add(new SRocket { id = nextId++, pid = pid, pos = org + dir * 0.8f, vel = dir * KE.ROCKET_SPEED, life = 3.5f });
                    break;
                case ActT.Grab when m.kind == 1:
                    {
                        if (p.wpn != (byte)Wpn.Gravity || m.id < 0 || m.id >= hp.Length) return;
                        var d = city.s[m.id];
                        if (loose[m.id] == null)
                        {
                            if (d.k != SKind.Araba) { Fx(FxK.Msg, d.pos, 0, pid, "Yerinde sağlam. Önce kopması lazım."); return; }
                            BreakPiece(m.id, p.pos);   // park etmiş araba: doğrudan kaldır
                        }
                        var L = loose[m.id];
                        if (L.holder >= 0) return;
                        if ((L.pos - p.pos).magnitude > KE.GRAB_RANGE + Mathf.Max(d.size.x, Mathf.Max(d.size.y, d.size.z))) return;
                        DropAll(p);
                        L.holder = pid; p.holdP = m.id; L.grounded = false;
                        break;
                    }
                case ActT.Grab:
                    {
                        if (p.wpn != (byte)Wpn.Gravity) return;
                        var pt = parts.Find(x => x.id == m.id);
                        if (pt == null || pt.holder >= 0) return;
                        if ((pt.pos - p.pos).magnitude > KE.GRAB_RANGE + PartReach(pt)) return;
                        int cap = KE.GravTier(U(Upg.Gravity));
                        if (pt.tier > cap) { Fx(FxK.Msg, pt.pos, 0, pid, $"{KE.TIERNAME[pt.tier]} parça çok ağır! Testere/matkapla böl ya da GRAVİTY KAPASİTESİ'ni yükselt."); return; }
                        DropAll(p);
                        pt.holder = pid; p.hold = pt.id; pt.grounded = false;
                        break;
                    }
                case ActT.Drop:
                case ActT.Throw:
                    {
                        if (p.holdP >= 0)
                        {
                            int i = p.holdP; p.holdP = -1;
                            var L = loose[i]; if (L == null) return;
                            L.holder = -1;
                            var d = city.s[i];
                            if (t == ActT.Drop && d.k != SKind.Araba && (L.pos - d.pos).magnitude <= KE.SNAP_DIST) { ReturnHome(i, KE.SNAP_HP, pid); return; }
                            if (t == ActT.Throw) { var dd = m.d.sqrMagnitude > 0.01f ? m.d.normalized : KE.Fwd(p.yaw, p.pitch); L.vel = dd * (24f / Mathf.Sqrt(KE.Mass(d.k))) + Vector3.up * 3; L.spin = new Vector3(R(-120, 120), R(-60, 60), R(-120, 120)); }
                            else L.vel *= 0.3f;
                            L.grounded = false; L.moved = true;
                            return;
                        }
                        var pt = parts.Find(x => x.id == p.hold); p.hold = -1;
                        if (pt == null) return;
                        pt.holder = -1;
                        if (t == ActT.Throw) { var d = m.d.sqrMagnitude > 0.01f ? m.d.normalized : KE.Fwd(p.yaw, p.pitch); pt.vel = d * (22f / Mathf.Sqrt(pt.tier)) + Vector3.up * 3; pt.spin = new Vector3(R(-120, 120), R(-60, 60), R(-120, 120)); }
                        else pt.vel *= 0.3f;
                        break;
                    }
                case ActT.Revive:
                    {
                        if (m.id < 0 || m.id >= players.Count || m.id == pid) return;
                        var o = players[m.id];
                        if (!o.down || o.gone || (o.pos - p.pos).magnitude > KE.REVIVE_DIST + 1) return;
                        if (time - p.lastHit < KE.HIT_TICK * 0.7f) return;
                        p.lastHit = time;
                        o.rev += KE.HIT_TICK / KE.REVIVE_TIME;
                        if (o.rev >= 1) { o.down = false; o.rev = 0; o.hp = o.max * 0.4f; Fx(FxK.Revived, o.pos, 0, o.id, o.name); }
                        break;
                    }
            }
        }

        void Hit(SPlayer p, HitK kind, int id)
        {
            if (time - p.lastHit < KE.HIT_TICK * 0.7f) return;   // hız sınırı
            p.lastHit = time;
            var w = (Wpn)p.wpn; float dt = KE.HIT_TICK;
            switch (kind)
            {
                case HitK.Limb:
                case HitK.Body:
                    {
                        if (!kaiju.alive) return;
                        float dps = w == Wpn.Lazer ? KE.LazerDps(U(Upg.Lazer)) : w == Wpn.Testere ? KE.SawDps(U(Upg.Testere)) : w == Wpn.Matkap ? KE.DrillKaijuDps(U(Upg.Matkap)) : 0;
                        if (dps <= 0) return;
                        float range = w == Wpn.Lazer ? KE.LAZER_RANGE : 6f;
                        var tgt = kind == HitK.Limb && id >= 0 && id < kaiju.on.Length ? LimbWorld(id) : BodyWorld();
                        if ((tgt - p.pos).magnitude > range + 25 * kaiju.scale) return;
                        DamageKaiju(kind == HitK.Limb ? id : -1, dps * dt, p.id);
                        break;
                    }
                case HitK.Part:
                    {
                        if (w != Wpn.Testere && w != Wpn.Matkap) return;
                        var pt = parts.Find(x => x.id == id); if (pt == null) return;
                        if ((pt.pos - p.pos).magnitude > PartReach(pt) + 6) return;
                        pt.cutHp -= (w == Wpn.Matkap ? KE.DrillPartDps(U(Upg.Matkap)) : KE.SawPartDps(U(Upg.Testere))) * dt;
                        if (pt.cutHp <= 0) Split(pt, w == Wpn.Matkap ? 3 : 2, p.id);
                        break;
                    }
                case HitK.Struct:
                    {
                        if (w != Wpn.Tamir || id < 0 || id >= hp.Length) return;
                        var s = city.s[id];
                        if (s.k == SKind.Araba) return;
                        if ((s.pos - (p.pos + Vector3.up * KE.P_EYE)).magnitude > KE.FIX_RANGE + Mathf.Max(s.size.x, Mathf.Max(s.size.y, s.size.z)) * 0.5f + 3) return;
                        if (loose[id] != null)
                        {   // eksik parça: yerinde yeniden kur (kopmuş hali kaybolur)
                            if (loose[id].holder >= 0) return;
                            rebuild[id] += dt / KE.RebuildTime(U(Upg.Tamir));
                            moneyAcc += 0.4f;
                            if (rebuild[id] >= 1) ReturnHome(id, 0.4f, p.id);
                            break;
                        }
                        if (hp[id] >= s.max) return;
                        float add = Mathf.Min(s.max - hp[id], s.max * KE.FixRate(U(Upg.Tamir)) * dt + 2f);
                        hp[id] += add; structDirty = true;
                        moneyAcc += add * 0.12f;
                        break;
                    }
                case HitK.Blood:
                    {
                        if (w != Wpn.Firca) return;
                        var b = blood.Find(x => x.id == id); if (b == null) return;
                        if (Flat(b.pos - p.pos).magnitude > KE.BRUSH_RANGE + KE.BloodRadius(b.amt) + 2) return;
                        float take = Mathf.Min(b.amt, KE.BrushRate(U(Upg.Firca)) * dt);
                        b.amt -= take; moneyAcc += take * KE.BLOOD_PAY;
                        if (b.amt <= 0.05f) { blood.Remove(b); Fx(FxK.Clean, b.pos, 0, p.id); }
                        break;
                    }
            }
            if (moneyAcc >= 1) { int m = Mathf.FloorToInt(moneyAcc); money += m; moneyAcc -= m; }
        }

        void Buy(int pid, int u)
        {
            if (u < 0 || u >= KE.UCOUNT) return;
            int lvl = upg[u];
            if (lvl >= KE.UMAX) return;
            int cost = KE.UpgCost((Upg)u, lvl);
            if (money < cost) { Fx(FxK.Msg, Vector3.zero, 0, pid, "Yeterli para yok."); return; }
            money -= cost; upg[u]++;
            if ((Upg)u == Upg.Zirh)
                foreach (var p in players) { float add = KE.PlayerMax(upg[u]) - p.max; p.max += add; if (!p.down) p.hp += add; }
            Fx(FxK.Buy, Vector3.zero, upg[u], u, players[pid].name);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        public void DropAll(SPlayer p)
        {
            if (p.hold >= 0) { var pt = parts.Find(x => x.id == p.hold); if (pt != null) pt.holder = -1; p.hold = -1; }
            if (p.holdP >= 0) { var L = loose[p.holdP]; if (L != null) { L.holder = -1; L.grounded = false; } p.holdP = -1; }
        }

        // ================= ANLIK GÖRÜNTÜ =================
        /// <summary>Parça durumları: 0 = kopmuş, 1..255 = yerinde + can oranı.</summary>
        public byte[] StructBytes()
        {
            var b = new byte[hp.Length];
            for (int i = 0; i < hp.Length; i++) b[i] = loose[i] != null ? (byte)0 : (byte)Mathf.Clamp(Mathf.RoundToInt(hp[i] / city.s[i].max * 255), 1, 255);
            return b;
        }
        /// <summary>all=false: yalnızca son gönderimden beri hareket eden kopmuş parçalar.</summary>
        public KSnapMsg Snap(bool all)
        {
            var ls = new List<KLooseSnap>();
            foreach (int i in looseList)
            {
                var L = loose[i];
                if (!all && !L.moved && rebuild[i] <= 0) continue;
                L.moved = false;
                ls.Add(new KLooseSnap { id = i, pos = L.pos, rot = L.rot, holder = (sbyte)L.holder, rb = (byte)Mathf.Clamp(Mathf.RoundToInt(rebuild[i] * 255), 0, 255) });
            }
            var k = kaiju; int mask = 0;
            if (k.on != null) for (int i = 0; i < k.on.Length; i++) if (k.on[i]) mask |= 1 << i;
            return new KSnapMsg
            {
                phase = phase, wave = (byte)wave, timer = timer, city = CityFrac(), money = money,
                upg = upg.Select(x => (byte)x).ToArray(), overWhy = overWhy ?? "",
                kaiju = new KKaijuSnap
                {
                    alive = k.alive, type = (byte)k.type, pos = k.pos, yaw = k.yaw, scale = k.scale,
                    hp = Mathf.CeilToInt(Mathf.Max(0, k.hp)), max = Mathf.CeilToInt(k.max), mask = mask,
                    atk = k.atkT >= 0 ? Mathf.Clamp01(k.atkT / 0.9f) : 0, walk = k.walk,
                },
                players = players.Select(p => new KPlayerSnap
                {
                    id = (byte)p.id, name = p.name, pos = p.pos, yaw = p.yaw, pitch = p.pitch, rev = p.rev,
                    hp = (short)Mathf.CeilToInt(p.hp), max = (short)Mathf.RoundToInt(p.max), down = p.down, gone = p.gone,
                    wpn = p.wpn, firing = p.firing,
                }).ToArray(),
                parts = parts.Select(x => new KPartSnap
                {
                    id = x.id, tier = (byte)x.tier, kt = (byte)x.kt, limb = (byte)(x.limb < 0 ? 255 : x.limb), pos = x.pos, size = x.size, rot = x.rot,
                    holder = (sbyte)x.holder, cut = (byte)Mathf.Clamp(Mathf.RoundToInt(x.cutHp / Mathf.Max(1, x.cutMax) * 255), 0, 255),
                }).ToArray(),
                blood = blood.Select(b => new KBloodSnap { id = b.id, pos = b.pos, amt = b.amt }).ToArray(),
                rockets = rockets.Select(r => r.pos).ToArray(),
                loose = ls.ToArray(), looseAll = all,
            };
        }
    }
}
