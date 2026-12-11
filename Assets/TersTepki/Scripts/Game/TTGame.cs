// Ters Tepki — istemci oyunu: dünya, FPS kontrol, ateş/yetenekler, düşman ve oyuncu sprite'ları, efektler.
// Sunucudan gelen anlık durumu (SnapMsg) çizer; kendi konumunu ve eylemlerini sunucuya yollar.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TersTepki
{
    public class TTGame : MonoBehaviour
    {
        public static TTGame I;
        TTNet net; TTUI ui; TTSfx sfx; Camera cam;

        // ---------- durum ----------
        public bool inGame, paused;
        public int ME;
        public SnapMsg V; public bool hasV;
        Layout L; long builtSeed;
        readonly List<(float x, float z, float r, float top)> colliders = new List<(float, float, float, float)>();
        Transform world, genWorld;   // world: sandık+ışınlayıcı (her bölüm yeniden); genWorld: TTLevel yoksa kodla kurulan dünya
        TTLevel level;
        public float sens = 1f;

        // yerel oyuncu
        public struct Me { public Vector3 pos; public float vy, yaw, pitch, dashT, dashCd, altCd, fireT, peakY, spd, stun, bob; public bool ground; public Vector3 dash; }
        public Me me;
        float poseT;

        // görseller
        class FoeView { public GameObject go; public SpriteRenderer sr; public Sprite[] fr; public Transform body; public FoeKind k; public El el; public float hgt, flash, atkT, born; public bool elite, boss, dying, fly; public Vector3 pos, target; public int hp, max, st; public float dieT; public bool burn; public GameObject ring, shadow; }
        class PlayerView { public GameObject go; public SpriteRenderer sr; public Sprite[] fr; public int look; public float walk, shootT; public GameObject aura; public Vector3 pos; }
        readonly Dictionary<int, FoeView> foeViews = new Dictionary<int, FoeView>();
        readonly Dictionary<int, PlayerView> playerViews = new Dictionary<int, PlayerView>();
        readonly Dictionary<int, GameObject> shotViews = new Dictionary<int, GameObject>();
        readonly List<GameObject> poolViews = new List<GameObject>();
        class ChestView { public GameObject go; public Transform lid; public GameObject beam, glow; public bool open; public int cost; }
        readonly List<ChestView> chestViews = new List<ChestView>();
        GameObject teleCore, teleRing; Light teleLight;

        // ---------- yardımcılar ----------
        static Material litMat(Color c) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.08f); return m; }
        static readonly Dictionary<Color, Material> glowCache = new Dictionary<Color, Material>();
        public static Material GlowMat(Color c)
        {
            if (glowCache.TryGetValue(c, out var m)) return m;
            var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (!sh) sh = Shader.Find("Unlit/Color");
            m = new Material(sh); m.SetColor("_BaseColor", c); m.color = c;
            glowCache[c] = m; return m;
        }
        static Material spriteMat;
        public static Material SpriteMat()
        {
            if (spriteMat) return spriteMat;
            var sh = Shader.Find("Sprites/Default"); if (!sh) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            spriteMat = new Material(sh);
            return spriteMat;
        }
        static readonly Dictionary<string, Sprite[]> sheetCache = new Dictionary<string, Sprite[]>();
        // yan yana n kareli şerit -> Sprite dizisi (pivot: alt orta, yükseklik = worldH)
        public static Sprite[] Sheet(string name, int n, float worldH)
        {
            string key = name + "|" + worldH;
            if (sheetCache.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("TTSprites/" + name);
            if (!tex) { Debug.LogWarning("Sprite yok: " + name); tex = Texture2D.whiteTexture; n = 1; }
            tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
            int w = tex.width / n, h = tex.height;
            s = new Sprite[n];
            for (int i = 0; i < n; i++) s[i] = Sprite.Create(tex, new Rect(i * w, 0, w, h), new Vector2(0.5f, 0f), h / worldH, 0, SpriteMeshType.FullRect);
            sheetCache[key] = s; return s;
        }

        void Awake() { I = this; }
        void OnDestroy() { TTSim.LayoutOverride = null; }
        void Start()
        {
            net = TTNet.I ?? FindFirstObjectByType<TTNet>();
            ui = TTUI.I ?? FindFirstObjectByType<TTUI>();
            sfx = TTSfx.I ?? FindFirstObjectByType<TTSfx>();
            cam = Camera.main;
            level = FindFirstObjectByType<TTLevel>();
            if (level) TTSim.LayoutOverride = level.ToLayout;
            net.OnStartGame += m => { ME = m.you; StartGame(m.seed); };
            net.OnSnap += m => { V = m; hasV = true; if (m.seed != builtSeed) BuildWorld(m.seed); };
            net.OnFx += HandleFx;
            net.OnShotFx += m => { if (m.pid != ME) { Tracer(m.a, m.b, (El)m.el); if (playerViews.TryGetValue(m.pid, out var pv)) pv.shootT = 0.14f; } };
            net.OnLeft += () => { EndGame(); ui.ShowMenu("Bağlantı koptu."); };
            BuildWorld(12345);     // menü arka planı
        }

        // ================= OYUN AKIŞI =================
        public void StartGame(long seed)
        {
            inGame = true; paused = false; hasV = false;
            BuildWorld(seed);
            float a = ME * 1.6f;
            me = new Me { pos = new Vector3(Mathf.Cos(a) * 2.5f, 0, Mathf.Sin(a) * 2.5f), ground = true, pitch = -0.1f };
            me.yaw = Mathf.Atan2(-(L.tele.x - me.pos.x), -(L.tele.y - me.pos.z)) + Mathf.PI * 0.6f;
            ClearViews();
            ui.ShowHud();
            LockMouse(true);
            sfx.Play("start");
        }
        public void EndGame()
        {
            inGame = false; paused = false; hasV = false;
            ClearViews();
            LockMouse(false);
        }
        public void LockMouse(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }
        bool Choosing => hasV && V.players != null && ME < V.players.Length && !string.IsNullOrEmpty(V.players[ME].offer);
        public PSnap MyP => V.players[ME];
        public bool HaveMe => hasV && V.players != null && ME < V.players.Length;

        // ================= DÜNYA =================
        // Sahnede TTLevel ("Dünya") varsa sabit dünya oradan gelir, burada yalnızca sandıklar ve ışınlayıcı kurulur.
        // Yoksa eski davranış: her bölümde tohumdan rastgele dünya kodla kurulur.
        void BuildWorld(long seed)
        {
            if (world) Destroy(world.gameObject);
            if (genWorld) Destroy(genWorld.gameObject);
            world = new GameObject("Sandıklar + Işınlayıcı").transform;
            builtSeed = seed; L = TTSim.MakeLayout(seed); colliders.Clear(); chestViews.Clear();
            if (level) level.CollectBlockers(colliders);
            else
            {
                genWorld = new GameObject("Dünya (kodla)").transform;
                TTWorldGen.BuildDecor(genWorld, seed, L, TTWorldGen.RuntimeMats());
                foreach (var b in genWorld.GetComponentsInChildren<TTBlocker>())
                    colliders.Add((b.transform.position.x, b.transform.position.z, b.WorldRadius, b.WorldTop));
            }
            var rnd = TTSim.Rng(seed + 199);
            // sandıklar
            var wood = litMat(new Color32(0xa0, 0x70, 0x40, 255)); var band = litMat(new Color32(0xe0, 0xb0, 0x40, 255));
            for (int i = 0; i < L.chests.Count; i++)
            {
                var c = L.chests[i]; var cv = new ChestView();
                cv.go = new GameObject("Sandık " + i); cv.go.transform.SetParent(world); cv.go.transform.position = new Vector3(c.x, 0, c.y);
                float yaw = (float)rnd() * 360; if (i < L.chestYaw.Count) yaw = L.chestYaw[i];
                cv.go.transform.rotation = Quaternion.Euler(0, yaw, 0);
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>()); b.transform.SetParent(cv.go.transform);
                b.transform.localScale = new Vector3(1.3f, 0.8f, 0.9f); b.transform.localPosition = new Vector3(0, 0.4f, 0); b.GetComponent<Renderer>().sharedMaterial = wood;
                var lidP = new GameObject("Kapak").transform; lidP.SetParent(cv.go.transform); lidP.localPosition = new Vector3(0, 0.8f, -0.45f);
                var lid = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(lid.GetComponent<Collider>()); lid.transform.SetParent(lidP);
                lid.transform.localScale = new Vector3(1.35f, 0.3f, 0.95f); lid.transform.localPosition = new Vector3(0, 0.15f, 0.45f); lid.GetComponent<Renderer>().sharedMaterial = band;
                cv.lid = lidP;
                cv.beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(cv.beam.GetComponent<Collider>()); cv.beam.transform.SetParent(cv.go.transform);
                cv.beam.transform.localScale = new Vector3(0.5f, 6, 0.5f); cv.beam.transform.localPosition = new Vector3(0, 6, 0);
                cv.beam.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color(1f, 0.85f, 0.4f));
                cv.glow = cv.beam;
                chestViews.Add(cv);
                colliders.Add((c.x, c.y, 0.6f, 0.8f));
            }
            // ışınlayıcı
            {
                var T = new GameObject("Işınlayıcı"); T.transform.SetParent(world); T.transform.position = new Vector3(L.tele.x, 0, L.tele.y);
                var baseM = litMat(new Color32(0x4a, 0x4a, 0x5a, 255));
                var bs = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(bs.GetComponent<Collider>()); bs.transform.SetParent(T.transform);
                bs.transform.localScale = new Vector3(6.4f, 0.25f, 6.4f); bs.transform.localPosition = new Vector3(0, 0.25f, 0); bs.GetComponent<Renderer>().sharedMaterial = baseM;
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2;
                    var p = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(p.GetComponent<Collider>()); p.transform.SetParent(T.transform);
                    p.transform.localScale = new Vector3(0.4f, 2.2f, 0.4f); p.transform.localPosition = new Vector3(Mathf.Cos(a) * 2.6f, 1.3f, Mathf.Sin(a) * 2.6f);
                    p.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 14); p.GetComponent<Renderer>().sharedMaterial = baseM;
                }
                teleCore = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(teleCore.GetComponent<Collider>()); teleCore.transform.SetParent(T.transform);
                teleCore.transform.localScale = Vector3.one * 1.3f; teleCore.transform.localPosition = new Vector3(0, 2, 0); teleCore.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color32(0xc0, 0x60, 0xff, 255));
                teleRing = MakeRing(14f, 0.4f, new Color32(0xd0, 0x70, 0xff, 255)); teleRing.transform.SetParent(T.transform); teleRing.transform.localPosition = new Vector3(0, 0.06f, 0);
                teleRing.SetActive(false);
                var lg = new GameObject("Işık"); lg.transform.SetParent(T.transform); lg.transform.localPosition = new Vector3(0, 3, 0);
                teleLight = lg.AddComponent<Light>(); teleLight.type = LightType.Point; teleLight.color = new Color32(0xc0, 0x60, 0xff, 255); teleLight.range = 14; teleLight.intensity = 3;
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(beam.GetComponent<Collider>()); beam.transform.SetParent(T.transform);
                beam.transform.localScale = new Vector3(0.6f, 30, 0.6f); beam.transform.localPosition = new Vector3(0, 30, 0); beam.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color(0.75f, 0.45f, 1f));
                colliders.Add((L.tele.x, L.tele.y, 0.9f, 0.5f));
            }
        }
        static GameObject MakeRing(float r, float w, Color c)
        {
            var go = new GameObject("Halka"); var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 64; lr.widthMultiplier = w; lr.material = SpriteMat(); lr.startColor = lr.endColor = c;
            for (int i = 0; i < 64; i++) { float a = i / 64f * Mathf.PI * 2; lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); }
            return go;
        }
        // ================= HAREKET =================
        const float GRAV = 24;
        public Stats.S MyStats() { var dict = ParseItems(HaveMe ? MyP.items : ""); return Stats.Of(k => dict.TryGetValue(k, out var n) ? n : 0); }
        public El MyEl() { var dict = ParseItems(HaveMe ? MyP.items : ""); return Stats.Dom(k => dict.TryGetValue(k, out var n) ? n : 0); }
        static readonly Dictionary<string, Dictionary<string, int>> itemCache = new Dictionary<string, Dictionary<string, int>>();
        public static Dictionary<string, int> ParseItems(string s)
        {
            s ??= "";
            if (itemCache.TryGetValue(s, out var d)) return d;
            d = new Dictionary<string, int>();
            foreach (var part in s.Split(',')) { var kv = part.Split(':'); if (kv.Length == 2 && int.TryParse(kv[1], out var n)) d[kv[0]] = n; }
            if (itemCache.Count > 200) itemCache.Clear();
            itemCache[s] = d; return d;
        }
        public static int Cnt(string items, string k) => ParseItems(items).TryGetValue(k, out var n) ? n : 0;

        Vector2 Collide(float x, float z, float y)
        {
            foreach (var c in colliders)
            {
                if (y > c.top) continue;
                float dx = x - c.x, dz = z - c.z, d = Mathf.Sqrt(dx * dx + dz * dz), m = c.r + 0.4f;
                if (d < m && d > 0.0001f) { x = c.x + dx / d * m; z = c.z + dz / d * m; }
            }
            float r = Mathf.Sqrt(x * x + z * z); if (r > TT.ARENA) { x *= TT.ARENA / r; z *= TT.ARENA / r; }
            return new Vector2(x, z);
        }
        float GroundAt(float x, float z)
        {
            float g = 0;
            foreach (var c in colliders) if (Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z)) < c.r + 0.1f && c.top < 6) g = Mathf.Max(g, c.top);
            return g;
        }
        void MoveMe(float dt)
        {
            if (!HaveMe || MyP.down) { me.spd = 0; return; }
            var st = MyStats(); var kb = Keyboard.current; if (kb == null) return;
            float ix = 0, iz = 0;
            if (kb.wKey.isPressed) iz -= 1; if (kb.sKey.isPressed) iz += 1; if (kb.aKey.isPressed) ix -= 1; if (kb.dKey.isPressed) ix += 1;
            float il = Mathf.Max(1, Mathf.Sqrt(ix * ix + iz * iz));
            float sy = Mathf.Sin(me.yaw), cy = Mathf.Cos(me.yaw);
            // Unity sol elli: kameranın sağı (-cos, 0, sin)
            float wx = (-ix * cy + iz * sy) / il, wz = (ix * sy + iz * cy) / il;
            if (ix == 0 && iz == 0) { wx = 0; wz = 0; }
            if (me.stun > 0) { me.stun -= dt; wx *= 0.3f; wz *= 0.3f; }
            me.dashCd = Mathf.Max(0, me.dashCd - dt); me.altCd = Mathf.Max(0, me.altCd - dt);
            if (kb.leftShiftKey.isPressed && me.dashCd <= 0)
            {
                me.dashCd = st.dashCd; me.dashT = 0.18f;
                me.dash = new Vector3(wx != 0 || wz != 0 ? wx : -sy, 0, wx != 0 || wz != 0 ? wz : -cy); sfx.Play("dash");
            }
            float vx = wx * st.spd, vz = wz * st.spd;
            if (me.dashT > 0) { me.dashT -= dt; vx = me.dash.x * st.dashLen / 0.18f; vz = me.dash.z * st.dashLen / 0.18f; }
            if (kb.spaceKey.isPressed && me.ground) { me.vy = st.jump; me.ground = false; me.peakY = me.pos.y; sfx.Play("jump"); }
            me.vy -= GRAV * dt; me.pos.y += me.vy * dt;
            var n = Collide(me.pos.x + vx * dt, me.pos.z + vz * dt, me.pos.y);
            me.spd = Mathf.Sqrt((n.x - me.pos.x) * (n.x - me.pos.x) + (n.y - me.pos.z) * (n.y - me.pos.z)) / dt;
            me.pos.x = n.x; me.pos.z = n.y;
            float g = GroundAt(me.pos.x, me.pos.z);
            if (!me.ground) me.peakY = Mathf.Max(me.peakY, me.pos.y);
            if (me.pos.y <= g)
            {
                if (!me.ground)
                {
                    float fall = me.peakY - g;          // iniş: Deprem Taşı
                    if (fall > 2.5f && Cnt(MyP.items, "quake") > 0) { net.SendAct(TTSim.ActT.Quake, h: fall); me.stun = 0.5f; Shake(0.5f); }
                }
                me.pos.y = g; me.vy = 0; me.ground = true; me.peakY = g;
            }
            else if (me.pos.y > g + 0.05f) me.ground = false;
        }

        float shakeA, fovNow = 72;
        public void Shake(float a) { shakeA = Mathf.Max(shakeA, a); }
        void UpdateCamera(float dt)
        {
            Vector3 eye;
            if (HaveMe && MyP.down)
            {                                                            // bayılınca ortağı arkasından izle
                var o = V.players.FirstOrDefault(q => !q.down && q.id != ME);
                Vector3 tp = o.name != null ? o.pos : me.pos;
                var fw = new Vector3(-Mathf.Sin(me.yaw), 0, -Mathf.Cos(me.yaw));
                eye = Vector3.Lerp(cam.transform.position, tp - fw * 5.4f + Vector3.up * 2.6f, Mathf.Min(1, dt * 10));
            }
            else
            {
                me.bob += dt * me.spd * (me.ground ? 1.25f : 0);
                float bob = me.ground ? Mathf.Sin(me.bob * Mathf.PI) * 0.05f * Mathf.Min(1, me.spd / 5) : 0;
                eye = me.pos + new Vector3(0, 1.62f + Mathf.Abs(bob), 0);
            }
            if (shakeA > 0) { eye += new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0) * shakeA; shakeA = Mathf.Max(0, shakeA - dt * 2); }
            cam.transform.position = eye;
            cam.transform.rotation = Quaternion.Euler(-me.pitch * Mathf.Rad2Deg, me.yaw * Mathf.Rad2Deg + 180, 0);   // yaw=0: -Z'ye bakar
            float fovT = me.dashT > 0 ? 84 : 72; fovNow += (fovT - fovNow) * Mathf.Min(1, dt * 12); cam.fieldOfView = fovNow;
        }

        // ================= ATEŞ =================
        public float hitT;
        Vector3 Fwd => cam.transform.forward;
        public Vector3 MuzzlePos() => cam.transform.position + cam.transform.forward * 0.8f + cam.transform.right * 0.02f - cam.transform.up * 0.16f;
        (int id, Vector3 p)? PickFoe(Ray r, float maxD = 90)
        {
            (int, Vector3)? best = null; float bd = maxD;
            foreach (var kv in foeViews)
            {
                var f = kv.Value; if (f.hp <= 0 || f.dying) continue;
                var F = Foes.Get(f.k); float s = f.elite ? 1.3f : 1;
                var c = f.pos + Vector3.up * (F.size * 0.5f * s);
                float t = Vector3.Dot(c - r.origin, r.direction); if (t < 0 || t > bd) continue;
                float d = Vector3.Distance(r.GetPoint(t), c);
                if (d < Mathf.Max(F.r * 1.35f, F.size * 0.38f) * s + 0.3f) { bd = t; best = (kv.Key, r.GetPoint(t)); }
            }
            if (best != null)
            {
                var bp = best.Value.Item2;
                foreach (var c in colliders)
                {   // kaya engeli
                    var q0 = new Vector3(c.x, Mathf.Min(c.top, bp.y), c.z);
                    float tt = Vector3.Dot(q0 - r.origin, r.direction);
                    if (tt > 0 && tt < bd - 1) { var q = r.GetPoint(tt); if (Mathf.Sqrt((q.x - c.x) * (q.x - c.x) + (q.z - c.z) * (q.z - c.z)) < c.r * 0.9f && q.y < c.top) return null; }
                }
            }
            return best;
        }
        void Fire(float dt)
        {
            if (!HaveMe || MyP.down || Cursor.lockState != CursorLockMode.Locked) return;
            var ms = Mouse.current; if (ms == null) return;
            var st = MyStats(); var el = MyEl();
            me.fireT -= dt;
            if (ms.leftButton.isPressed && me.fireT <= 0)
            {
                me.fireT = 1 / st.rate;
                var r = new Ray(cam.transform.position, Fwd); var hit = PickFoe(r);
                var to = hit != null ? hit.Value.p : r.GetPoint(80); var from = MuzzlePos();
                Tracer(from, to, el); sfx.Play("shot", el); ui.vmFire = 0.07f; ui.vmKick = 0.16f;
                net.SendShot(from, to, el);
                if (hit != null) { net.SendAct(TTSim.ActT.Hit, hit.Value.id); hitT = 0.1f; sfx.Play("hit"); }
            }
            if (ms.rightButton.isPressed && me.altCd <= 0)
            {
                me.altCd = TT.P_ALTCD;
                var r = new Ray(cam.transform.position, Fwd); var hit = PickFoe(r);
                net.SendAct(TTSim.ActT.Alt, hit != null ? hit.Value.id : -1, me.yaw);
                ui.vmAlt = 0.35f;
                if (el == El.None && hit != null) Tracer(MuzzlePos(), hit.Value.p, El.None, 3);
            }
        }

        // ================= ETKİLEŞİM =================
        public (int i, int cost)? NearChest()
        {
            if (!hasV || V.chests == null) return null;
            (int, int)? best = null; float bd = 3.2f;
            for (int i = 0; i < L.chests.Count && i < V.chests.Length; i++)
            {
                if (V.chests[i].open) continue;
                float d = Vector2.Distance(new Vector2(me.pos.x, me.pos.z), L.chests[i]);
                if (d < bd) { bd = d; best = (i, V.chests[i].cost); }
            }
            return best;
        }
        public float TeleDist => L == null ? 999 : Vector2.Distance(new Vector2(me.pos.x, me.pos.z), L.tele);
        void Interact()
        {
            if (!HaveMe || MyP.down) return;
            var c = NearChest();
            if (c != null) { if (MyP.gold >= c.Value.cost) net.SendAct(TTSim.ActT.Chest, id: c.Value.i); else { sfx.Play("no"); ui.Banner("Yetersiz altın", "", 0.7f); } return; }
            if (TeleDist < 5 && V.phase == 2) net.SendAct(TTSim.ActT.Next);
        }
        public string PromptText()
        {
            if (!HaveMe || MyP.down) return "";
            var c = NearChest();
            if (c != null) return MyP.gold >= c.Value.cost ? $"<size=30>[E] Sandığı aç · <color=#ffcf4a>{c.Value.cost} altın</color></size>\n<size=17><color=#c8d0d8>Herkes aynı 3 eşyadan kendine birini seçer</color></size>"
                : $"<size=26>Sandık · <color=#ff6a5a>{c.Value.cost} altın gerek</color> <color=#c8d0d8>(sende {MyP.gold})</color></size>";
            if (TeleDist < 5 && V.phase == 2) return "<size=26>[E] Sonraki bölgeye ışınlan</size>";
            return "";
        }

        // ================= KARE DÖNGÜSÜ =================
        void Update()
        {
            float dt = Mathf.Min(0.05f, Time.deltaTime), t = Time.time;
            var kb = Keyboard.current; var ms = Mouse.current;
            if (!inGame)
            {   // menü: yavaş dönen kamera
                cam.transform.position = new Vector3(Mathf.Sin(t * 0.05f) * 30, 14, Mathf.Cos(t * 0.05f) * 30); cam.transform.LookAt(new Vector3(0, 2, 0));
                RunFx(dt); return;
            }
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { if (ui.TabOpen) ui.ShowTab(false); else { paused = !paused; ui.ShowPause(paused); LockMouse(!paused && !Choosing); } }
            bool choosing = Choosing;
            bool frozen = hasV && V.choosing != null && V.choosing.Length > 0;
            if (!paused && !choosing && Cursor.lockState != CursorLockMode.Locked && ms != null && ms.leftButton.wasPressedThisFrame && !ui.PointerOverUI()) LockMouse(true);
            if (choosing && Cursor.lockState == CursorLockMode.Locked) LockMouse(false);
            if (Cursor.lockState == CursorLockMode.Locked && ms != null)
            {
                var d = ms.delta.ReadValue(); float s = 0.0022f * sens;
                me.yaw += d.x * s; me.pitch = Mathf.Clamp(me.pitch + d.y * s, -1.45f, 1.45f);
                ui.vmSway += new Vector2(-d.x * 0.08f, -d.y * 0.06f);
            }
            if (kb != null && !paused)
            {
                if (kb.tabKey.wasPressedThisFrame) ui.ShowTab(true);
                if (kb.tabKey.wasReleasedThisFrame) ui.ShowTab(false);
                if (kb.eKey.wasPressedThisFrame) Interact();
            }
            if (hasV)
            {
                if (!paused && !frozen) { MoveMe(dt); Fire(dt); }
                poseT -= dt;
                if (poseT <= 0) { poseT = 0.05f; net.SendPose(me.pos, me.yaw, me.pitch, me.spd, !me.ground); }
                SyncPlayers(dt, t); SyncFoes(dt, t); SyncWorld(dt, t);
            }
            UpdateCamera(dt);
            if (hitT > 0) hitT -= dt;
            RunFx(dt);
        }

        // ================= GÖRSEL SENKRON =================
        void ClearViews()
        {
            foreach (var v in foeViews.Values) Destroy(v.go); foeViews.Clear();
            foreach (var v in playerViews.Values) Destroy(v.go); playerViews.Clear();
            foreach (var v in shotViews.Values) Destroy(v); shotViews.Clear();
            foreach (var v in poolViews) Destroy(v); poolViews.Clear();
        }
        void SyncPlayers(float dt, float t)
        {
            foreach (var p in V.players)
            {
                if (p.id == ME) continue;                                // kendimizi görmeyiz: FPS
                if (!playerViews.TryGetValue(p.id, out var a))
                {
                    a = new PlayerView { look = p.look };
                    a.go = new GameObject("Oyuncu " + p.name);
                    a.fr = Sheet($"player_{p.look % 4}_{p.id % 4}", 10, 2.0f);
                    var spr = new GameObject("Sprite"); spr.transform.SetParent(a.go.transform, false);
                    a.sr = spr.AddComponent<SpriteRenderer>(); a.sr.sharedMaterial = SpriteMat(); a.sr.sprite = a.fr[0];
                    a.aura = MakeRing(0.65f, 0.1f, Color.white); a.aura.transform.SetParent(a.go.transform, false); a.aura.transform.localPosition = new Vector3(0, 0.05f, 0);
                    a.pos = p.pos;
                    playerViews[p.id] = a;
                    ui.AddNameTag(a.go.transform, p.name, TT.PCOL[p.id % 4]);
                }
                a.pos = Vector3.Lerp(a.pos, p.pos, Mathf.Min(1, dt * 12));
                a.go.transform.position = a.pos;
                // tabela kameraya döner; kare: oyuncunun baktığı yön ile kameraya olan yön arasındaki açı
                var toCam = cam.transform.position - a.pos; toCam.y = 0; float cl = Mathf.Max(0.001f, toCam.magnitude);
                a.sr.transform.rotation = Quaternion.LookRotation(-toCam / cl, Vector3.up);
                float fx = -Mathf.Sin(p.yaw), fz = -Mathf.Cos(p.yaw);
                float dot = (fx * toCam.x + fz * toCam.z) / cl, side = fx * cam.transform.right.x + fz * cam.transform.right.z;
                a.walk += dt * p.spd * 1.4f; a.shootT = Mathf.Max(0, a.shootT - dt);
                int step = p.air ? 0 : p.spd > 0.5f ? Mathf.FloorToInt(a.walk) % 2 : 0;
                int fr = a.shootT > 0 ? 2 : step;
                int f = p.down ? 9 : dot > 0.55f ? fr : dot < -0.55f ? 3 + fr : 6 + fr;
                a.sr.sprite = a.fr[f];
                a.sr.flipX = !p.down && Mathf.Abs(dot) <= 0.55f && side > 0;   // yan kare sola bakar; sağa bakıyorsa aynala
                var el = Stats.Dom(k => Cnt(p.items, k));
                var lr = a.aura.GetComponent<LineRenderer>(); lr.startColor = lr.endColor = el == El.None ? new Color(1, 1, 1, 0) : Elements.Col(el) * new Color(1, 1, 1, 0.5f + Mathf.Sin(t * 4) * 0.2f);
            }
        }
        void SyncFoes(float dt, float t)
        {
            var seen = new HashSet<int>();
            foreach (var r in V.foes)
            {
                seen.Add(r.id);
                foeViews.TryGetValue(r.id, out var f);
                if (f != null && r.k == (byte)FoeKind.Titan && f.el != (El)r.el)
                {   // titanın elementi değişti: yeni renkli sprite
                    f.el = (El)r.el; f.fr = Sheet("titan_" + Elements.Key(f.el), 4, Foes.Get(FoeKind.Titan).size);
                    Burst(f.pos + Vector3.up * 3, Elements.Col(f.el), 30, 8, 0.3f, 0.8f);
                }
                if (f == null)
                {
                    f = MakeFoe(r); foeViews[r.id] = f;
                    Burst(r.pos + Vector3.up * 0.5f, Elements.Col((El)r.el), 12, 4, 0.15f, 0.6f);
                }
                f.target = r.pos; f.hp = r.hp; f.max = r.max; f.st = r.st; f.burn = r.burn;
            }
            foreach (var kv in foeViews.ToList())
            {
                var f = kv.Value; int id = kv.Key;
                if (!seen.Contains(id) && !f.dying) { f.dying = true; f.dieT = 0; }
                if (f.dying)
                {
                    f.dieT += dt; f.body.localScale = Vector3.one * Mathf.Max(0.01f, 1 - f.dieT * 3); f.go.transform.position += Vector3.down * dt;
                    if (f.dieT > 0.35f) { Destroy(f.go); foeViews.Remove(id); ui.RemoveFoeBar(id); }
                    continue;
                }
                var prev = f.pos;
                f.pos = Vector3.Lerp(f.pos, f.target, Mathf.Min(1, dt * 10));
                f.go.transform.position = new Vector3(f.pos.x, f.pos.y, f.pos.z);
                var toCam = cam.transform.position - f.pos; toCam.y = 0;
                if (toCam.sqrMagnitude > 0.0001f) f.body.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                var mv = f.target - prev; bool moving = new Vector2(mv.x, mv.z).magnitude > 0.002f;
                if (moving) { float side = Vector3.Dot(mv, cam.transform.right); if (Mathf.Abs(side) > 0.001f) f.sr.flipX = side > 0; }
                f.atkT = Mathf.Max(0, f.atkT - dt);
                int fr = f.flash > 0 ? 3 : f.atkT > 0 ? 2 : (moving || f.fly ? Mathf.FloorToInt(t * (f.k == FoeKind.Golem || f.k == FoeKind.Titan ? 3 : 6) + id) % 2 : 0);
                f.sr.sprite = f.fr[fr];
                float bob = f.k == FoeKind.Blob ? Mathf.Abs(Mathf.Sin(t * 5 + f.pos.x)) * 0.12f : f.k == FoeKind.Wisp ? Mathf.Sin(t * 3 + id) * 0.15f : moving ? Mathf.Abs(Mathf.Sin(t * 9 + f.pos.z)) * 0.06f : 0;
                f.sr.transform.localPosition = new Vector3(0, bob, 0);
                if (f.fly) { f.shadow.transform.localPosition = new Vector3(0, -f.pos.y + 0.03f, 0); f.ring.transform.localPosition = new Vector3(0, -f.pos.y + 0.05f, 0); }
                if (f.flash > 0) f.flash -= dt;
                if (f.burn && Random.value < dt * 6) Burst(f.pos + Vector3.up, new Color32(0xff, 0x6a, 0x1a, 255), 1, 2, 0.12f, 0.4f);
                if ((f.st & Elements.ST_WET) != 0 && Random.value < dt * 4) Burst(f.pos + Vector3.up * 1.2f, Elements.Col(El.Water), 1, 1, 0.08f, 0.5f);
                if ((f.st & Elements.ST_CHARGE) != 0 && Random.value < dt * 4) Burst(f.pos + Vector3.up, Elements.Col(El.Shock), 1, 3, 0.06f, 0.25f);
                if ((f.st & Elements.ST_MUD) != 0 && Random.value < dt * 3) Burst(f.pos + Vector3.up * 0.3f, Elements.Col(El.Earth), 1, 1, 0.1f, 0.5f);
                if (!f.boss) ui.FoeBar(id, f.pos + Vector3.up * (Foes.Get(f.k).size * (f.elite ? 1.3f : 1) + 0.3f), f.hp, f.max, f.el, f.elite, f.st, Vector3.Distance(f.pos, me.pos));
            }
            // mermiler
            var ss = new HashSet<int>();
            foreach (var s in V.shots)
            {
                ss.Add(s.id);
                if (!shotViews.TryGetValue(s.id, out var m))
                {
                    m = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(m.GetComponent<Collider>());
                    m.transform.localScale = Vector3.one * 0.5f; m.GetComponent<Renderer>().sharedMaterial = GlowMat(Elements.Col((El)s.el));
                    m.transform.position = s.pos; shotViews[s.id] = m;
                }
                m.transform.position = Vector3.Lerp(m.transform.position, s.pos, Mathf.Min(1, dt * 14));
            }
            foreach (var kv in shotViews.ToList()) if (!ss.Contains(kv.Key)) { Destroy(kv.Value); shotViews.Remove(kv.Key); }
            // lav birikintileri
            if (poolViews.Count != V.pools.Length)
            {
                foreach (var p in poolViews) Destroy(p); poolViews.Clear();
                foreach (var p in V.pools)
                {
                    var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(m.GetComponent<Collider>());
                    m.transform.localScale = new Vector3(4.4f, 0.02f, 4.4f); m.transform.position = new Vector3(p.x, 0.06f, p.y);
                    m.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color32(0xff, 0x4a, 0x10, 255)); poolViews.Add(m);
                }
            }
        }
        FoeView MakeFoe(FSnap r)
        {
            var F = Foes.Get((FoeKind)r.k); float hgt = F.size * (r.elite ? 1.3f : 1);
            var f = new FoeView { k = (FoeKind)r.k, el = (El)r.el, elite = r.elite, boss = r.boss, fly = F.fly, hgt = hgt, pos = r.pos, target = r.pos };
            f.go = new GameObject(F.name); f.go.transform.position = r.pos;
            f.body = new GameObject("Gövde").transform; f.body.SetParent(f.go.transform, false);
            f.fr = Sheet(f.k == FoeKind.Titan ? "titan_" + Elements.Key(f.el) : F.key, 4, hgt);
            var spr = new GameObject("Sprite"); spr.transform.SetParent(f.body, false);
            f.sr = spr.AddComponent<SpriteRenderer>(); f.sr.sharedMaterial = SpriteMat(); f.sr.sprite = f.fr[0];
            float R = F.r * (r.elite ? 1.3f : 1);
            f.shadow = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(f.shadow.GetComponent<Collider>()); f.shadow.transform.SetParent(f.go.transform, false);
            f.shadow.transform.localScale = new Vector3(R * 2, 0.005f, R * 2); f.shadow.transform.localPosition = new Vector3(0, 0.03f, 0);
            f.shadow.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color(0.12f, 0.14f, 0.1f));
            f.ring = MakeRing(R * 1.15f, 0.12f, Elements.Col(f.el)); f.ring.transform.SetParent(f.go.transform, false); f.ring.transform.localPosition = new Vector3(0, 0.05f, 0);
            if (r.elite) { var crown = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(crown.GetComponent<Collider>()); crown.transform.SetParent(f.body, false); crown.transform.localPosition = new Vector3(0, hgt + 0.3f, 0); crown.transform.localScale = new Vector3(0.5f, 0.2f, 0.1f); crown.GetComponent<Renderer>().sharedMaterial = GlowMat(new Color32(0xff, 0xcf, 0x4a, 255)); }
            return f;
        }
        void SyncWorld(float dt, float t)
        {
            if (V.chests != null)
                for (int i = 0; i < chestViews.Count && i < V.chests.Length; i++)
                {
                    var c = chestViews[i]; var s = V.chests[i];
                    if (s.open && !c.open) { c.open = true; c.beam.SetActive(false); }
                    if (c.open) c.lid.localRotation = Quaternion.Slerp(c.lid.localRotation, Quaternion.Euler(-110, 0, 0), Mathf.Min(1, dt * 6));
                    else { var mr = c.beam.GetComponent<Renderer>(); c.beam.transform.localScale = new Vector3(0.45f + Mathf.Sin(t * 3 + i) * 0.08f, 6, 0.45f + Mathf.Sin(t * 3 + i) * 0.08f); }
                    c.cost = s.cost;
                    if (!c.open && Vector3.Distance(c.go.transform.position, me.pos) < 30) ui.WorldLabel("c" + i, c.go.transform.position + Vector3.up * 1.8f, $"SANDIK · {s.cost}$", new Color32(0xff, 0xcf, 0x4a, 255));
                }
            if (teleCore)
            {
                teleCore.transform.Rotate(0, dt * (V.teleOn ? 170 : 45), 0);
                teleCore.transform.localPosition = new Vector3(0, 2 + Mathf.Sin(t * 2) * 0.2f, 0);
                teleRing.SetActive(false);   // halkada durma kuralı kalktı (titan dalgadan sonra kendiliğinden gelir)
                teleLight.intensity = V.teleOn ? 6 : 3;
                teleCore.GetComponent<Renderer>().sharedMaterial = GlowMat(V.teleDone ? new Color32(0x60, 0xff, 0x90, 255) : new Color32(0xc0, 0x60, 0xff, 255));
                if (V.teleDone && TeleDist > 7) ui.WorldLabel("tele", new Vector3(L.tele.x, 3.8f, L.tele.y), "E: SONRAKİ BÖLGE", new Color32(0xe0, 0xa0, 0xff, 255));
            }
        }
        public Vector3? FoePos(int id) => foeViews.TryGetValue(id, out var f) ? f.pos + Vector3.up * (f.hgt * 0.5f) : (Vector3?)null;
        public Vector3? PlayerPos(int pid)
        {
            if (pid == ME) return me.pos + Vector3.up;
            if (!hasV) return null;
            foreach (var p in V.players) if (p.id == pid) return p.pos + Vector3.up;
            return null;
        }

        // ================= EFEKTLER =================
        class Fx { public GameObject go; public float life, t; public System.Action<float, float> fn; }
        readonly List<Fx> fxs = new List<Fx>();
        void AddFx(GameObject go, float life, System.Action<float, float> fn) { fxs.Add(new Fx { go = go, life = life, fn = fn }); }
        void RunFx(float dt)
        {
            for (int i = fxs.Count - 1; i >= 0; i--)
            {
                var f = fxs[i]; f.t += dt; float k = f.t / f.life;
                f.fn?.Invoke(Mathf.Min(1, k), dt);
                if (k >= 1) { Destroy(f.go); fxs.RemoveAt(i); }
            }
        }
        public void Tracer(Vector3 a, Vector3 b, El el, float w = 1)
        {
            var go = new GameObject("İz"); var lr = go.AddComponent<LineRenderer>();
            lr.material = SpriteMat(); lr.positionCount = 2; lr.widthMultiplier = 0.08f * w; var c = Elements.Col(el); lr.startColor = c; lr.endColor = c;
            float len = Vector3.Distance(a, b); var dir = (b - a).normalized;
            AddFx(go, Mathf.Max(0.08f, len / 140f), (k, dt) =>
            {
                lr.SetPosition(0, a + dir * (len * Mathf.Max(0, k - 0.35f)));
                lr.SetPosition(1, a + dir * (len * k));
            });
        }
        public void Burst(Vector3 pos, Color col, int n = 10, float spd = 5, float size = 0.12f, float life = 0.6f)
        {
            var mat = GlowMat(col);
            for (int i = 0; i < n; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(m.GetComponent<Collider>());
                m.GetComponent<Renderer>().sharedMaterial = mat; m.transform.position = pos; m.transform.localScale = Vector3.one * size;
                var v = new Vector3((Random.value - 0.5f) * spd, Random.value * spd, (Random.value - 0.5f) * spd);
                AddFx(m, life * (0.6f + Random.value * 0.6f), (k, dt) => { v.y -= 12 * dt; m.transform.position += v * dt; m.transform.localScale = Vector3.one * size * (1 - k); });
            }
        }
        void RingFx(Vector3 pos, Color col, float r, float life = 0.5f, float y = 0.2f)
        {
            var go = MakeRing(1, 0.25f, col); go.transform.position = new Vector3(pos.x, y, pos.z);
            var lr = go.GetComponent<LineRenderer>();
            AddFx(go, life, (k, dt) => { go.transform.localScale = Vector3.one * (0.3f + k * r); var c = col; c.a = 1 - k; lr.startColor = lr.endColor = c; });
        }
        void ConeFx(float x, float z, float yaw, Color col, float len, float spread)
        {
            for (int i = 0; i < 26; i++)
            {
                float a = yaw + (Random.value - 0.5f) * spread, d = Random.value;
                var m = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(m.GetComponent<Collider>());
                m.GetComponent<Renderer>().sharedMaterial = GlowMat(col); m.transform.position = new Vector3(x, 1.2f, z); m.transform.localScale = Vector3.one * 0.7f;
                var v = new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * len * (0.6f + d * 0.6f);
                AddFx(m, 0.45f + d * 0.2f, (k, dt) => { m.transform.position += v * dt; m.transform.localScale = Vector3.one * (0.7f + k * 1.4f) * (1 - k * 0.6f); });
            }
        }
        void ZapFx(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Yıldırım"); var lr = go.AddComponent<LineRenderer>();
            lr.material = SpriteMat(); lr.positionCount = 8; lr.widthMultiplier = 0.07f; lr.startColor = lr.endColor = new Color32(0xff, 0xf0, 0x80, 255);
            AddFx(go, 0.22f, (k, dt) =>
            {
                for (int i = 0; i < 8; i++) { float u = i / 7f; var p = Vector3.Lerp(a, b, u); if (i > 0 && i < 7) p += Random.insideUnitSphere * 0.35f; lr.SetPosition(i, p); }
            });
        }

        // ================= SUNUCU OLAYLARI =================
        void HandleFx(FxEvent[] list)
        {
            if (!inGame) return;
            foreach (var f in list)
            {
                var el = (El)f.el;
                switch ((FxK)f.k)
                {
                    case FxK.Dmg:
                        {
                            var p = FoePos(f.id); if (p == null) break;
                            if (foeViews.TryGetValue(f.id, out var fv)) fv.flash = 0.08f;
                            if (f.pid == ME || f.amt >= 30)
                            {
                                var col = f.mul > 1 ? Elements.Col(el) : f.mul < 1 ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
                                ui.FloatText(p.Value + new Vector3((Random.value - 0.5f) * 0.6f, 0.3f, 0), f.amt + (f.mul > 1 ? " ×2" : f.mul < 1 ? " ×½" : ""), col, f.mul > 1 ? 34 : 24, 0.9f);
                                if (f.pid == ME && f.mul > 1) sfx.Play("crit");
                            }
                            break;
                        }
                    case FxK.React:
                        {
                            var R = (React)f.a; var pos = new Vector3(f.x, f.y + 0.6f, f.z);
                            ui.FloatText(pos, Reactions.Name(R) + "!", Reactions.Col(R), 34, 1.1f);
                            sfx.Play("react");
                            Burst(pos, Reactions.Col(R), 24, 6, 0.18f, 0.7f);
                            RingFx(pos, Reactions.Col(R), R == React.Sok ? 7 : R == React.Miknatis ? 9 : 5, 0.6f, f.y > 2 ? f.y : 0.3f);
                            if (Vector2.Distance(new Vector2(f.x, f.z), new Vector2(me.pos.x, me.pos.z)) < 15) Shake(0.15f);
                            break;
                        }
                    case FxK.Zap:
                        {
                            Vector3? a = f.a > 0 ? FoePos(f.a) : null, b = f.b > 0 ? FoePos(f.b) : null;
                            if (a == null && f.pid >= 0) a = PlayerPos(f.pid);
                            if (b == null && f.pid >= 0 && f.a > 0) b = PlayerPos(f.pid);
                            if (a != null && b != null) ZapFx(a.Value, b.Value);
                            break;
                        }
                    case FxK.Kill:
                        {
                            var pos = new Vector3(f.x, f.y + 0.6f, f.z); bool boss = f.a == 1;
                            Burst(pos, Elements.Col(el), boss ? 60 : 16, boss ? 10 : 6, boss ? 0.4f : 0.18f, 0.9f);
                            if (f.pid == ME) sfx.Play("kill");
                            ui.FloatText(new Vector3(f.x, f.y + 1.6f, f.z), $"+{f.amt}$", new Color32(0xff, 0xcf, 0x4a, 255), 22, 0.8f);
                            sfx.Play("gold");
                            break;
                        }
                    case FxK.Boom: { var pos = new Vector3(f.x, f.y, f.z); Burst(pos, new Color32(0xff, 0x6a, 0x1a, 255), 26, 8, 0.25f, 0.7f); RingFx(pos, new Color32(0xff, 0x8a, 0x2a, 255), 5, 0.45f, 0.4f); break; }
                    case FxK.Hurt:
                        if (f.pid == ME)
                        {
                            sfx.Play("hurt"); ui.Vignette(Mathf.Clamp(f.amt / 30f, 0.25f, 0.9f)); Shake(Mathf.Clamp(f.amt / 60f, 0.08f, 0.35f));
                            if (f.a == 1 || !string.IsNullOrEmpty(f.s)) ui.FloatText(me.pos + Vector3.up * 2.3f + Fwd * 2, !string.IsNullOrEmpty(f.s) ? f.s : "ZAYIF! " + Elements.Name(el), !string.IsNullOrEmpty(f.s) ? new Color32(0xff, 0xe0, 0x40, 255) : Elements.Col(el), 22, 1);
                        }
                        break;
                    case FxK.Heal: if (f.pid == ME) ui.FloatText(me.pos + Vector3.up * 2.2f + Fwd * 2, "+" + f.amt, new Color32(0x8a, 0xf0, 0x9a, 255), 22, 0.8f); break;
                    case FxK.Pop: Burst(new Vector3(f.x, f.y, f.z), Elements.Col(el), 8, 4, 0.14f, 0.4f); break;
                    case FxK.Swing: case FxK.Cast: if (foeViews.TryGetValue(f.id, out var av)) av.atkT = 0.3f; break;
                    case FxK.Alt:
                        {
                            var col = Elements.Col(el); var pos = f.pid == ME ? me.pos : new Vector3(f.x, 0, f.z);
                            sfx.Play("alt", el);
                            if (el == El.Fire) ConeFx(pos.x, pos.z, f.yaw, col, 13, 0.9f);
                            else if (el == El.Water) ConeFx(pos.x, pos.z, f.yaw, col, 16, 1.4f);
                            else if (el == El.Earth) { RingFx(pos, col, 7, 0.5f); Burst(new Vector3(pos.x, 0.3f, pos.z), new Color32(0x8a, 0x6a, 0x40, 255), 30, 7, 0.3f, 0.7f); if (f.pid == ME) Shake(0.3f); }
                            break;
                        }
                    case FxK.Quake: RingFx(new Vector3(f.x, 0, f.z), new Color32(0xc0, 0x8a, 0x48, 255), 4 + f.amt * 1.5f, 0.5f); Burst(new Vector3(f.x, 0.3f, f.z), new Color32(0x8a, 0x6a, 0x40, 255), 30, 8, 0.3f, 0.7f); break;
                    case FxK.Item: if (f.pid == ME) { sfx.Play("chest"); ui.PickupPop(f.s, f.amt); } break;
                    case FxK.Offer:
                        if (f.id >= 0 && f.id < chestViews.Count) Burst(chestViews[f.id].go.transform.position + Vector3.up, new Color32(0xff, 0xcf, 0x4a, 255), 30, 7, 0.16f, 0.9f);
                        sfx.Play("chest");
                        if (f.pid != ME && hasV && f.pid < V.players.Length) ui.Banner(V.players[f.pid].name + " SANDIK AÇTI", "", 1.4f);
                        break;
                    case FxK.Reroll: if (f.pid == ME) sfx.Play("gold"); break;
                    case FxK.NoGold: if (f.pid == ME) sfx.Play("no"); break;
                    case FxK.Tele: sfx.Play("tele"); ui.Banner("ELEMENT TİTANI GELDİ", "Onu yenin, ışınlayıcı açılsın!", 2.6f); break;
                    case FxK.Wave: if (f.amt > 1) { sfx.Play("start"); ui.Banner($"DALGA {f.amt}", f.amt >= TT.WAVES ? "Son dalga! Ardından titan gelir." : "Daha fazla yaratık geliyor", 1.8f); } break;
                    case FxK.Clear: sfx.Play("clear"); ui.Banner("BÖLGE TEMİZ", "Işınlayıcıya dönüp E ile devam edin", 2.6f); break;
                    case FxK.BossDown: ui.Banner("TİTAN DÜŞTÜ", "", 1.6f); break;
                    case FxK.Stage:
                        {
                            ui.Banner("BÖLGE " + f.amt, "Daha zor, daha çok element", 2.4f);
                            float a = ME * 1.6f; me.pos = new Vector3(Mathf.Cos(a) * 2.5f, 0, Mathf.Sin(a) * 2.5f); me.vy = 0;
                            ClearViews();
                            break;
                        }
                    case FxK.Down:
                        sfx.Play("down");
                        if (f.pid == ME) ui.Banner("DÜŞTÜN", "", 1.4f);
                        else if (hasV && f.pid < V.players.Length) ui.Banner(V.players[f.pid].name + " DÜŞTÜ", "Yanına gidip kaldır!", 1.6f);
                        break;
                    case FxK.Revive: if (hasV && f.pid < V.players.Length) ui.Banner(V.players[f.pid].name + " KALKTI", "", 1.2f); break;
                    case FxK.Over: sfx.Play("down"); ui.ShowOver(); LockMouse(false); break;
                }
            }
        }
    }
}
