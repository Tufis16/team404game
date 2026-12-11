// Kaiju Ekibi — oyunun ekrandaki tarafı: şehir/kaiju/parça/kan görüntüleri, FPS kontrol, silahlar,
// efektler ve PSX (düşük çözünürlük) ekran. Sunucudan gelen anlık görüntüleri (KSnapMsg) yumuşatarak çizer.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KaijuEkip
{
    /// <summary>Nişan alınabilen nesneleri tanıtır.</summary>
    public class KETag : MonoBehaviour
    {
        public const byte LIMB = 0, BODY = 1, PART = 2, STRUCT = 3, TRUCK = 5;
        public byte kind; public int id;
    }

    public class KEGame : MonoBehaviour
    {
        public static KEGame I;
        KENet net; KEUI ui; KESfx sfx; KEArt art;

        // ---------- durum ----------
        public bool inGame, paused, shopOpen, bigMap;
        public int me; public KSnapMsg V; public bool hasV;
        public byte[] shp;
        public KECity city;
        public Wpn wpn = Wpn.Lazer;
        public float sens = 1f;
        public string prompt = "";
        public float rocketCd, hurtFlash, reviveProg;
        public int holdingId = -1, holdingPiece = -1;
        public float rebuildProg;
        public bool HaveMe => hasV && V.players != null && me < V.players.Length;
        public KPlayerSnap MyP => V.players[me];

        // ---------- kamera / oyuncu ----------
        Camera cam; Transform camT, camPivot; GameObject playerGo; CharacterController cc;
        float yaw = 90, pitch, vy, poseT, hitT, bobT, stepT, shake; Vector3 knock;
        bool firing; float collapseSfxT;
        RenderTexture rt; RawImage screenImg; int rtH = -1, rtW = -1;

        // ---------- görüntüler ----------
        GameObject cityRoot, dynRoot;
        class SView { public SData d; public Transform root, vis; public BoxCollider col; public Renderer[] rs; public Color[] cols; public byte last = 255; public bool home = true; public Vector3 tp; public Quaternion tr; public byte rb; }
        SView[] sv;
        Transform truckT;
        // kaiju
        GameObject kRoot; int kType = -1; Transform[] kPivot; Transform kBody; float kYaw; Vector3 kPos; float kScale = 1;
        // parçalar, kan, roketler, avatarlar
        class PView { public GameObject go; public BoxCollider col; public Vector3 tp; public Quaternion tr; public Vector3 size; public byte tier; public Renderer cutFace; }
        readonly Dictionary<int, PView> pv = new Dictionary<int, PView>();
        readonly Dictionary<int, Transform> bv = new Dictionary<int, Transform>();
        readonly List<Transform> rv = new List<Transform>();
        class AView { public GameObject go; public Transform body, tool; public LineRenderer beam; public TextMesh label; public Vector3 tp; public float tyaw; }
        readonly AView[] av = new AView[KE.MAX_PLAYERS];
        // efekt parçacıkları
        class Pt { public Transform t; public Vector3 v; public float life, max; public Vector3 s0; public bool grow; }
        readonly List<Pt> pts = new List<Pt>();
        readonly Stack<Transform> ptPool = new Stack<Transform>();
        // silah görüntüsü
        Transform vmRoot; readonly GameObject[] vms = new GameObject[KE.WCOUNT]; readonly Transform[] vmSpin = new Transform[KE.WCOUNT];
        LineRenderer myBeam; float vmKick;

        void Awake() { I = this; }
        void Start()
        {
            net = KENet.I ? KENet.I : FindFirstObjectByType<KENet>();
            ui = KEUI.I ? KEUI.I : FindFirstObjectByType<KEUI>();
            sfx = KESfx.I ? KESfx.I : FindFirstObjectByType<KESfx>();
            art = KEArt.I ? KEArt.I : FindFirstObjectByType<KEArt>();
            if (!art) art = gameObject.AddComponent<KEArt>();
            cam = Camera.main;
            if (!cam) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); }
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 420; cam.fieldOfView = 72;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
            BuildPlayer();
            BuildScreen();
            BuildCity(7);
            net.OnStartGame += StartGame;
            net.OnSnap += s => { V = s; hasV = true; };
            net.OnStruct += m => ApplyStruct(m.hp);
            net.OnFx += fx => { foreach (var e in fx) HandleFx(e); };
            sens = PlayerPrefs.GetFloat("ke_sens", 1f);
        }

        // ================= MALZEME =================
        readonly Dictionary<int, Material> matCache = new Dictionary<int, Material>();
        Material Mat(Color c, bool unlit = false)
        {
            Color32 k = c; int key = (k.r << 24) ^ (k.g << 16) ^ (k.b << 8) ^ k.a ^ (unlit ? 0x55 : 0);
            if (matCache.TryGetValue(key, out var m) && m) return m;
            var src = unlit ? art.unlit : art.lit;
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
            matCache[key] = m; return m;
        }
        static MaterialPropertyBlock mpb;
        static void Tint(Renderer r, Color c)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb);
        }
        GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Color c, bool collider = false, bool unlit = false)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name;
            if (!collider) Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mat(c, unlit);
            r.shadowCastingMode = unlit ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return g;
        }
        static Font font;
        static TextMesh MakeText(GameObject g)
        {
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tm = g.AddComponent<TextMesh>(); tm.font = font;
            g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }
        static Transform Group(Transform parent, string name) { var g = new GameObject(name).transform; g.SetParent(parent, false); return g; }

        // ================= PSX EKRAN =================
        void BuildScreen()
        {
            var go = new GameObject("PSX Ekran"); var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = -50;
            var img = new GameObject("Görüntü", typeof(RectTransform)); img.transform.SetParent(go.transform, false);
            var rtf = img.GetComponent<RectTransform>(); rtf.anchorMin = Vector2.zero; rtf.anchorMax = Vector2.one; rtf.offsetMin = rtf.offsetMax = Vector2.zero;
            screenImg = img.AddComponent<RawImage>(); screenImg.raycastTarget = false;
            if (art.psxScreen) screenImg.material = art.psxScreen;
            else { var sh = Shader.Find("KaijuEkip/PSXScreen"); if (sh) screenImg.material = new Material(sh); }
            UpdateScreen();
        }
        public void UpdateScreen()
        {
            int h = art.psxHeight;
            if (h <= 0 || h >= Screen.height)
            {
                if (rt) { cam.targetTexture = null; rt.Release(); Destroy(rt); rt = null; }
                screenImg.enabled = false; rtH = h; return;
            }
            int w = Mathf.Max(1, Mathf.RoundToInt(h * (float)Screen.width / Mathf.Max(1, Screen.height)));
            if (rt && rtH == h && rtW == w) return;
            if (rt) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24) { filterMode = FilterMode.Point, name = "PSX" };
            rt.Create();
            cam.targetTexture = rt; screenImg.texture = rt; screenImg.enabled = true; rtH = h; rtW = w;
            var m = screenImg.material;
            if (m && m.HasProperty("_Levels")) { m.SetFloat("_Levels", art.colorLevels); m.SetFloat("_Dither", art.dither); }
        }
        public void SetPsxHeight(int h)
        {
            if (!art) art = KEArt.I ? KEArt.I : FindFirstObjectByType<KEArt>();
            if (art) art.psxHeight = h;
            if (screenImg && cam) { rtH = -1; UpdateScreen(); }
        }

        // ================= OYUNCU =================
        void BuildPlayer()
        {
            playerGo = new GameObject("Ben");
            cc = playerGo.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.4f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.5f; cc.slopeLimit = 50;
            camPivot = Group(playerGo.transform, "Göz"); camPivot.localPosition = new Vector3(0, KE.P_EYE, 0);
            camT = cam.transform; camT.SetParent(camPivot, false); camT.localPosition = Vector3.zero; camT.localRotation = Quaternion.identity;
            vmRoot = Group(camT, "Silah"); vmRoot.localPosition = new Vector3(0.32f, -0.28f, 0.55f);
            for (int i = 0; i < KE.WCOUNT; i++) { vms[i] = BuildVM((Wpn)i); vms[i].SetActive(false); }
            myBeam = MakeBeam(KE.WCOL[0]);
            playerGo.SetActive(true); cc.enabled = false;
            playerGo.transform.position = new Vector3(0, 60, -KE.HALF);
        }
        LineRenderer MakeBeam(Color c)
        {
            var g = new GameObject("Işın"); var lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = Mat(c, true); lr.widthMultiplier = 0.07f; lr.positionCount = 2; lr.numCapVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.enabled = false;
            return lr;
        }
        GameObject BuildVM(Wpn w)
        {
            var r = Group(vmRoot, KE.WNAME[(int)w]).gameObject; var t = r.transform;
            Color grey = new Color(0.25f, 0.26f, 0.27f), dark = new Color(0.12f, 0.12f, 0.13f), c = KE.WCOL[(int)w];
            switch (w)
            {
                case Wpn.Lazer:
                    Prim(PrimitiveType.Cube, t, "Gövde", Vector3.zero, new Vector3(0.09f, 0.11f, 0.42f), grey);
                    Prim(PrimitiveType.Cube, t, "Namlu", new Vector3(0, 0.02f, 0.3f), new Vector3(0.04f, 0.04f, 0.24f), dark);
                    Prim(PrimitiveType.Cube, t, "Uç", new Vector3(0, 0.02f, 0.43f), new Vector3(0.05f, 0.05f, 0.03f), c, false, true);
                    Prim(PrimitiveType.Cube, t, "Kabza", new Vector3(0, -0.1f, -0.08f), new Vector3(0.06f, 0.14f, 0.07f), dark);
                    break;
                case Wpn.Roket:
                    var tube = Prim(PrimitiveType.Cylinder, t, "Tüp", new Vector3(0, 0.03f, 0.05f), new Vector3(0.15f, 0.36f, 0.15f), new Color(0.3f, 0.33f, 0.2f));
                    tube.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Prim(PrimitiveType.Cube, t, "Kabza", new Vector3(0, -0.12f, -0.02f), new Vector3(0.06f, 0.14f, 0.07f), dark);
                    Prim(PrimitiveType.Cube, t, "Uç", new Vector3(0, 0.03f, 0.42f), new Vector3(0.1f, 0.1f, 0.03f), c, false, true);
                    break;
                case Wpn.Testere:
                    Prim(PrimitiveType.Cube, t, "Gövde", Vector3.zero, new Vector3(0.13f, 0.15f, 0.3f), new Color(0.75f, 0.55f, 0.1f));
                    Prim(PrimitiveType.Cube, t, "Kol", new Vector3(0, 0.1f, -0.1f), new Vector3(0.04f, 0.06f, 0.16f), dark);
                    var spin = Group(t, "Disk"); spin.localPosition = new Vector3(0.08f, 0, 0.26f);
                    var disc = Prim(PrimitiveType.Cylinder, spin, "Bıçak", Vector3.zero, new Vector3(0.36f, 0.006f, 0.36f), new Color(0.7f, 0.72f, 0.75f));
                    disc.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    Prim(PrimitiveType.Cube, spin, "Diş", new Vector3(0, 0.17f, 0), new Vector3(0.01f, 0.04f, 0.04f), dark);
                    vmSpin[(int)w] = spin;
                    break;
                case Wpn.Matkap:
                    Prim(PrimitiveType.Cube, t, "Gövde", Vector3.zero, new Vector3(0.12f, 0.16f, 0.26f), new Color(0.85f, 0.7f, 0.15f));
                    Prim(PrimitiveType.Cube, t, "Kabza", new Vector3(0, -0.13f, -0.04f), new Vector3(0.07f, 0.16f, 0.08f), dark);
                    var sp = Group(t, "Uç"); sp.localPosition = new Vector3(0, 0.02f, 0.14f);
                    var bit = Prim(PrimitiveType.Cylinder, sp, "Matkap Ucu", new Vector3(0, 0, 0.16f), new Vector3(0.035f, 0.16f, 0.035f), new Color(0.6f, 0.62f, 0.65f));
                    bit.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Prim(PrimitiveType.Cube, sp, "Oluk", new Vector3(0.02f, 0, 0.18f), new Vector3(0.015f, 0.015f, 0.2f), dark);
                    vmSpin[(int)w] = sp;
                    break;
                case Wpn.Gravity:
                    Prim(PrimitiveType.Cube, t, "Gövde", Vector3.zero, new Vector3(0.17f, 0.15f, 0.36f), new Color(0.3f, 0.3f, 0.34f));
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120 * Mathf.Deg2Rad;
                        Prim(PrimitiveType.Cube, t, "Çatal", new Vector3(Mathf.Cos(a) * 0.07f, Mathf.Sin(a) * 0.07f, 0.24f), new Vector3(0.025f, 0.025f, 0.14f), c, false, true);
                    }
                    var core = Group(t, "Çekirdek"); core.localPosition = new Vector3(0, 0, 0.26f);
                    Prim(PrimitiveType.Cube, core, "Işık", Vector3.zero, new Vector3(0.05f, 0.05f, 0.05f), c, false, true);
                    vmSpin[(int)w] = core;
                    break;
                case Wpn.Firca:
                    var arm = Group(t, "Sap"); arm.localRotation = Quaternion.Euler(55, 0, 0); arm.localPosition = new Vector3(-0.05f, 0.05f, 0);
                    Prim(PrimitiveType.Cylinder, arm, "Sopa", new Vector3(0, 0, 0), new Vector3(0.03f, 0.32f, 0.03f), new Color(0.45f, 0.32f, 0.18f));
                    Prim(PrimitiveType.Cube, arm, "Kafa", new Vector3(0, 0.33f, 0), new Vector3(0.3f, 0.06f, 0.1f), new Color(0.3f, 0.2f, 0.45f));
                    Prim(PrimitiveType.Cube, arm, "Kıl", new Vector3(0, 0.38f, 0), new Vector3(0.28f, 0.05f, 0.08f), new Color(0.75f, 0.7f, 0.5f));
                    vmSpin[(int)w] = arm;
                    break;
                case Wpn.Tamir:
                    var wr = Group(t, "Anahtar"); wr.localRotation = Quaternion.Euler(-20, 0, 0);
                    Prim(PrimitiveType.Cube, wr, "Sap", Vector3.zero, new Vector3(0.045f, 0.045f, 0.38f), new Color(0.35f, 0.5f, 0.35f));
                    Prim(PrimitiveType.Cube, wr, "Ağız", new Vector3(0, 0, 0.2f), new Vector3(0.15f, 0.05f, 0.06f), new Color(0.55f, 0.58f, 0.6f));
                    Prim(PrimitiveType.Cube, wr, "Diş", new Vector3(0.05f, 0, 0.24f), new Vector3(0.03f, 0.05f, 0.05f), new Color(0.55f, 0.58f, 0.6f));
                    vmSpin[(int)w] = wr;
                    break;
            }
            return r;
        }

        // ================= ŞEHİR =================
        void BuildCity(long seed)
        {
            if (cityRoot) Destroy(cityRoot);
            foreach (var g in ghosts.Values) if (g) Destroy(g); ghosts.Clear();
            city = KECity.Make(seed, KEAssets.Kit);
            cityRoot = new GameObject("Şehir");
            var root = cityRoot.transform;
            float W = KE.BOUND * 2 + 400;
            Prim(PrimitiveType.Cube, root, "Zemin", new Vector3(0, -0.5f, 0), new Vector3(W, 1, W), new Color(0.12f, 0.12f, 0.125f), true);
            int mid = KE.GRID / 2;
            for (int bx = 0; bx < KE.GRID; bx++)
                for (int bz = 0; bz < KE.GRID; bz++)
                {
                    float cx = (bx - mid) * KE.CELL, cz = (bz - mid) * KE.CELL;
                    bool plaza = bx == mid && bz == mid;
                    Prim(PrimitiveType.Cube, root, "Kaldırım", new Vector3(cx, 0.05f, cz), new Vector3(KE.BLOCK + 4, 0.1f, KE.BLOCK + 4), plaza ? new Color(0.24f, 0.23f, 0.21f) : new Color(0.2f, 0.2f, 0.2f));
                    if (!plaza) Prim(PrimitiveType.Cube, root, "Avlu", new Vector3(cx, 0.06f, cz), new Vector3(KE.BLOCK - 2, 0.1f, KE.BLOCK - 2), new Color(0.16f, 0.18f, 0.14f));
                }
            for (int i = 0; i <= KE.GRID; i++)
            {
                float o = (i - KE.GRID * 0.5f) * KE.CELL, L = KE.GRID * KE.CELL;
                Prim(PrimitiveType.Cube, root, "Çizgi", new Vector3(o, 0.01f, 0), new Vector3(0.25f, 0.02f, L), new Color(0.35f, 0.3f, 0.12f));
                Prim(PrimitiveType.Cube, root, "Çizgi", new Vector3(0, 0.01f, o), new Vector3(L, 0.02f, 0.25f), new Color(0.35f, 0.3f, 0.12f));
            }
            // şehir dışı: uzak siluet binalar (katalogdaki hazır binalar, yoksa küp)
            var rr = new System.Random((int)(seed & 0xffff) + 5);
            var gS = Group(root, "Siluet");
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2 + (float)rr.NextDouble() * 0.1f, d = KE.HALF + 55 + (float)rr.NextDouble() * 50;
                var p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                var holder = Group(gS, "Siluet " + i); holder.position = p; holder.rotation = Quaternion.Euler(0, rr.Next(4) * 90, 0);
                if (!KEAssets.SpawnBig(rr.Next(100), holder, out _))
                {
                    float h = 15 + (float)rr.NextDouble() * 40, w = 14 + (float)rr.NextDouble() * 18;
                    Prim(PrimitiveType.Cube, holder, "Siluet", new Vector3(0, h * 0.5f, 0), new Vector3(w, h, w), new Color(0.09f, 0.09f, 0.1f));
                }
            }
            // binalar: kat döşemeleri + çatı (kırılmaz), duvarlar ayrı parçalar
            var gB = Group(root, "Binalar");
            foreach (var b in city.b)
            {
                var bt = Group(gB, "Bina " + b.id); bt.position = b.pos;
                for (int f = 1; f <= b.floors; f++)
                {
                    bool roof = f == b.floors;
                    Prim(PrimitiveType.Cube, bt, roof ? "Çatı" : "Döşeme", new Vector3(0, f * KE.WALL - (roof ? 0 : 0.1f), 0),
                        new Vector3(b.size.x - 0.1f, roof ? 0.3f : 0.2f, b.size.z - 0.1f), roof ? b.col * 0.6f : new Color(0.25f, 0.24f, 0.22f), true);
                }
                Prim(PrimitiveType.Cube, bt, "İç", new Vector3(0, b.size.y * 0.5f, 0), new Vector3(b.size.x - 0.6f, b.size.y - 0.2f, b.size.z - 0.6f), new Color(0.06f, 0.06f, 0.06f));
            }
            // parçalar
            sv = new SView[city.s.Count];
            var gP = Group(root, "Parçalar");
            for (int i = 0; i < city.s.Count; i++) sv[i] = BuildPiece(city.s[i], gP);
            shp = new byte[city.s.Count]; for (int i = 0; i < shp.Length; i++) shp[i] = 255;
            BuildTruck(root);
        }

        SView BuildPiece(SData d, Transform parent)
        {
            var v = new SView { d = d, home = true };
            v.root = Group(parent, KE.SNAME[(int)d.k] + " " + d.id);
            v.root.position = d.pos; v.root.rotation = Quaternion.Euler(0, d.rot, 0);
            var tag = v.root.gameObject.AddComponent<KETag>(); tag.kind = KETag.STRUCT; tag.id = d.id;
            v.col = v.root.gameObject.AddComponent<BoxCollider>();
            v.col.size = d.size;
            v.vis = Group(v.root, "Görüntü");
            if (!KEAssets.SpawnPiece(d, v.vis)) BuildPiecePrim(d, v.vis);
            v.rs = v.vis.GetComponentsInChildren<Renderer>();
            v.cols = new Color[v.rs.Length];
            for (int i = 0; i < v.rs.Length; i++)
            {
                var m = v.rs[i].sharedMaterial;
                v.cols[i] = m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m && m.HasProperty("_Color") ? m.color : Color.white;
            }
            v.tp = d.pos; v.tr = v.root.rotation;
            return v;
        }
        /// <summary>Model yoksa prototip görüntü (merkez orijinde).</summary>
        void BuildPiecePrim(SData d, Transform t)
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
        /// <summary>Sunucudan parça durumları: 0 = kopmuş, 1..255 = yerinde + can.</summary>
        void ApplyStruct(byte[] hp)
        {
            if (sv == null || hp == null || hp.Length != sv.Length) return;
            for (int i = 0; i < hp.Length; i++)
            {
                shp[i] = hp[i];
                var v = sv[i]; if (v.last == hp[i]) continue;
                v.last = hp[i];
                bool home = hp[i] > 0;
                if (home && !v.home)
                {   // yerine döndü
                    v.root.position = v.d.pos; v.root.rotation = Quaternion.Euler(0, v.d.rot, 0);
                    v.tp = v.d.pos; v.tr = v.root.rotation;
                }
                v.home = home;
                float f = home ? hp[i] / 255f : 1f;
                float k = 0.45f + 0.55f * f;
                for (int j = 0; j < v.rs.Length; j++)
                {
                    var c = v.cols[j];
                    Tint(v.rs[j], new Color(c.r * k, c.g * k * 0.95f, c.b * k * 0.9f, c.a));
                }
            }
        }

        // ---------- hayalet (kopmuş parçanın yeri) ----------
        readonly Dictionary<int, GameObject> ghosts = new Dictionary<int, GameObject>();
        GameObject Ghost(int i)
        {
            if (ghosts.TryGetValue(i, out var g) && g) return g;
            var d = city.s[i];
            var root = Group(cityRoot.transform, "Hayalet " + i); root.position = d.pos; root.rotation = Quaternion.Euler(0, d.rot, 0);
            if (!KEAssets.SpawnPiece(d, root)) Prim(PrimitiveType.Cube, root, "Kutu", Vector3.zero, d.size, Color.white);
            var gm = KEAssets.Ghost;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var ms = new Material[r.sharedMaterials.Length]; for (int j = 0; j < ms.Length; j++) ms[j] = gm;
                r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghosts[i] = root.gameObject; return root.gameObject;
        }
        readonly List<int> ghostOn = new List<int>();
        void UpdateGhosts()
        {
            var want = new HashSet<int>();
            if (inGame && HaveMe && !MyP.down && sv != null)
            {
                var me = MyPos;
                if (holdingPiece >= 0 && city.s[holdingPiece].k != SKind.Araba) want.Add(holdingPiece);
                if (wpn == Wpn.Tamir || (wpn == Wpn.Gravity && holdingPiece < 0))
                    for (int i = 0; i < sv.Length && want.Count < 40; i++)
                        if (!sv[i].home && sv[i].d.k != SKind.Araba && (sv[i].d.pos - me).sqrMagnitude < 35 * 35) want.Add(i);
            }
            for (int n = ghostOn.Count - 1; n >= 0; n--)
                if (!want.Contains(ghostOn[n])) { if (ghosts.TryGetValue(ghostOn[n], out var g) && g) g.SetActive(false); ghostOn.RemoveAt(n); }
            foreach (int i in want)
            {
                var g = Ghost(i);
                if (!g.activeSelf) g.SetActive(true);
                if (!ghostOn.Contains(i)) ghostOn.Add(i);
                float pulse = i == holdingPiece ? 1.02f + Mathf.Sin(Time.time * 6) * 0.02f : 1f;
                g.transform.localScale = Vector3.one * pulse;
            }
        }
        /// <summary>Işının kestiği en yakın eksik parça yeri (tamir aleti için).</summary>
        int GhostRay(Ray ray, float maxDist, out float dist)
        {
            int best = -1; dist = maxDist;
            for (int i = 0; i < sv.Length; i++)
            {
                if (sv[i].home || sv[i].d.k == SKind.Araba) continue;
                var d = sv[i].d;
                if ((d.pos - ray.origin).sqrMagnitude > (maxDist + 4) * (maxDist + 4)) continue;
                var q = Quaternion.Inverse(Quaternion.Euler(0, d.rot, 0));
                var o = q * (ray.origin - d.pos); var dir = q * ray.direction;
                var h = d.size * 0.5f + new Vector3(0.2f, 0.2f, 0.4f);
                float t0 = 0, t1 = dist; bool ok = true;
                for (int a = 0; a < 3 && ok; a++)
                {
                    float oa = o[a], da = dir[a];
                    if (Mathf.Abs(da) < 1e-6f) { if (oa < -h[a] || oa > h[a]) ok = false; continue; }
                    float ta = (-h[a] - oa) / da, tb = (h[a] - oa) / da;
                    if (ta > tb) { var tmp = ta; ta = tb; tb = tmp; }
                    t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb);
                    if (t0 > t1) ok = false;
                }
                if (ok && t0 < dist) { dist = t0; best = i; }
            }
            return best;
        }

        void BuildTruck(Transform root)
        {
            truckT = Group(root, "Çöp Kamyonu");
            truckT.position = city.truckPos; truckT.rotation = Quaternion.Euler(0, city.truckYaw, 0);
            var tag = truckT.gameObject.AddComponent<KETag>(); tag.kind = KETag.TRUCK;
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
            }
            // satış alanı işareti
            var bc2 = KESim.BED_C;
            Prim(PrimitiveType.Cube, truckT, "Satış Işığı", new Vector3(0, 1.32f, bc2.z), new Vector3(KESim.BED_S.x - 0.4f, 0.02f, KESim.BED_S.z - 0.4f), new Color(0.15f, 0.45f, 0.2f), false, true);
            var lbl = new GameObject("Yazı"); lbl.transform.SetParent(truckT, false); lbl.transform.localPosition = new Vector3(0, 5.2f, 0);
            var tm = MakeText(lbl); tm.text = "KAMYON\n[E] DÜKKAN"; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.12f; tm.fontSize = 48; tm.color = new Color(0.5f, 1f, 0.55f);
            lbl.AddComponent<KEBillboard>();
        }

        // ================= OYUN BAŞLAT / BİTİR =================
        void StartGame(KStartMsg m)
        {
            me = m.you; hasV = false;
            ClearDynamic();
            BuildCity(m.seed);
            inGame = true; paused = false; shopOpen = false; bigMap = false;
            cc.enabled = false;
            playerGo.transform.position = city.spawns[me % city.spawns.Length] + Vector3.up * 0.2f;
            cc.enabled = true;
            yaw = 90; pitch = 0; vy = 0; knock = Vector3.zero; wpn = Wpn.Lazer; holdingId = -1;
            ui.ShowHud();
            LockMouse(true);
            sfx.Play("buy");
        }
        public void EndGame()
        {
            heldBy.Clear();
            inGame = false; paused = false; shopOpen = false; hasV = false;
            ClearDynamic();
            if (cc) cc.enabled = false;
            if (myBeam) myBeam.enabled = false;
            if (sfx) sfx.Loop(null);
            LockMouse(false);
        }
        void ClearDynamic()
        {
            if (kRoot) Destroy(kRoot); kType = -1;
            foreach (var p in pv.Values) if (p.go) Destroy(p.go); pv.Clear();
            foreach (var b in bv.Values) if (b) Destroy(b.gameObject); bv.Clear();
            foreach (var r in rv) if (r) Destroy(r.gameObject); rv.Clear();
            for (int i = 0; i < av.Length; i++) { if (av[i] != null && av[i].go) { Destroy(av[i].go); if (av[i].beam) Destroy(av[i].beam.gameObject); } av[i] = null; }
            foreach (var p in pts) if (p.t) Destroy(p.t.gameObject); pts.Clear();
        }
        public void LockMouse(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        // ================= GÜNCELLEME =================
        void Update()
        {
            if (rt && (Screen.height != 0) && rtW != Mathf.RoundToInt(rtH * (float)Screen.width / Screen.height)) { rtH = -1; UpdateScreen(); }
            float dt = Time.deltaTime;
            UpdateParticles(dt);
            if (!inGame) { MenuCam(); return; }

            var kb = Keyboard.current; var ms = Mouse.current;
            bool over = hasV && V.phase == 2;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (shopOpen) SetShop(false);
                else if (bigMap) bigMap = false;
                else if (!over) { paused = !paused; ui.ShowPause(paused); }
            }
            if (kb != null && kb.mKey.wasPressedThisFrame && !paused) bigMap = !bigMap;
            bool canAct = !paused && !shopOpen && !over && HaveMe && !MyP.down;
            bool wantLock = !paused && !shopOpen && !over;
            if (wantLock && Cursor.lockState != CursorLockMode.Locked && ms != null && ms.leftButton.wasPressedThisFrame && !ui.PointerOverUI()) LockMouse(true);
            if (!wantLock && Cursor.lockState == CursorLockMode.Locked) LockMouse(false);

            // bakış
            if (Cursor.lockState == CursorLockMode.Locked && ms != null && !paused)
            {
                var md = ms.delta.ReadValue() * 0.08f * sens;
                yaw += md.x; pitch = Mathf.Clamp(pitch + md.y, -88, 88);
            }
            // silah seçimi
            if (canAct && kb != null)
            {
                for (int i = 0; i < KE.WCOUNT; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) SelectWeapon((Wpn)i);
                if (ms != null)
                {
                    float sc = ms.scroll.ReadValue().y;
                    if (sc > 0.1f) SelectWeapon((Wpn)(((int)wpn + KE.WCOUNT - 1) % KE.WCOUNT));
                    else if (sc < -0.1f) SelectWeapon((Wpn)(((int)wpn + 1) % KE.WCOUNT));
                }
            }
            Move(dt, canAct, kb);
            holdingId = -1;
            if (hasV && V.parts != null) foreach (var p in V.parts) if (p.holder == me) { holdingId = p.id; break; }
            holdingPiece = -1;
            if (sv != null) for (int i = 0; i < sv.Length; i++) if (!sv[i].home && heldBy.TryGetValue(i, out int hb) && hb == me) { holdingPiece = i; break; }
            UseWeapon(dt, canAct, ms, kb);
            Interact(dt, canAct, kb);
            UpdateGhosts();

            // kamera
            playerGo.transform.rotation = Quaternion.Euler(0, yaw, 0);
            bool down = HaveMe && MyP.down;
            camPivot.localPosition = new Vector3(0, down ? 0.35f : KE.P_EYE + Mathf.Sin(bobT * 2) * 0.04f, 0);
            camPivot.localRotation = Quaternion.Euler(-pitch, 0, down ? 25 : 0);
            shake = Mathf.Max(0, shake - dt * 2.5f);
            camT.localPosition = Random.insideUnitSphere * shake * 0.25f;
            hurtFlash = Mathf.Max(0, hurtFlash - dt * 1.5f);
            collapseSfxT -= dt;
            if (rocketCd > 0) rocketCd -= dt;

            // pozu yolla (20 Hz)
            poseT -= dt;
            if (poseT <= 0) { poseT = 0.05f; net.SendPose(playerGo.transform.position, yaw, pitch, wpn, firing); }

            if (hasV) UpdateViews(dt);
            UpdateVM(dt);
        }
        void MenuCam()
        {
            float t = Time.time * 0.04f; float r = KE.HALF * 0.9f;
            camPivot.position = new Vector3(Mathf.Cos(t) * r, 70, Mathf.Sin(t) * r);
            camPivot.rotation = Quaternion.LookRotation(new Vector3(0, 5, 0) - camPivot.position);
            camT.localPosition = Vector3.zero;
            if (vmRoot.gameObject.activeSelf) vmRoot.gameObject.SetActive(false);
        }

        void SelectWeapon(Wpn w)
        {
            if (w == wpn) return;
            if (wpn == Wpn.Gravity && (holdingId >= 0 || holdingPiece >= 0)) net.SendAct(ActT.Drop);
            wpn = w; vmKick = 0.6f; sfx.Play("ui");
        }

        void Move(float dt, bool canAct, Keyboard kb)
        {
            if (!cc.enabled) return;
            Vector2 inp = Vector2.zero; bool sprint = false, jump = false;
            if (canAct && kb != null)
            {
                if (kb.wKey.isPressed) inp.y += 1; if (kb.sKey.isPressed) inp.y -= 1;
                if (kb.dKey.isPressed) inp.x += 1; if (kb.aKey.isPressed) inp.x -= 1;
                sprint = kb.leftShiftKey.isPressed; jump = kb.spaceKey.wasPressedThisFrame;
            }
            inp = Vector2.ClampMagnitude(inp, 1);
            var fwd = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0, Mathf.Cos(yaw * Mathf.Deg2Rad));
            var right = new Vector3(fwd.z, 0, -fwd.x);
            float spd = sprint ? KE.P_SPRINT : KE.P_SPEED;
            if (InBlood(playerGo.transform.position)) spd *= KE.BLOOD_SLOW;
            if (holdingId >= 0) spd *= 0.8f;
            var mv = (fwd * inp.y + right * inp.x) * spd;
            if (cc.isGrounded) { if (vy < 0) vy = -2; if (jump) vy = KE.P_JUMP; }
            vy -= 20 * dt;
            knock = Vector3.Lerp(knock, Vector3.zero, 1 - Mathf.Exp(-4 * dt));
            cc.Move((mv + knock + Vector3.up * vy) * dt);
            var p = playerGo.transform.position;
            float b = KE.BOUND;
            if (Mathf.Abs(p.x) > b || Mathf.Abs(p.z) > b || p.y < -10)
            {
                cc.enabled = false;
                playerGo.transform.position = new Vector3(Mathf.Clamp(p.x, -b, b), Mathf.Max(p.y, 0.2f), Mathf.Clamp(p.z, -b, b));
                cc.enabled = true;
            }
            if (inp.sqrMagnitude > 0.01f && cc.isGrounded)
            {
                bobT += dt * (sprint ? 9 : 6.5f);
                stepT -= dt; if (stepT <= 0) { stepT = sprint ? 0.32f : 0.45f; sfx.Play("step", 0.5f); }
            }
        }
        bool InBlood(Vector3 p)
        {
            if (!hasV || V.blood == null) return false;
            foreach (var b in V.blood)
            {
                float r = KE.BloodRadius(b.amt); float dx = p.x - b.pos.x, dz = p.z - b.pos.z;
                if (dx * dx + dz * dz < r * r && p.y < 1.5f) return true;
            }
            return false;
        }

        // ================= SİLAHLAR =================
        struct Aim { public bool got; public RaycastHit hit; public KETag tag; }
        Aim DoAim(float range)
        {
            var a = new Aim();
            a.got = Physics.Raycast(new Ray(camT.position, camT.forward), out a.hit, range, ~0, QueryTriggerInteraction.Collide);
            if (a.got) a.tag = a.hit.collider.GetComponentInParent<KETag>();
            return a;
        }
        int BloodAt(Vector3 p, float pad)
        {
            if (!hasV || V.blood == null) return -1;
            int best = -1; float bd = float.MaxValue;
            foreach (var b in V.blood)
            {
                float r = KE.BloodRadius(b.amt) + pad; float dx = p.x - b.pos.x, dz = p.z - b.pos.z; float d = dx * dx + dz * dz;
                if (d < r * r && d < bd) { bd = d; best = b.id; }
            }
            return best;
        }
        int Lvl(Upg u) => hasV && V.upg != null && (int)u < V.upg.Length ? V.upg[(int)u] : 0;

        void UseWeapon(float dt, bool canAct, Mouse ms, Keyboard kb)
        {
            firing = false; prompt = "";
            bool lmb = canAct && ms != null && ms.leftButton.isPressed && !ui.PointerOverUI();
            bool lmbDown = canAct && ms != null && ms.leftButton.wasPressedThisFrame;
            bool rmbDown = canAct && ms != null && ms.rightButton.wasPressedThisFrame;
            var aim = DoAim(KE.LAZER_RANGE);
            hitT -= dt;
            bool tick = false; if (hitT <= 0) { tick = true; }
            string loop = null;
            myBeam.enabled = false;

            // nişan bilgisi
            if (canAct && aim.got && aim.tag)
            {
                if (aim.tag.kind == KETag.PART && pv.TryGetValue(aim.tag.id, out var p))
                {
                    int cap = KE.GravTier(Lvl(Upg.Gravity));
                    prompt = $"<color={Hex(KE.TIERCOL[p.tier])}>{KE.TIERNAME[p.tier]} KAİJU PARÇASI</color>  {(p.tier > cap ? "· taşımak için çok büyük: <b>testere/matkap</b> ile böl" : "· <b>gravity gun</b> ile kamyona taşı")}";
                }
                else if (aim.tag.kind == KETag.STRUCT && aim.hit.distance < 25 && shp != null)
                {
                    var d = city.s[aim.tag.id]; int pc = Mathf.RoundToInt(shp[aim.tag.id] / 255f * 100);
                    if (shp[aim.tag.id] == 0 || d.k == SKind.Araba)
                        prompt = d.k == SKind.Araba ? "ARABA · <b>gravity gun</b> ile kaldır, kaijuya fırlat!" : $"KOPMUŞ {KE.SNAME[(int)d.k].ToUpper()} · <b>gravity gun</b> ile yerine taşı (şeffaf yer)";
                    else if (pc < 100) prompt = $"{KE.SNAME[(int)d.k]} · <color=#ffcf4a>%{pc}</color>  {(wpn == Wpn.Tamir ? "· <b>SOL TIK</b> basılı tut: onar" : "· <b>7</b> tamir aleti ile onar")}";
                }
                else if (aim.tag.kind == KETag.TRUCK && aim.hit.distance < 12) prompt = "ÇÖP KAMYONU · parçaları kasaya at · <b>E</b> dükkan";
            }

            switch (wpn)
            {
                case Wpn.Lazer:
                    firing = lmb;
                    if (firing)
                    {
                        loop = "loop_lazer";
                        var end = aim.got ? aim.hit.point : camT.position + camT.forward * KE.LAZER_RANGE;
                        myBeam.enabled = true; myBeam.SetPosition(0, vmRoot.TransformPoint(new Vector3(0, 0.02f, 0.45f))); myBeam.SetPosition(1, end);
                        myBeam.widthMultiplier = 0.05f + Mathf.Sin(Time.time * 60) * 0.015f;
                        if (tick && aim.tag && (aim.tag.kind == KETag.LIMB || aim.tag.kind == KETag.BODY))
                        { net.SendAct(ActT.Hit, aim.tag.kind == KETag.LIMB ? HitK.Limb : HitK.Body, aim.tag.id); hitT = KE.HIT_TICK; Spark(aim.hit.point, 2, KE.WCOL[0]); }
                    }
                    break;
                case Wpn.Roket:
                    if (lmbDown && rocketCd <= 0)
                    {
                        rocketCd = KE.RocketCd(Lvl(Upg.Roket));
                        net.SendAct(ActT.Rocket, 0, -1, camT.position, camT.forward);
                        vmKick = 1; shake = Mathf.Max(shake, 0.25f); sfx.Play("rocket");
                    }
                    break;
                case Wpn.Testere:
                case Wpn.Matkap:
                    {
                        firing = lmb;
                        float range = wpn == Wpn.Testere ? KE.SAW_RANGE : KE.DRILL_RANGE;
                        if (firing)
                        {
                            loop = wpn == Wpn.Testere ? "loop_saw" : "loop_drill";
                            if (tick && aim.got && aim.tag && aim.hit.distance <= range)
                            {
                                if (aim.tag.kind == KETag.LIMB || aim.tag.kind == KETag.BODY)
                                { net.SendAct(ActT.Hit, aim.tag.kind == KETag.LIMB ? HitK.Limb : HitK.Body, aim.tag.id); hitT = KE.HIT_TICK; Spark(aim.hit.point, 4, new Color(0.6f, 0.05f, 0.05f)); shake = Mathf.Max(shake, 0.08f); }
                                else if (aim.tag.kind == KETag.PART)
                                { net.SendAct(ActT.Hit, HitK.Part, aim.tag.id); hitT = KE.HIT_TICK; Spark(aim.hit.point, 4, new Color(1f, 0.85f, 0.4f)); shake = Mathf.Max(shake, 0.06f); }
                            }
                        }
                        if (canAct && aim.got && aim.tag && aim.tag.kind == KETag.PART && aim.hit.distance > range && pv.TryGetValue(aim.tag.id, out var pp) && pp.tier > 1)
                            prompt += "  <color=#a8b0b8>(yaklaş)</color>";
                        break;
                    }
                case Wpn.Gravity:
                    firing = holdingId >= 0 || holdingPiece >= 0;
                    if (firing) loop = "loop_grav";
                    if (lmbDown)
                    {
                        if (holdingId >= 0) { net.SendAct(ActT.Drop); sfx.Play("drop"); }
                        else if (holdingPiece >= 0) { net.SendAct(ActT.Drop); sfx.Play("drop"); }
                        else if (aim.got && aim.tag && aim.tag.kind == KETag.PART && aim.hit.distance <= KE.GRAB_RANGE) { net.SendAct(ActT.Grab, 0, aim.tag.id); sfx.Play("grab"); }
                        else if (aim.got && aim.tag && aim.tag.kind == KETag.STRUCT && aim.hit.distance <= KE.GRAB_RANGE + 2 && shp != null && (shp[aim.tag.id] == 0 || city.s[aim.tag.id].k == SKind.Araba))
                        { net.SendAct(ActT.Grab, (HitK)1, aim.tag.id); sfx.Play("grab"); }
                        else sfx.Play("no", 0.5f);
                    }
                    if (rmbDown && (holdingId >= 0 || holdingPiece >= 0)) { net.SendAct(ActT.Throw, 0, -1, camT.position, camT.forward); sfx.Play("throw"); vmKick = 1; }
                    if (holdingId >= 0) prompt = "<b>SOL TIK</b> bırak · <b>SAĞ TIK</b> fırlat · kamyonun kasasına at!";
                    if (holdingPiece >= 0)
                    {
                        var hd = city.s[holdingPiece];
                        bool close = (sv[holdingPiece].root.position - hd.pos).magnitude <= KE.SNAP_DIST;
                        prompt = hd.k == SKind.Araba ? "<b>SAĞ TIK</b> fırlat: kaijuya çarpınca hasar verir! · <b>SOL TIK</b> bırak"
                               : close ? "<color=#8af09a><b>SOL TIK: YERİNE TAK</b></color> · <b>SAĞ TIK</b> fırlat"
                               : "Şeffaf yerine götür · <b>SOL TIK</b> bırak · <b>SAĞ TIK</b> fırlat (kaijuya hasar)";
                    }
                    break;
                case Wpn.Firca:
                    {
                        firing = lmb;
                        int bid = -1;
                        if (aim.got && aim.hit.distance <= KE.BRUSH_RANGE + 2) bid = BloodAt(aim.hit.point, 0.6f);
                        if (bid < 0) bid = BloodAt(playerGo.transform.position + new Vector3(camT.forward.x, 0, camT.forward.z).normalized * 1.5f, 0.3f);
                        if (canAct && bid >= 0 && !firing) prompt = "KAİJU KANI · <b>SOL TIK</b> basılı tut: temizle";
                        if (firing)
                        {
                            loop = "loop_brush";
                            if (tick && bid >= 0) { net.SendAct(ActT.Hit, HitK.Blood, bid); hitT = KE.HIT_TICK; if (aim.got) Spark(aim.hit.point, 2, new Color(0.5f, 0.05f, 0.08f)); }
                        }
                        break;
                    }
                case Wpn.Tamir:
                    {
                        firing = lmb;
                        rebuildProg = 0;
                        // önce eksik parça yeri (hayalet), sonra hasarlı parça
                        var ray = new Ray(camT.position, camT.forward);
                        float gd = 0; int gi = sv != null ? GhostRay(ray, KE.FIX_RANGE, out gd) : -1;
                        if (gi >= 0 && aim.got && aim.hit.distance + 0.3f < gd && aim.tag && aim.tag.kind == KETag.STRUCT && shp[aim.tag.id] > 0) gi = -1;
                        if (gi >= 0)
                        {
                            rebuildProg = sv[gi].rb / 255f;
                            if (canAct) prompt = $"EKSİK {KE.SNAME[(int)city.s[gi].k].ToUpper()} · <b>SOL TIK</b> basılı tut: yeniden kur ya da kopan parçayı gravity ile getir";
                        }
                        if (firing)
                        {
                            loop = "loop_fix";
                            if (tick && gi >= 0)
                            { net.SendAct(ActT.Hit, HitK.Struct, gi); hitT = KE.HIT_TICK; Spark(ray.GetPoint(gd), 3, KE.WCOL[(int)Wpn.Tamir]); }
                            else if (tick && aim.got && aim.tag && aim.tag.kind == KETag.STRUCT && aim.hit.distance <= KE.FIX_RANGE && shp != null && shp[aim.tag.id] > 0 && shp[aim.tag.id] < 255)
                            { net.SendAct(ActT.Hit, HitK.Struct, aim.tag.id); hitT = KE.HIT_TICK; Spark(aim.hit.point, 3, KE.WCOL[(int)Wpn.Tamir]); }
                        }
                        break;
                    }
            }
            sfx.Loop(paused ? null : loop);
            // tutulan parçanın çarpışmasını kapat (kendi önümüzü kapatmasın)
            foreach (var kv in pv) if (kv.Value.col) kv.Value.col.enabled = kv.Key != holdingId;
            if (sv != null) foreach (var v in sv) { bool on = v.home || !(heldBy.TryGetValue(v.d.id, out int hb) && hb == me); if (v.col.enabled != on) v.col.enabled = on; }
        }

        void Interact(float dt, bool canAct, Keyboard kb)
        {
            reviveProg = 0;
            if (!canAct || kb == null) return;
            var pos = playerGo.transform.position;
            bool nearTruck = truckT && (pos - truckT.position).magnitude < 8;
            if (nearTruck && string.IsNullOrEmpty(prompt)) prompt = "<b>E</b> DÜKKAN · yükseltmeler";
            if (nearTruck && kb.eKey.wasPressedThisFrame) { SetShop(true); return; }
            // düşen ortak
            if (!HaveMe) return;
            foreach (var o in V.players)
            {
                if (o.id == me || !o.down || o.gone) continue;
                if ((o.pos - pos).magnitude > KE.REVIVE_DIST) continue;
                prompt = $"<b>E</b> basılı tut: <color={Hex(KE.PCOL[o.id % 4])}>{Esc(o.name)}</color> kaldır";
                reviveProg = o.rev;
                if (kb.eKey.isPressed && hitT <= 0) { net.SendAct(ActT.Revive, 0, o.id); hitT = KE.HIT_TICK; }
                break;
            }
        }
        public void SetShop(bool on)
        {
            shopOpen = on; ui.ShowShop(on);
            LockMouse(!on && !paused);
        }

        // ================= GÖRÜNTÜLERİ GÜNCELLE =================
        void UpdateViews(float dt)
        {
            if (V.parts == null || V.blood == null || V.rockets == null || V.players == null) return;
            float a = 1 - Mathf.Exp(-14 * dt);
            UpdateKaiju(dt, a);
            // parçalar
            var seen = new HashSet<int>();
            foreach (var p in V.parts)
            {
                seen.Add(p.id);
                if (!pv.TryGetValue(p.id, out var v)) { v = MakePart(p); pv[p.id] = v; v.go.transform.position = p.pos; v.go.transform.rotation = p.rot; }
                v.tp = p.pos; v.tr = p.rot;
                var t = v.go.transform;
                t.position = Vector3.Lerp(t.position, v.tp, a); t.rotation = Quaternion.Slerp(t.rotation, v.tr, a);
                if (v.cutFace) Tint(v.cutFace, Color.Lerp(new Color(1f, 0.9f, 0.3f), new Color(0.55f, 0.05f, 0.05f), p.cut / 255f));
            }
            RemoveMissing(pv, seen, v => Destroy(v.go));
            // kopmuş şehir parçaları
            if (V.loose != null && sv != null)
            {
                if (V.looseAll) heldBy.Clear();
                foreach (var l in V.loose)
                {
                    if (l.id < 0 || l.id >= sv.Length) continue;
                    var v = sv[l.id];
                    if (v.home && shp[l.id] == 0) v.home = false;
                    v.tp = l.pos; v.tr = l.rot; v.rb = l.rb;
                    if (l.holder >= 0) heldBy[l.id] = l.holder; else heldBy.Remove(l.id);
                }
                V.loose = null;   // aynı anlık görüntüyü iki kez uygulama
            }
            if (sv != null)
                foreach (var v in sv)
                {
                    if (v.home) continue;
                    var t = v.root;
                    if ((t.position - v.tp).sqrMagnitude > 900) { t.position = v.tp; t.rotation = v.tr; }
                    else { t.position = Vector3.Lerp(t.position, v.tp, a); t.rotation = Quaternion.Slerp(t.rotation, v.tr, a); }
                }
            // kan
            seen.Clear();
            foreach (var b in V.blood)
            {
                seen.Add(b.id);
                if (!bv.TryGetValue(b.id, out var t))
                {
                    var g = Prim(PrimitiveType.Cylinder, dynRootT, "Kan", b.pos, Vector3.one, new Color(0.3f, 0.02f, 0.04f));
                    g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    t = g.transform; bv[b.id] = t;
                }
                float r = KE.BloodRadius(b.amt);
                t.position = new Vector3(b.pos.x, 0.13f, b.pos.z);
                t.localScale = Vector3.Lerp(t.localScale, new Vector3(r * 2, 0.01f, r * 2), a);
            }
            RemoveMissing(bv, seen, t => Destroy(t.gameObject));
            // roketler
            while (rv.Count < V.rockets.Length) rv.Add(Prim(PrimitiveType.Cube, dynRootT, "Roket", Vector3.zero, new Vector3(0.25f, 0.25f, 0.6f), new Color(1f, 0.6f, 0.2f), false, true).transform);
            for (int i = 0; i < rv.Count; i++)
            {
                bool on = i < V.rockets.Length; rv[i].gameObject.SetActive(on);
                if (!on) continue;
                var np = V.rockets[i]; var d = np - rv[i].position;
                if (d.sqrMagnitude > 0.01f) rv[i].rotation = Quaternion.LookRotation(d);
                rv[i].position = d.sqrMagnitude > 100 ? np : Vector3.Lerp(rv[i].position, np, a);
                if (Random.value < 0.5f) Puff(rv[i].position, new Color(0.4f, 0.4f, 0.4f), 0.4f, 0.6f);
            }
            // diğer oyuncular
            for (int i = 0; i < KE.MAX_PLAYERS; i++)
            {
                bool show = i != me && i < V.players.Length && !V.players[i].gone;
                if (!show) { if (av[i] != null && av[i].go) av[i].go.SetActive(false); if (av[i] != null && av[i].beam) av[i].beam.enabled = false; continue; }
                var p = V.players[i];
                if (av[i] == null || !av[i].go) av[i] = MakeAvatar(i, p.name);
                var A = av[i]; A.go.SetActive(true);
                A.go.transform.position = Vector3.Lerp(A.go.transform.position, p.pos, a);
                A.go.transform.rotation = Quaternion.Slerp(A.go.transform.rotation, Quaternion.Euler(0, p.yaw, 0), a);
                A.body.localRotation = Quaternion.Slerp(A.body.localRotation, p.down ? Quaternion.Euler(-85, 0, 0) : Quaternion.identity, a);
                A.tool.localRotation = Quaternion.Euler(-p.pitch, 0, 0);
                A.label.text = p.down ? Esc(p.name) + "\n<size=36>DÜŞTÜ · E</size>" : Esc(p.name);
                bool beam = p.firing && p.wpn == (byte)Wpn.Lazer && !p.down;
                A.beam.enabled = beam;
                if (beam)
                {
                    var from = A.tool.TransformPoint(new Vector3(0, 0, 0.5f));
                    var dir = KE.Fwd(p.yaw, p.pitch);
                    var end = Physics.Raycast(from, dir, out var h, KE.LAZER_RANGE, ~0, QueryTriggerInteraction.Collide) ? h.point : from + dir * KE.LAZER_RANGE;
                    A.beam.SetPosition(0, from); A.beam.SetPosition(1, end);
                }
            }
        }
        readonly Dictionary<int, int> heldBy = new Dictionary<int, int>();
        Transform dynRootT { get { if (!dynRoot) dynRoot = new GameObject("Dinamik"); return dynRoot.transform; } }
        static void RemoveMissing<T>(Dictionary<int, T> d, HashSet<int> seen, System.Action<T> kill)
        {
            List<int> del = null;
            foreach (var k in d.Keys) if (!seen.Contains(k)) (del ??= new List<int>()).Add(k);
            if (del != null) foreach (var k in del) { kill(d[k]); d.Remove(k); }
        }

        PView MakePart(KPartSnap p)
        {
            var D = Kaijus.ALL[p.kt % Kaijus.ALL.Length];
            var go = new GameObject("Parça " + p.id); go.transform.SetParent(dynRootT, false);
            var tag = go.AddComponent<KETag>(); tag.kind = KETag.PART; tag.id = p.id;
            var col = go.AddComponent<BoxCollider>(); col.size = p.size;
            Prim(PrimitiveType.Cube, go.transform, "Et", Vector3.zero, p.size, D.col * 0.85f);
            // kesik yüzü (kırmızı et) — en uzun eksenin bir ucunda
            var s = p.size; int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            Vector3 fp, fs;
            if (ax == 0) { fp = new Vector3(s.x * 0.5f, 0, 0); fs = new Vector3(0.08f, s.y * 0.85f, s.z * 0.85f); }
            else if (ax == 1) { fp = new Vector3(0, s.y * 0.5f, 0); fs = new Vector3(s.x * 0.85f, 0.08f, s.z * 0.85f); }
            else { fp = new Vector3(0, 0, s.z * 0.5f); fs = new Vector3(s.x * 0.85f, s.y * 0.85f, 0.08f); }
            var face = Prim(PrimitiveType.Cube, go.transform, "Kesik", fp, fs, new Color(0.55f, 0.05f, 0.05f));
            // kabuk çizgisi
            Prim(PrimitiveType.Cube, go.transform, "Desen", new Vector3(0, s.y * 0.5f, 0) * (ax == 1 ? 0 : 1), new Vector3(s.x * 0.4f, 0.05f, s.z * 0.4f), D.col2 * 0.8f);
            return new PView { go = go, col = col, size = p.size, tier = p.tier, cutFace = face.GetComponent<Renderer>() };
        }

        AView MakeAvatar(int i, string name)
        {
            var A = new AView();
            A.go = new GameObject("Oyuncu " + i); A.go.transform.SetParent(dynRootT, false);
            A.body = Group(A.go.transform, "Gövde");
            Color suit = new Color(0.65f, 0.4f, 0.15f), band = KE.PCOL[i % 4];
            if (!KEAssets.SpawnAvatar(i, A.body))
            {
                Prim(PrimitiveType.Capsule, A.body, "Tulum", new Vector3(0, 0.85f, 0), new Vector3(0.7f, 0.85f, 0.6f), suit);
                Prim(PrimitiveType.Cube, A.body, "Kask", new Vector3(0, 1.62f, 0), new Vector3(0.48f, 0.42f, 0.48f), new Color(0.75f, 0.75f, 0.72f));
                Prim(PrimitiveType.Cube, A.body, "Vizör", new Vector3(0, 1.62f, 0.23f), new Vector3(0.36f, 0.2f, 0.05f), new Color(0.08f, 0.09f, 0.1f));
                Prim(PrimitiveType.Cube, A.body, "Tank", new Vector3(0, 1.1f, -0.35f), new Vector3(0.4f, 0.55f, 0.2f), new Color(0.3f, 0.3f, 0.3f));
            }
            Prim(PrimitiveType.Cube, A.body, "Bant", new Vector3(0, 2.05f, 0), new Vector3(0.3f, 0.06f, 0.3f), band, false, true);
            A.tool = Group(A.body, "Alet"); A.tool.localPosition = new Vector3(0.35f, 1.2f, 0.25f);
            Prim(PrimitiveType.Cube, A.tool, "Alet", new Vector3(0, 0, 0.2f), new Vector3(0.12f, 0.14f, 0.5f), new Color(0.25f, 0.25f, 0.27f));
            var lbl = new GameObject("İsim"); lbl.transform.SetParent(A.go.transform, false); lbl.transform.localPosition = new Vector3(0, 2.4f, 0);
            A.label = MakeText(lbl); A.label.anchor = TextAnchor.LowerCenter; A.label.alignment = TextAlignment.Center;
            A.label.characterSize = 0.06f; A.label.fontSize = 48; A.label.color = band; A.label.text = Esc(name); A.label.richText = true;
            lbl.AddComponent<KEBillboard>();
            A.beam = MakeBeam(KE.WCOL[0]);
            return A;
        }

        // ---------- kaiju ----------
        void UpdateKaiju(float dt, float a)
        {
            var K = V.kaiju;
            if (!K.alive) { if (kRoot && kRoot.activeSelf) kRoot.SetActive(false); return; }
            if (!kRoot || kType != K.type) { BuildKaiju(K.type); kPos = K.pos; kYaw = K.yaw; }
            if (!kRoot.activeSelf) { kRoot.SetActive(true); kPos = K.pos; kYaw = K.yaw; }
            kPos = Vector3.Lerp(kPos, K.pos, a); kYaw = Mathf.LerpAngle(kYaw, K.yaw, a); kScale = Mathf.Lerp(kScale, K.scale, a);
            var D = Kaijus.ALL[K.type];
            float w = K.walk * 2.2f;
            kRoot.transform.position = kPos + Vector3.up * Mathf.Abs(Mathf.Sin(w)) * 0.35f * kScale;
            kRoot.transform.rotation = Quaternion.Euler(0, kYaw, Mathf.Sin(w) * 2);
            kRoot.transform.localScale = Vector3.one * kScale;
            for (int i = 0; i < D.limbs.Length; i++)
            {
                bool on = (K.mask & (1 << i)) != 0;
                if (kPivot[i].gameObject.activeSelf != on) kPivot[i].gameObject.SetActive(on);
                if (!on) continue;
                var L = D.limbs[i]; float ph = i * 1.7f;
                Quaternion r;
                if (L.leg) r = Quaternion.Euler(Mathf.Sin(w + (L.pos.x < 0 ? 0 : Mathf.PI) + (L.pos.z < 0 ? Mathf.PI * 0.5f : 0)) * 24, 0, 0);
                else if (L.arm) r = Quaternion.Euler(-K.atk * 120 + Mathf.Sin(Time.time * 1.5f + ph) * 8, 0, (L.pos.x < 0 ? 1 : -1) * K.atk * 20);
                else if (L.pos.z < -2) r = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.3f) * 18, 0);
                else r = Quaternion.Euler(Mathf.Sin(Time.time * 0.9f + ph) * 5 - K.atk * 15, Mathf.Sin(Time.time * 0.6f + ph) * 10, 0);
                kPivot[i].localRotation = Quaternion.Slerp(kPivot[i].localRotation, r, 1 - Mathf.Exp(-10 * dt));
            }
        }
        void BuildKaiju(int type)
        {
            if (kRoot) Destroy(kRoot);
            kType = type; var D = Kaijus.ALL[type];
            kRoot = new GameObject("Kaiju " + D.name);
            var t = kRoot.transform;
            var body = Prim(PrimitiveType.Cube, t, "Gövde", D.bodyPos, D.bodySize, D.col, true);
            body.GetComponent<Collider>().isTrigger = true;
            var bt = body.AddComponent<KETag>(); bt.kind = KETag.BODY; bt.id = -1;
            kBody = body.transform;
            Prim(PrimitiveType.Cube, t, "Karın", D.bodyPos + new Vector3(0, -D.bodySize.y * 0.1f, D.bodySize.z * 0.5f + 0.05f), new Vector3(D.bodySize.x * 0.6f, D.bodySize.y * 0.7f, 0.1f), D.col2);
            kPivot = new Transform[D.limbs.Length];
            int headIdx = -1;
            for (int i = 0; i < D.limbs.Length; i++)
            {
                var L = D.limbs[i];
                bool hang = L.leg || L.arm;
                var pv_ = Group(t, L.name); pv_.localPosition = hang ? L.pos + Vector3.up * L.size.y * 0.5f : L.pos;
                var g = Prim(PrimitiveType.Cube, pv_, "Et", hang ? Vector3.down * L.size.y * 0.5f : Vector3.zero, L.size, i % 2 == 0 ? D.col : D.col * 0.9f, true);
                g.GetComponent<Collider>().isTrigger = true;
                var tg = g.AddComponent<KETag>(); tg.kind = KETag.LIMB; tg.id = i;
                if (hang) Prim(PrimitiveType.Cube, pv_, "Pençe", Vector3.down * (L.size.y + 0.3f), new Vector3(L.size.x * 1.2f, 0.6f, L.size.z * 1.3f), D.col2 * 0.7f);
                kPivot[i] = pv_;
                if (headIdx < 0 && !hang && L.pos.y > D.bodyPos.y && L.pos.z >= 0) headIdx = i;
            }
            // gözler (kafada ya da gövdenin önünde)
            Transform eyeParent = headIdx >= 0 ? kPivot[headIdx] : t;
            Vector3 c0 = headIdx >= 0 ? Vector3.zero : D.bodyPos; Vector3 sz = headIdx >= 0 ? D.limbs[headIdx].size : D.bodySize;
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, eyeParent, "Göz", c0 + new Vector3(s * sz.x * 0.25f, sz.y * 0.15f, sz.z * 0.5f + 0.05f), new Vector3(sz.x * 0.18f, sz.y * 0.12f, 0.1f), new Color(1f, 0.85f, 0.2f), false, true);
        }

        // ================= EFEKTLER =================
        void HandleFx(FxEv e)
        {
            if (!inGame) return;
            var myPos = playerGo.transform.position;
            float dist = (e.a - myPos).magnitude;
            float near = Mathf.Clamp01(1 - dist / 120f);
            switch ((FxK)e.k)
            {
                case FxK.Explosion:
                    Flash(e.a, e.f, new Color(1f, 0.55f, 0.15f));
                    Burst(e.a, 18, new Color(1f, 0.7f, 0.2f), 12, 0.35f, 0.7f);
                    Burst(e.a, 10, new Color(0.3f, 0.3f, 0.3f), 5, 0.9f, 1.4f);
                    sfx.Play("boom", 0.4f + 0.6f * near); shake = Mathf.Max(shake, 0.9f * near);
                    break;
                case FxK.Stomp:
                    Ring(e.a, e.f, new Color(0.35f, 0.33f, 0.3f));
                    sfx.Play("stomp", 0.3f + 0.7f * near); shake = Mathf.Max(shake, 1.2f * near);
                    break;
                case FxK.Collapse:
                    Burst(e.a, e.f >= 2 ? 10 : 5, new Color(0.38f, 0.36f, 0.33f), 4, e.f >= 2 ? 0.7f : 0.35f, 1.4f);
                    if (collapseSfxT <= 0) { collapseSfxT = 0.15f; sfx.Play("collapse", 0.15f + 0.6f * near); shake = Mathf.Max(shake, 0.3f * near); }
                    break;
                case FxK.Rebuilt:
                    Burst(e.a, 12, KE.WCOL[(int)Wpn.Tamir], 3, 0.15f, 0.6f);
                    if (dist < 40) sfx.Play("buy", 0.5f);
                    break;
                case FxK.ThrowHit:
                    Burst(e.a, 20, new Color(0.5f, 0.03f, 0.05f), 10, 0.6f, 1.2f);
                    ui.Toast($"Fırlatılan {KE.SNAME[Mathf.Clamp(e.i, 0, KE.SKINDS - 1)].ToLower()} kaijuya çarptı! <color=#ffcf4a>-{(int)e.f}</color>");
                    break;
                case FxK.Detach:
                    Burst(e.a, 30, new Color(0.5f, 0.03f, 0.05f), 14, 0.8f, 1.5f);
                    sfx.Play("detach"); sfx.Play("roar", 0.5f);
                    ui.Toast($"<color=#ff6a5a>UZUV KOPTU:</color> {e.s} · parçayı temizleyin!");
                    break;
                case FxK.Sell:
                    Burst(e.a, 10, new Color(0.4f, 1f, 0.5f), 5, 0.3f, 1f);
                    sfx.Play("sell", 0.4f + 0.6f * near);
                    ui.MoneyPop("+" + KE.Money((int)e.f));
                    break;
                case FxK.KaijuDie:
                    Burst(e.a, 50, new Color(0.5f, 0.03f, 0.05f), 18, 1.4f, 2f);
                    sfx.Play("roar"); sfx.Play("win");
                    ui.Banner($"{e.s} DEVRİLDİ!", $"Ekip ödülü +{KE.Money((int)e.f)} · parçaları kamyona taşı, kanı temizle, şehri onar");
                    break;
                case FxK.Wave:
                    sfx.Play("roar");
                    ui.Banner($"KAİJU #{(int)e.f}: {e.s}", "Şehre saldırıyor! Uzuvlarını kopar ama düşen parçalara dikkat.");
                    break;
                case FxK.Hurt:
                    if (e.i == me)
                    {
                        hurtFlash = Mathf.Min(1, hurtFlash + e.f / 40f); shake = Mathf.Max(shake, Mathf.Min(1, e.f / 25f));
                        var k = myPos - e.a; k.y = 0; knock += k.normalized * Mathf.Min(14, e.f * 0.5f);
                        if (e.f > 6) sfx.Play("hurt");
                    }
                    break;
                case FxK.Down:
                    sfx.Play("down");
                    ui.Toast(e.i == me ? "<color=#ff6a5a>DÜŞTÜN!</color> Ekip arkadaşın E basılı tutarak kaldırabilir." : $"<color=#ff6a5a>{Esc(e.s)} düştü!</color> Yanına git, E basılı tut.");
                    break;
                case FxK.Revived:
                    ui.Toast(e.i == me ? "Ayağa kalktın!" : $"{Esc(e.s)} ayağa kalktı.");
                    break;
                case FxK.Split:
                    Burst(e.a, 14, new Color(0.55f, 0.05f, 0.05f), 7, 0.4f, 1f);
                    sfx.Play("split", 0.4f + 0.6f * near);
                    break;
                case FxK.Impact:
                    Ring(e.a, e.f, new Color(0.35f, 0.3f, 0.28f));
                    sfx.Play("stomp", 0.2f + 0.5f * near); shake = Mathf.Max(shake, 0.5f * near);
                    break;
                case FxK.Msg:
                    if (e.i == -1 || e.i == me) { ui.Toast(e.s); if (e.i == me) sfx.Play("no"); }
                    break;
                case FxK.Buy:
                    sfx.Play("buy");
                    ui.Toast($"{Esc(e.s)} yükseltti: <color=#ffcf4a>{KE.UNAME[e.i]}</color> Sv.{(int)e.f}");
                    break;
                case FxK.Clean:
                    if (e.i == me) sfx.Play("clean");
                    break;
            }
        }

        Transform GetPt(Color c, bool lit = false)
        {
            Transform t;
            if (ptPool.Count > 0) { t = ptPool.Pop(); t.gameObject.SetActive(true); }
            else t = Prim(PrimitiveType.Cube, dynRootT, "Parçacık", Vector3.zero, Vector3.one, Color.white, false, true).transform;
            t.GetComponent<Renderer>().sharedMaterial = Mat(c, !lit);
            return t;
        }
        void AddPt(Vector3 at, Vector3 v, float size, float life, Color c, bool grow = false)
        {
            if (pts.Count > 600) return;
            var t = GetPt(c); t.position = at; t.rotation = Random.rotation; t.localScale = Vector3.one * size;
            pts.Add(new Pt { t = t, v = v, life = life, max = life, s0 = Vector3.one * size, grow = grow });
        }
        void Burst(Vector3 at, int n, Color c, float speed, float size, float life)
        {
            for (int i = 0; i < n; i++) AddPt(at + Random.insideUnitSphere * size, Random.insideUnitSphere * speed + Vector3.up * speed * 0.6f, size * Random.Range(0.5f, 1.2f), life * Random.Range(0.6f, 1.1f), c);
        }
        void Spark(Vector3 at, int n, Color c) { for (int i = 0; i < n; i++) AddPt(at, Random.insideUnitSphere * 4 + Vector3.up * 2, 0.07f, 0.3f, c); }
        void Puff(Vector3 at, Color c, float size, float life) { AddPt(at, Vector3.up * 0.5f, size, life, c, true); }
        void Flash(Vector3 at, float r, Color c) { AddPt(at, Vector3.zero, r * 0.8f, 0.35f, c, true); }
        void Ring(Vector3 at, float r, Color c)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                AddPt(new Vector3(at.x, 0.5f, at.z) + d * r * 0.3f, d * r * 1.4f + Vector3.up * 2, r * 0.12f + 0.3f, 0.9f, c);
            }
        }
        void UpdateParticles(float dt)
        {
            for (int i = pts.Count - 1; i >= 0; i--)
            {
                var p = pts[i]; p.life -= dt;
                if (p.life <= 0 || !p.t) { if (p.t) { p.t.gameObject.SetActive(false); ptPool.Push(p.t); } pts.RemoveAt(i); continue; }
                if (!p.grow) p.v += Vector3.down * 12 * dt;
                p.t.position += p.v * dt;
                if (p.t.position.y < 0.05f && !p.grow) { p.t.position = new Vector3(p.t.position.x, 0.05f, p.t.position.z); p.v *= 0.3f; }
                float k = p.life / p.max;
                p.t.localScale = p.grow ? p.s0 * (1.6f - k) * (k < 0.3f ? k / 0.3f : 1) : p.s0 * Mathf.Min(1, k * 2);
            }
        }

        // ================= SİLAH GÖRÜNTÜSÜ =================
        void UpdateVM(float dt)
        {
            bool show = inGame && HaveMe && !MyP.down;
            if (vmRoot.gameObject.activeSelf != show) vmRoot.gameObject.SetActive(show);
            if (!show) return;
            for (int i = 0; i < KE.WCOUNT; i++) if (vms[i].activeSelf != (i == (int)wpn)) vms[i].SetActive(i == (int)wpn);
            vmKick = Mathf.Max(0, vmKick - dt * 4);
            float bob = Mathf.Sin(bobT) * 0.012f;
            var basePos = new Vector3(0.32f + Mathf.Cos(bobT * 0.5f) * 0.01f, -0.28f + bob - vmKick * 0.04f, 0.55f - vmKick * 0.08f);
            vmRoot.localPosition = Vector3.Lerp(vmRoot.localPosition, basePos, 1 - Mathf.Exp(-20 * dt));
            vmRoot.localRotation = Quaternion.Euler(-vmKick * 12, 0, 0);
            var sp = vmSpin[(int)wpn];
            if (!sp) return;
            switch (wpn)
            {
                case Wpn.Testere: if (firing) sp.Rotate(Vector3.right, 2000 * dt, Space.Self); break;
                case Wpn.Matkap: if (firing) sp.Rotate(Vector3.forward, 1800 * dt, Space.Self); sp.localPosition = new Vector3(0, 0.02f, 0.14f) + (firing ? Random.insideUnitSphere * 0.004f : Vector3.zero); break;
                case Wpn.Gravity: sp.localScale = Vector3.one * (firing ? 1.6f + Mathf.Sin(Time.time * 20) * 0.4f : 1); sp.Rotate(Vector3.forward, 200 * dt); break;
                case Wpn.Firca: sp.localRotation = Quaternion.Euler(55 + (firing ? Mathf.Sin(Time.time * 18) * 12 : 0), firing ? Mathf.Sin(Time.time * 9) * 25 : 0, 0); break;
                case Wpn.Tamir: sp.localRotation = Quaternion.Euler(-20 + (firing ? Mathf.Abs(Mathf.Sin(Time.time * 12)) * -40 : 0), 0, 0); break;
            }
        }

        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        public static string Esc(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");
        public bool NearTruck => truckT && playerGo && (playerGo.transform.position - truckT.position).magnitude < 9;
        public Vector3 MyPos => playerGo ? playerGo.transform.position : Vector3.zero;
        public float MyYaw => yaw;
    }

    /// <summary>Yazı kameraya dönsün.</summary>
    public class KEBillboard : MonoBehaviour
    {
        void LateUpdate() { var c = Camera.main; if (c) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position); }
    }
}
