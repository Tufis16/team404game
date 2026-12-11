// Ters Tepki — arayüz: menü, lobi, HUD, ekrandaki el + silah (2D pixel art), sandık kartları, TAB, duraklatma, oyun sonu.
// Hepsi kodla kurulur (uGUI); sahneye elle bir şey eklemek gerekmez.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TersTepki
{
    public class TTUI : MonoBehaviour
    {
        public static TTUI I;
        TTNet net; TTGame game; TTSteam steam; TTSfx sfx;
        Canvas canvas; RectTransform root; Font font; Camera cam;
        static readonly Color BG = new Color(0.04f, 0.05f, 0.07f, 0.82f), LINE = new Color(1, 1, 1, 0.12f), GOLD = new Color32(0xff, 0xcf, 0x4a, 255), DIM = new Color32(0xa8, 0xb0, 0xb8, 255);

        // ekranlar
        GameObject menu, lobby, hud, offer, tab, pause, over;
        // menü
        InputField nameIn, codeIn; Text lookName, menuMsg, steamInfo;
        // lobi
        Text roomCode, seatList, lobbyNote; Button startBtn, inviteBtn;
        // HUD
        RawImage vm; Text goldT, stageT, hpT, elT, weakT, objT, objN, diffT, partyT, promptT, bannerT, bannerS, waitT, downT, keysT, bossName; Image hpFill, objFill, bossFill, vignette; GameObject objBar, bossBar, pickupBox;
        Text puName, puUp, puDn; RectTransform itemsRow; Image[] cross = new Image[4];
        Text[] abK = new Text[3], abN = new Text[3]; Image[] abCd = new Image[3], abBox = new Image[3];
        // teklif
        Text offerTitle; Button[] cards = new Button[3]; Text[] cardHead = new Text[3], cardName = new Text[3], cardUp = new Text[3], cardDn = new Text[3]; Image[] cardHeadBg = new Image[3]; Button rerollBtn; Text rerollT;
        // tab
        Text tabText;
        // pause
        Slider sensS, volS;
        // over
        Text overT; Button againBtn;

        public float vmFire, vmKick, vmAlt; public Vector2 vmSway; float vmBob;
        public bool TabOpen => tab && tab.activeSelf;

        void Awake() { I = this; }
        void Start()
        {
            net = TTNet.I ?? FindFirstObjectByType<TTNet>(); game = TTGame.I ?? FindFirstObjectByType<TTGame>();
            steam = TTSteam.I ?? FindFirstObjectByType<TTSteam>(); sfx = TTSfx.I ?? FindFirstObjectByType<TTSfx>();
            cam = Camera.main;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas(); BuildMenu(); BuildLobby(); BuildHud(); BuildOffer(); BuildTab(); BuildPause(); BuildOver();
            Load();
            net.OnLobby += OnLobby;
            net.OnDeny += why => { net.Leave(); ShowMenu(why); };
            steam.OnError += e => { menuMsg.text = e; if (NetworkClientActive()) { } };
            steam.OnHostAddress += addr => { net.PickTransport(true); net.networkAddress = addr; Join(); };
            ShowMenu(null);
        }
        static bool NetworkClientActive() => Mirror.NetworkClient.active;

        // ================= YARDIMCILAR =================
        void BuildCanvas()
        {
            var go = new GameObject("Arayüz"); canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            root = go.GetComponent<RectTransform>();
            if (!FindFirstObjectByType<EventSystem>()) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>(); }
        }
        public bool PointerOverUI() => EventSystem.current && EventSystem.current.IsPointerOverGameObject();
        RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }
        Image Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
        {
            var rt = Rect(parent, name, aMin, aMax, pivot, pos, size); var im = rt.gameObject.AddComponent<Image>(); im.color = col; return im;
        }
        Text Label(Transform parent, string txt, int size, Color col, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sz)
        {
            var rt = Rect(parent, "Yazı", aMin, aMax, pivot, pos, sz); var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = col; t.alignment = anchor; t.text = txt; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }
        Text Fill(Transform parent, string txt, int size, Color col, TextAnchor a) => Label(parent, txt, size, col, a, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Button Btn(Transform parent, string txt, Vector2 pos, Vector2 size, System.Action onClick, Color? col = null, Vector2? anchor = null)
        {
            var a = anchor ?? new Vector2(0.5f, 0.5f);
            var im = Box(parent, "Düğme", a, a, new Vector2(0.5f, 0.5f), pos, size, col ?? new Color(0.16f, 0.18f, 0.22f, 0.95f));
            var b = im.gameObject.AddComponent<Button>(); var cb = b.colors; cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            b.onClick.AddListener(() => { sfx?.Play("ui"); onClick(); });
            Fill(im.transform, txt, 26, Color.white, TextAnchor.MiddleCenter);
            return b;
        }
        InputField Input(Transform parent, string placeholder, Vector2 pos, Vector2 size)
        {
            var im = Box(parent, "Giriş", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, new Color(0.08f, 0.09f, 0.11f, 1));
            var tx = Label(im.transform, "", 28, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 0));
            tx.raycastTarget = true; tx.supportRichText = false;
            var ph = Label(im.transform, placeholder, 26, new Color(1, 1, 1, 0.35f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 0));
            var f = im.gameObject.AddComponent<InputField>(); f.textComponent = tx; f.placeholder = ph; f.characterLimit = 20;
            return f;
        }
        Slider MakeSlider(Transform parent, Vector2 pos, float min, float max, float val, System.Action<float> on)
        {
            var bg = Box(parent, "Kaydırıcı", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(360, 18), new Color(0.2f, 0.22f, 0.26f, 1));
            var fillArea = Rect(bg.transform, "Dolgu", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fill = Box(fillArea, "D", Vector2.zero, new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, GOLD);
            var handleArea = Rect(bg.transform, "TutAlan", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 0));
            var handle = Box(handleArea, "Tut", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 34), Color.white);
            var s = bg.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max; s.value = val; s.onValueChanged.AddListener(v => on(v));
            return s;
        }
        GameObject Screen(string name, Color bg) { var im = Box(root, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, bg); im.raycastTarget = bg.a > 0; return im.gameObject; }
        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // ================= MENÜ =================
        int lookIdx;
        void BuildMenu()
        {
            menu = Screen("Menü", new Color(0, 0, 0, 0.35f));
            var p = Box(menu.transform, "Kutu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 820), BG).transform;
            Label(p, "TERS TEPKİ", 92, GOLD, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(740, 110));
            Label(p, "Element kombo · yan etkili eşyalar · 1-4 kişi co-op", 24, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(740, 40));
            nameIn = Input(p, "ADIN", new Vector2(0, 200), new Vector2(520, 64));
            Btn(p, "◀", new Vector2(-230, 110), new Vector2(64, 60), () => { lookIdx = (lookIdx + TT.LOOKS.Length - 1) % TT.LOOKS.Length; RenderLook(); });
            Btn(p, "▶", new Vector2(230, 110), new Vector2(64, 60), () => { lookIdx = (lookIdx + 1) % TT.LOOKS.Length; RenderLook(); });
            lookName = Label(p, "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(380, 60));
            Btn(p, "ODA KUR", new Vector2(0, 20), new Vector2(520, 76), Host, new Color32(0x5a, 0x3a, 0x8a, 255));
            codeIn = Input(p, "ODA KODU", new Vector2(-90, -80), new Vector2(340, 70));
            Btn(p, "KATIL", new Vector2(175, -80), new Vector2(170, 70), JoinCode);
            menuMsg = Label(p, "", 24, new Color32(0xff, 0x9a, 0x8a, 255), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -160), new Vector2(700, 70));
            steamInfo = Label(p, "", 20, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(720, 80));
            Btn(p, "ÇIK", new Vector2(0, 60), new Vector2(200, 56), () => Application.Quit(), new Color(0.2f, 0.1f, 0.1f, 0.95f), new Vector2(0.5f, 0));
        }
        void RenderLook() { lookName.text = TT.LOOKS[lookIdx]; Save(); }
        public void ShowMenu(string msg)
        {
            game.EndGame();
            SetOnly(menu); menuMsg.text = msg ?? "";
            steamInfo.text = steam.Ready ? $"Steam: <color=#8af09a>{steam.MyName}</color> · Arkadaşlarını Steam'den davet edebilir ya da 6 haneli kodu verebilirsin."
                                         : "<color=#ffcf4a>Steam kapalı</color>: yerel test modu (KCP). Katılmak için kod yerine IP yaz (aynı bilgisayar: localhost).";
            if (steam.Ready && string.IsNullOrWhiteSpace(nameIn.text)) nameIn.text = steam.MyName;
        }
        void SetOnly(GameObject g)
        {
            foreach (var s in new[] { menu, lobby, hud, offer, tab, pause, over }) if (s) s.SetActive(s == g);
        }
        string MyName() { var n = (nameIn.text ?? "").Trim(); return n.Length == 0 ? "KAŞİF" : n.Length > 14 ? n.Substring(0, 14) : n; }
        void Host()
        {
            Save(); net.myName = MyName(); net.myLook = (byte)lookIdx; menuMsg.text = "Oda açılıyor…";
            if (steam.Ready)
                steam.CreateLobby(ok =>
                {
                    if (!ok) { menuMsg.text = "Steam lobisi açılamadı."; return; }
                    net.PickTransport(true); net.lobbyCode = steam.Code; net.StartHost(); ShowLobby();
                });
            else { net.PickTransport(false); net.lobbyCode = "localhost"; net.StartHost(); ShowLobby(); }
        }
        void JoinCode()
        {
            Save(); net.myName = MyName(); net.myLook = (byte)lookIdx;
            var code = (codeIn.text ?? "").Trim();
            if (code.Length == 0) { menuMsg.text = steam.Ready ? "6 haneli oda kodunu yaz ya da Steam davetini kabul et." : "IP adresi yaz (aynı bilgisayar: localhost)."; return; }
            menuMsg.text = "Odaya bağlanılıyor…";
            if (steam.Ready) steam.JoinByCode(code);
            else { net.PickTransport(false); net.networkAddress = code; Join(); }
        }
        void Join() { net.myName = MyName(); net.myLook = (byte)lookIdx; net.StartClient(); ShowLobby(); lobbyNote.text = "Bağlanılıyor…"; }

        // ================= LOBİ =================
        void BuildLobby()
        {
            lobby = Screen("Lobi", new Color(0, 0, 0, 0.35f));
            var p = Box(lobby.transform, "Kutu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 760), BG).transform;
            Label(p, "ODA", 50, GOLD, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(700, 70));
            roomCode = Label(p, "", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(700, 60));
            inviteBtn = Btn(p, "STEAM'DEN ARKADAŞ DAVET ET", new Vector2(0, 190), new Vector2(560, 64), () => steam.Invite(), new Color32(0x2a, 0x4a, 0x6a, 255));
            seatList = Label(p, "", 30, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(0, 130), new Vector2(680, 220));
            lobbyNote = Label(p, "", 22, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(700, 60));
            startBtn = Btn(p, "KAÇIŞI BAŞLAT", new Vector2(0, -210), new Vector2(520, 80), () => net.ServerStartGame(), new Color32(0x3a, 0x7a, 0x4a, 255));
            Btn(p, "AYRIL", new Vector2(0, -300), new Vector2(240, 60), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); }, new Color(0.25f, 0.1f, 0.1f, 0.95f));
        }
        void ShowLobby()
        {
            SetOnly(lobby);
            bool host = net.IsHost;
            startBtn.gameObject.SetActive(host); inviteBtn.gameObject.SetActive(steam.Ready && host);
            roomCode.text = steam.Ready ? $"KOD: <color=#ffcf4a>{steam.Code}</color>" : host ? "YEREL ODA (KCP · port 7777)" : "";
            lobbyNote.text = host ? "Herkes gelince başlat. Tek başına da oynayabilirsin." : "Oda sahibinin başlatması bekleniyor…";
            seatList.text = "";
        }
        void OnLobby(LobbyMsg m)
        {
            if (game.inGame) return;
            if (!lobby.activeSelf) ShowLobby();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < m.seats.Length; i++)
                sb.Append($"<color={Hex(TT.PCOL[i % 4])}>{Esc(m.seats[i].name)}</color>  <size=22><color=#a8b0b8>{TT.LOOKS[m.seats[i].look % 4]}{(i == 0 ? " · ODA SAHİBİ" : "")}{(i == m.you ? " · SEN" : "")}</color></size>\n");
            seatList.text = sb.ToString();
            if (!string.IsNullOrEmpty(m.code) && steam.Ready) roomCode.text = $"KOD: <color=#ffcf4a>{m.code}</color>";
        }
        static string Esc(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");

        // ================= HUD =================
        void BuildHud()
        {
            hud = Screen("HUD", new Color(0, 0, 0, 0));
            var h = hud.transform;
            vignette = Box(h, "Vinyet", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.8f, 0, 0, 0)); vignette.raycastTarget = false;
            // ekrandaki el + silah (2D pixel art)
            var vrt = Rect(h, "ElSilah", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(864, 540));
            vm = vrt.gameObject.AddComponent<RawImage>(); vm.raycastTarget = false; vm.uvRect = new Rect(0, 0, 0.25f, 1);
            // nişangâh
            for (int i = 0; i < 4; i++)
            {
                var v = i < 2; var sz = v ? new Vector2(4, 14) : new Vector2(14, 4);
                var off = i == 0 ? new Vector2(0, 14) : i == 1 ? new Vector2(0, -14) : i == 2 ? new Vector2(-14, 0) : new Vector2(14, 0);
                cross[i] = Box(h, "Nişan", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), off, sz, Color.white); cross[i].raycastTarget = false;
            }
            keysT = Label(h, "<b>SOL TIK</b> ateş · <b>SAĞ TIK</b> element yeteneği · <b>SHIFT</b> atıl · <b>BOŞLUK</b> zıpla · <b>E</b> etkileşim · <b>TAB</b> eşyalar · <b>ESC</b> menü", 20, new Color(1, 1, 1, 0.65f), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -14), new Vector2(1100, 40));
            itemsRow = Rect(h, "Eşyalar", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -52), new Vector2(900, 64));
            var hl = itemsRow.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 6; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;
            // sol alt: can, altın
            var me = Box(h, "Ben", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(24, 24), new Vector2(560, 190), BG).transform;
            goldT = Label(me, "", 40, GOLD, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(300, 50));
            stageT = Label(me, "", 20, DIM, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -20), new Vector2(260, 40));
            var hb = Box(me, "CanÇubuk", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -66), new Vector2(524, 34), new Color(0.15f, 0.05f, 0.05f, 1));
            hpFill = Box(hb.transform, "Dolu", Vector2.zero, new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Color32(0x4a, 0xd0, 0x6a, 255));
            hpT = Fill(hb.transform, "", 24, Color.white, TextAnchor.MiddleCenter);
            elT = Label(me, "", 24, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -110), new Vector2(524, 36));
            weakT = Label(me, "", 20, new Color32(0xff, 0x9a, 0x8a, 255), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -146), new Vector2(524, 40));
            // sağ alt: yetenekler
            string[] keys = { "SOL", "SAĞ", "SHIFT" };
            for (int i = 0; i < 3; i++)
            {
                abBox[i] = Box(h, "Yetenek", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24 - (2 - i) * 118, 24), new Vector2(108, 108), BG);
                abCd[i] = Box(abBox[i].transform, "Bekleme", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 0), new Color(0, 0, 0, 0.6f));
                abK[i] = Label(abBox[i].transform, keys[i], 18, DIM, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -4), new Vector2(100, 26));
                abN[i] = Label(abBox[i].transform, "", 18, Color.white, TextAnchor.LowerCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(-6, 50));
            }
            // sağ üst: hedef
            var ob = Box(h, "Hedef", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(520, 170), BG).transform;
            objT = Label(ob, "", 34, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(-36, 44));
            objN = Label(ob, "", 22, DIM, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -56), new Vector2(-36, 60));
            objBar = Box(ob, "Çubuk", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(-36, 14), new Color(0.2f, 0.1f, 0.3f, 1)).gameObject;
            objFill = Box(objBar.transform, "Dolu", Vector2.zero, new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Color32(0xc0, 0x60, 0xff, 255));
            diffT = Label(ob, "", 22, Color.white, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(18, 12), new Vector2(-36, 32));
            partyT = Label(h, "", 24, Color.white, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -206), new Vector2(520, 300));
            // boss
            bossBar = Box(h, "Boss", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(760, 26), new Color(0.15f, 0.05f, 0.1f, 1)).gameObject;
            bossFill = Box(bossBar.transform, "Dolu", Vector2.zero, new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Color32(0xc0, 0x40, 0x60, 255));
            bossName = Label(bossBar.transform, "", 26, Color.white, TextAnchor.LowerCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(0, 36));
            promptT = Label(h, "", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -180), new Vector2(1100, 120));
            bannerT = Label(h, "", 64, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1400, 90));
            bannerS = Label(h, "", 28, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(1400, 50));
            waitT = Label(h, "", 40, GOLD, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1400, 120));
            downT = Label(h, "", 54, new Color32(0xff, 0x6a, 0x5a, 255), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1400, 160));
            // eşya alındı kutusu
            pickupBox = Box(h, "Alındı", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 600), new Vector2(760, 170), BG).gameObject;
            puName = Label(pickupBox.transform, "", 34, Color.white, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(-20, 46));
            puUp = Label(pickupBox.transform, "", 22, new Color32(0x8a, 0xf0, 0x9a, 255), TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(-30, 44));
            puDn = Label(pickupBox.transform, "", 22, new Color32(0xff, 0x8a, 0x7a, 255), TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(-30, 44));
            pickupBox.SetActive(false);
        }
        public void ShowHud() { SetOnly(hud); }

        float bannerLeft, puLeft, vigA;
        public void Banner(string big, string small, float sec) { bannerT.text = big; bannerS.text = small; bannerLeft = sec; }
        public void Vignette(float a) { vigA = Mathf.Max(vigA, a); }
        public void PickupPop(string k, int n)
        {
            var I = Items.Get(k); if (I == null) return;
            puName.text = $"{I.name}{(n > 1 ? " ×" + n : "")}  <size=22><color={Elements.Hex(I.el)}>{Elements.Name(I.el)}</color></size>";
            puUp.text = "▲ " + I.up; puDn.text = "▼ " + I.down; puLeft = 4.2f; pickupBox.SetActive(true);
        }

        // dünya üstü yazılar (hasar sayıları, sandık etiketleri, isimler, düşman can çubukları)
        class Floater { public Text t; public Vector3 pos; public float life, age; }
        readonly List<Floater> floats = new List<Floater>();
        public void FloatText(Vector3 pos, string txt, Color col, int size, float life)
        {
            var t = Label(hud.transform, txt, size, col, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 60));
            t.fontStyle = FontStyle.Bold;
            floats.Add(new Floater { t = t, pos = pos, life = life });
        }
        readonly Dictionary<string, (Text t, int frame)> labels = new Dictionary<string, (Text, int)>();
        public void WorldLabel(string key, Vector3 pos, string txt, Color col)
        {
            if (!labels.TryGetValue(key, out var L)) { L = (Label(hud.transform, txt, 22, col, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 40)), 0); L.t.fontStyle = FontStyle.Bold; }
            L.t.text = txt; L.t.color = col; L.frame = Time.frameCount; labels[key] = L;
            Place(L.t.rectTransform, pos);
        }
        readonly List<(Transform tr, Text t)> nameTags = new List<(Transform, Text)>();
        public void AddNameTag(Transform tr, string name, Color col) { var t = Label(hud.transform, name, 22, col, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 36)); t.fontStyle = FontStyle.Bold; nameTags.Add((tr, t)); }
        class FoeBarUI { public RectTransform rt; public Image fill; public Text label; public int frame; }
        readonly Dictionary<int, FoeBarUI> foeBars = new Dictionary<int, FoeBarUI>();
        public void FoeBar(int id, Vector3 pos, int hp, int max, El el, bool elite, int st, float dist)
        {
            if (dist > 32 || (hp >= max && dist > 14)) { RemoveFoeBar(id); return; }
            if (!foeBars.TryGetValue(id, out var b))
            {
                b = new FoeBarUI(); var bg = Box(hud.transform, "DüşmanCan", Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, 9), new Color(0.1f, 0.02f, 0.02f, 0.85f)); bg.raycastTarget = false;
                b.rt = bg.rectTransform; b.fill = Box(bg.transform, "D", Vector2.zero, new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, new Color32(0xe0, 0x50, 0x40, 255));
                b.label = Label(bg.transform, "", 16, Color.white, TextAnchor.LowerCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(120, 22));
                foeBars[id] = b;
            }
            b.frame = Time.frameCount;
            b.fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hp / (float)Mathf.Max(1, max)), 1);
            string sts = ((st & Elements.ST_BURN) != 0 ? " <color=#ff6a2a>●</color>" : "") + ((st & Elements.ST_WET) != 0 ? " <color=#3ab0ff>●</color>" : "") + ((st & Elements.ST_MUD) != 0 ? " <color=#b08040>●</color>" : "") + ((st & Elements.ST_CHARGE) != 0 ? " <color=#ffe040>●</color>" : "");
            b.label.text = $"<color={Elements.Hex(el)}>{(elite ? "★ " : "")}{Elements.Name(el)}</color>{sts}";
            Place(b.rt, pos);
        }
        public void RemoveFoeBar(int id) { if (foeBars.TryGetValue(id, out var b)) { Destroy(b.rt.gameObject); foeBars.Remove(id); } }
        void Place(RectTransform rt, Vector3 world)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0.1f) { rt.gameObject.SetActive(false); return; }
            rt.gameObject.SetActive(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var lp);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = lp;
        }

        // ================= SANDIK KARTLARI =================
        void BuildOffer()
        {
            offer = Box(root, "Teklif", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.12f, 0.14f, 0.72f)).gameObject;
            offerTitle = Label(offer.transform, "", 54, GOLD, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 360), new Vector2(1400, 140));
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var c = Box(offer.transform, "Kart", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 380, -10), new Vector2(340, 500), new Color(0.07f, 0.07f, 0.09f, 0.97f));
                cards[i] = c.gameObject.AddComponent<Button>(); cards[i].onClick.AddListener(() => PickOffer(idx));
                var cb = cards[i].colors; cb.highlightedColor = new Color(1.4f, 1.4f, 1.4f); cards[i].colors = cb;
                cardHeadBg[i] = Box(c.transform, "Baş", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 48), Color.gray);
                cardHead[i] = Fill(cardHeadBg[i].transform, "", 26, Color.black, TextAnchor.MiddleCenter); cardHead[i].GetComponent<Shadow>().enabled = false;
                cardName[i] = Label(c.transform, "", 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(-24, 90));
                cardUp[i] = Label(c.transform, "", 22, new Color32(0x8a, 0xf0, 0x9a, 255), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(-36, 130));
                cardDn[i] = Label(c.transform, "", 22, new Color32(0xff, 0x8a, 0x7a, 255), TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(-36, 130));
            }
            rerollBtn = Btn(offer.transform, "", new Vector2(0, -330), new Vector2(420, 70), () => { if (game.HaveMe && game.MyP.gold >= game.MyP.rr) net.SendAct(TTSim.ActT.Reroll); }, new Color32(0x3a, 0x30, 0x10, 255));
            rerollT = rerollBtn.GetComponentInChildren<Text>();
            offer.SetActive(false);
        }
        string offerKey = "";
        void RenderOffer()
        {
            bool show = game.inGame && game.HaveMe && !string.IsNullOrEmpty(game.MyP.offer);
            if (offer.activeSelf != show) offer.SetActive(show);
            if (!show) { offerKey = ""; return; }
            var p = game.MyP;
            string key = p.offer + "|" + p.offerN + "|" + p.rr + "|" + (p.gold >= p.rr) + "|" + p.items;
            if (key == offerKey) return; offerKey = key;
            var o = p.offer.Split(',');
            offerTitle.text = $"SANDIKTAN ÇIKANLAR\n<size=26><color=#c8d0d8>Kendine bir eşya seç{(p.offerN > 1 ? $" · {p.offerN - 1} sandık daha bekliyor" : "")}{(game.V.players.Length > 1 ? " · ortakların da aynı kartlardan seçiyor" : "")}</color></size>";
            for (int i = 0; i < 3; i++)
            {
                var I = i < o.Length ? Items.Get(o[i]) : null;
                cards[i].gameObject.SetActive(I != null); if (I == null) continue;
                int have = TTGame.Cnt(p.items, I.key); var c = Elements.Col(I.el);
                cardHeadBg[i].color = c; cardHead[i].text = Elements.Name(I.el).ToUpper();
                cardName[i].text = I.name + (have > 0 ? $"\n<size=20><color=#a8b0b8>elinde {have} tane var</color></size>" : "");
                cardUp[i].text = "<b>ETKİ</b>\n" + I.up; cardDn[i].text = "<b>YAN ETKİ</b>\n" + I.down;
                cards[i].GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.97f);
                var ol = cards[i].GetComponent<Outline>(); if (!ol) ol = cards[i].gameObject.AddComponent<Outline>(); ol.effectColor = c; ol.effectDistance = new Vector2(4, -4);
            }
            rerollT.text = $"YENİLE · <color={(p.gold >= p.rr ? "#ffcf4a" : "#ff6a5a")}>{p.rr} altın</color>";
            rerollBtn.interactable = p.gold >= p.rr;
        }
        void PickOffer(int i)
        {
            if (!game.HaveMe) return; var o = (game.MyP.offer ?? "").Split(',');
            if (i < o.Length && o[i].Length > 0) net.SendAct(TTSim.ActT.PickItem, k: o[i]);
        }

        // ================= TAB · DURAKLAT · SON =================
        void BuildTab()
        {
            tab = Box(root, "Tab", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.75f)).gameObject;
            tabText = Label(tab.transform, "", 26, Color.white, TextAnchor.UpperLeft, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900));
            tab.SetActive(false);
        }
        public void ShowTab(bool on)
        {
            tab.SetActive(on && game.inGame); if (!on || !game.HaveMe) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("<size=40><color=#ffcf4a>ELEMENT ÇEMBERİ</color></size>\n");
            sb.Append($"<color={Elements.Hex(El.Water)}>Su</color> › <color={Elements.Hex(El.Fire)}>Ateş</color> › <color={Elements.Hex(El.Earth)}>Toprak</color> › <color={Elements.Hex(El.Shock)}>Elektrik</color> › <color={Elements.Hex(El.Water)}>Su</color>   (soldaki sağdakini 2 kat vurur, tersi yarım)\n");
            sb.Append("<color=#ff9a8a>Bir elementten eşya topladıkça o elementi yenen elemente karşı kırılganlaşırsın.</color>\n\n");
            sb.Append("<size=34><color=#ffcf4a>TEPKİMELER</color></size> (farklı iki element aynı düşmanda buluşunca)\n");
            foreach (React r in System.Enum.GetValues(typeof(React))) if (r != React.None) sb.Append($"<color={Hex(Reactions.Col(r))}>{Reactions.Name(r)}</color> · {Reactions.Desc(r)}\n");
            sb.Append("\n<size=34><color=#ffcf4a>EŞYALARIN</color></size>\n");
            var items = TTGame.ParseItems(game.MyP.items);
            if (items.Count == 0) sb.Append("Henüz eşyan yok. Sandık aç!\n");
            foreach (var kv in items) { var I = Items.Get(kv.Key); if (I == null) continue; sb.Append($"<color={Elements.Hex(I.el)}>{I.name} ×{kv.Value}</color>  <color=#8af09a>▲ {I.up}</color>  <color=#ff8a7a>▼ {I.down}</color>\n"); }
            sb.Append("\n<size=34><color=#ffcf4a>TAKIM</color></size>\n");
            foreach (var q in game.V.players) { var el = Stats.Dom(k => TTGame.Cnt(q.items, k)); sb.Append($"<color={Hex(TT.PCOL[q.id % 4])}>{Esc(q.name)}</color> · <color={Elements.Hex(el)}>{Elements.Name(el)}</color> · {q.kills} leş\n"); }
            tabText.text = sb.ToString();
        }
        void BuildPause()
        {
            pause = Box(root, "Duraklat", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.7f)).gameObject;
            var p = Box(pause.transform, "Kutu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 560), BG).transform;
            Label(p, "DURAKLATILDI", 50, GOLD, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(600, 70));
            Label(p, "Fare hassasiyeti", 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 130), new Vector2(500, 40));
            sensS = MakeSlider(p, new Vector2(0, 90), 0.2f, 3f, 1f, v => { game.sens = v; Save(); });
            Label(p, "Ses", 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(500, 40));
            volS = MakeSlider(p, new Vector2(0, -10), 0f, 1f, 0.7f, v => { AudioListener.volume = v; Save(); });
            Btn(p, "DEVAM", new Vector2(0, -100), new Vector2(360, 70), () => { game.paused = false; ShowPause(false); game.LockMouse(true); }, new Color32(0x3a, 0x7a, 0x4a, 255));
            Btn(p, "ODADAN ÇIK", new Vector2(0, -190), new Vector2(360, 64), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); }, new Color(0.3f, 0.1f, 0.1f, 0.95f));
            pause.SetActive(false);
        }
        public void ShowPause(bool on) { pause.SetActive(on); if (on) game.LockMouse(false); }
        void BuildOver()
        {
            over = Box(root, "Son", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.75f)).gameObject;
            overT = Label(over.transform, "", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1200, 300));
            againBtn = Btn(over.transform, "TEKRAR DENE", new Vector2(0, -90), new Vector2(400, 76), () => net.SendAgain(), new Color32(0x3a, 0x7a, 0x4a, 255));
            Btn(over.transform, "MENÜ", new Vector2(0, -180), new Vector2(300, 64), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); });
            over.SetActive(false);
        }
        public void ShowOver()
        {
            over.SetActive(true); againBtn.gameObject.SetActive(net.IsHost);
            var V = game.V;
            var sb = new System.Text.StringBuilder($"<size=80><color=#ff6a5a>HEPİNİZ DÜŞTÜNÜZ</color></size>\nBölge {V.stage} · {Mathf.FloorToInt(V.t / 60)}:{Mathf.FloorToInt(V.t % 60):00}\n");
            foreach (var q in V.players) sb.Append($"<color={Hex(TT.PCOL[q.id % 4])}>{Esc(q.name)}</color>: {q.kills} leş\n");
            if (!net.IsHost) sb.Append("<size=24><color=#a8b0b8>Oda sahibi tekrar başlatabilir.</color></size>");
            overT.text = sb.ToString();
        }

        // ================= HER KARE =================
        static readonly string[] DIFF_N = { "KOLAY", "ORTA", "ZOR", "ÇOK ZOR", "DELİCE", "İMKANSIZ", "HAHAHA" };
        static readonly Color[] DIFF_C = { new Color32(0x8a, 0xf0, 0x9a, 255), new Color32(0xff, 0xe0, 0x60, 255), new Color32(0xff, 0xa0, 0x40, 255), new Color32(0xff, 0x60, 0x40, 255), new Color32(0xff, 0x40, 0x80, 255), new Color32(0xc0, 0x40, 0xff, 255), Color.red };
        Texture2D[,] vmTex = new Texture2D[5, 4];
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (bannerLeft > 0) { bannerLeft -= dt; if (bannerLeft <= 0) { bannerT.text = ""; bannerS.text = ""; } }
            if (puLeft > 0) { puLeft -= dt; if (puLeft <= 0) pickupBox.SetActive(false); }
            vigA = Mathf.Max(0, vigA - dt * 4); vignette.color = new Color(0.8f, 0, 0, vigA * 0.45f);
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i]; f.age += dt; f.pos += Vector3.up * dt * 0.8f;
                if (f.age > f.life) { Destroy(f.t.gameObject); floats.RemoveAt(i); continue; }
                Place(f.t.rectTransform, f.pos); var c = f.t.color; c.a = 1 - Mathf.Max(0, f.age / f.life - 0.6f) * 2.5f; f.t.color = c;
            }
            foreach (var kv in labels.ToList()) if (kv.Value.frame != Time.frameCount) kv.Value.t.gameObject.SetActive(false);
            foreach (var kv in foeBars.ToList()) if (Time.frameCount - kv.Value.frame > 2) RemoveFoeBar(kv.Key);
            for (int i = nameTags.Count - 1; i >= 0; i--) { if (!nameTags[i].tr) { Destroy(nameTags[i].t.gameObject); nameTags.RemoveAt(i); continue; } Place(nameTags[i].t.rectTransform, nameTags[i].tr.position + Vector3.up * 2.4f); }
            RenderOffer();
            if (hud.activeSelf && game.inGame && game.HaveMe) RenderHud(dt);
        }
        void RenderHud(float dt)
        {
            var V = game.V; var p = game.MyP; var st = game.MyStats(); var el = game.MyEl();
            hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(Mathf.Max(0, p.hp) / (float)Mathf.Max(1, p.max)), 1);
            hpT.text = $"{Mathf.Max(0, p.hp)} / {p.max}";
            goldT.text = $"{p.gold} ALTIN";
            int closed = V.chests == null ? 0 : V.chests.Count(c => !c.open);
            stageT.text = $"BÖLGE {V.stage} · {closed} SANDIK";
            var counts = Elements.All.Select(e => (e, n: Stats.ElCount(k => TTGame.Cnt(p.items, k), e))).Where(x => x.n > 0);
            elT.text = $"<color={Elements.Hex(el)}><b>{Elements.Name(el).ToUpper()}</b></color>   " + string.Join(" · ", counts.Select(x => $"<color={Elements.Hex(x.e)}>{Elements.Name(x.e)} {x.n}</color>"));
            var weaks = Elements.All.Select(e => (e, m: Stats.WeakMult(k => TTGame.Cnt(p.items, k), e))).Where(x => x.m > 1).Select(x => $"<color={Elements.Hex(x.e)}>{Elements.Name(x.e)}</color> +%{Mathf.RoundToInt((x.m - 1) * 100)}");
            weakT.text = weaks.Any() ? "ZAYIF: " + string.Join(", ", weaks) : "";
            // yetenekler
            var me = game.me;
            string[] names = { "Atış", Alt.Name(el), "Atıl" };
            float[] cd = { 0, me.altCd / TT.P_ALTCD, me.dashCd / Mathf.Max(0.01f, st.dashCd) };
            for (int i = 0; i < 3; i++) { abN[i].text = names[i]; abCd[i].rectTransform.anchorMax = new Vector2(1, Mathf.Clamp01(cd[i])); }
            abBox[1].color = Color.Lerp(BG, Elements.Col(el), el == El.None ? 0 : 0.35f);
            // eşyalar
            RenderItems(p.items);
            // hedef
            if (V.phase == 0)
            {
                // dalga ilerlemesi: çubuk bu dalganın ne kadarının geçtiğini gösterir
                int w = Mathf.Max(1, (int)V.wave); float wp = Mathf.Clamp01((V.t - (w - 1) * TT.WAVE_TIME) / TT.WAVE_TIME);
                objT.text = $"DALGA {w}/{TT.WAVES}";
                objN.text = w < TT.WAVES ? "Hayatta kal, sandık açıp güçlen." : "Son dalga! Bitince Element Titanı gelir.";
                objBar.SetActive(true); objFill.rectTransform.anchorMax = new Vector2(wp, 1);
            }
            else if (V.phase == 1)
            {
                float bh = 0; if (V.foes != null) foreach (var f in V.foes) if (f.boss && f.max > 0) { bh = f.hp / (float)f.max; break; }
                objT.text = "ELEMENT TİTANI"; objN.text = "Titanı yenin, ışınlayıcı açılsın.";
                objBar.SetActive(true); objFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(bh), 1);
            }
            else if (V.phase == 2) { objT.text = "BÖLGE TEMİZ"; objN.text = "Işınlayıcıya dön: E ile sonraki bölge."; objBar.SetActive(false); }
            float D = 1 + (V.stage - 1) * 0.7f + V.t / 160f; int di = Mathf.Clamp(Mathf.FloorToInt((D - 1) * 1.6f), 0, 6);
            diffT.text = $"<b>{Mathf.FloorToInt(V.t / 60)}:{Mathf.FloorToInt(V.t % 60):00}</b> · Zorluk: <color={Hex(DIFF_C[di])}><b>{DIFF_N[di]}</b></color>";
            partyT.text = string.Join("\n", V.players.Where(q => q.id != game.ME).Select(q =>
            {
                var qe = Stats.Dom(k => TTGame.Cnt(q.items, k));
                return $"<color={Hex(TT.PCOL[q.id % 4])}>{Esc(q.name)}</color> <size=18><color={Elements.Hex(qe)}>{Elements.Name(qe)}</color></size> {Mathf.Max(0, q.hp)}/{q.max}" + (q.down ? (q.rev > 0 ? $" · <color=#ff8a7a>DÜŞTÜ %{Mathf.RoundToInt(q.rev / 3 * 100)}</color>" : " · <color=#ff8a7a>DÜŞTÜ — yanına git!</color>") : "");
            }));
            // dünya durdu / düştün
            bool frozen = V.choosing != null && V.choosing.Length > 0 && string.IsNullOrEmpty(p.offer);
            waitT.text = frozen ? "DÜNYA DURDU\n<size=26>" + string.Join(", ", V.choosing.Where(id => id != game.ME && id < V.players.Length).Select(id => Esc(V.players[id].name))) + " sandıktan eşya seçiyor…</size>" : "";
            downT.text = p.down ? "DÜŞTÜN\n<size=26>" + (p.rev > 0 ? $"Kaldırılıyorsun… %{Mathf.RoundToInt(p.rev / 3 * 100)}" : "Ortağın yanına gelip 3 saniye durursa ayağa kalkarsın") + "</size>" : "";
            // boss
            int bi = System.Array.FindIndex(V.foes, f => f.boss);
            bossBar.SetActive(bi >= 0);
            if (bi >= 0) { var b = V.foes[bi]; bossFill.rectTransform.anchorMax = new Vector2(b.hp / (float)Mathf.Max(1, b.max), 1); bossName.text = $"ELEMENT TİTANI · <color={Elements.Hex((El)b.el)}>{Elements.Name((El)b.el).ToUpper()}</color>"; }
            promptT.text = game.PromptText();
            foreach (var c in cross) c.color = game.hitT > 0 ? GOLD : Color.white;
            // el + silah
            int ei = (int)el, li = p.look % 4;
            if (!vmTex[ei, li]) { vmTex[ei, li] = Resources.Load<Texture2D>($"TTSprites/vm_{Elements.Key(el)}_{li}"); if (vmTex[ei, li]) vmTex[ei, li].filterMode = FilterMode.Point; }
            vm.texture = vmTex[ei, li]; vm.enabled = !p.down && vm.texture;
            vmFire = Mathf.Max(0, vmFire - dt); vmKick = Mathf.Max(0, vmKick - dt); vmAlt = Mathf.Max(0, vmAlt - dt);
            vmSway *= Mathf.Pow(0.002f, dt); vmSway = Vector2.ClampMagnitude(vmSway, 12);
            int fr = vmAlt > 0 ? 2 : vmFire > 0 ? 1 : vmKick > 0 ? 3 : 0;
            vm.uvRect = new Rect(fr * 0.25f, 0, 0.25f, 1);
            float mv = me.ground ? Mathf.Min(1, me.spd / 5) : 0;
            vmBob += dt * me.spd * 1.25f * (me.ground ? 1 : 0);
            float bx = Mathf.Sin(vmBob * Mathf.PI * 0.5f) * 6 * mv, by = -Mathf.Abs(Mathf.Cos(vmBob * Mathf.PI * 0.5f)) * 5 * mv + (me.ground ? 0 : 4);
            const float PX = 5.4f;   // bir sanat pikseli kaç arayüz birimi (160 px -> 864)
            vm.rectTransform.anchoredPosition = new Vector2(Mathf.Round(bx + vmSway.x) * PX, (Mathf.Round(by + vmSway.y) - 4) * PX);
        }
        string itemsKey = "";
        void RenderItems(string items)
        {
            if (items == itemsKey) return; itemsKey = items;
            foreach (Transform c in itemsRow) Destroy(c.gameObject);
            foreach (var kv in TTGame.ParseItems(items))
            {
                var I = Items.Get(kv.Key); if (I == null) continue;
                var b = Box(itemsRow, "Eşya", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(64, 64), BG);
                var o = b.gameObject.AddComponent<Outline>(); o.effectColor = Elements.Col(I.el); o.effectDistance = new Vector2(3, -3);
                Fill(b.transform, I.icon + (kv.Value > 1 ? $"\n<size=16>×{kv.Value}</size>" : ""), 18, Elements.Col(I.el) == Elements.Col(El.None) ? Color.white : Elements.Col(I.el), TextAnchor.MiddleCenter);
            }
        }

        // ================= KAYIT =================
        void Save()
        {
            PlayerPrefs.SetString("tt_name", nameIn ? nameIn.text : ""); PlayerPrefs.SetInt("tt_look", lookIdx);
            if (sensS) PlayerPrefs.SetFloat("tt_sens", sensS.value); if (volS) PlayerPrefs.SetFloat("tt_vol", volS.value);
        }
        void Load()
        {
            nameIn.text = PlayerPrefs.GetString("tt_name", ""); lookIdx = PlayerPrefs.GetInt("tt_look", 0) % TT.LOOKS.Length;
            sensS.value = PlayerPrefs.GetFloat("tt_sens", 1f); volS.value = PlayerPrefs.GetFloat("tt_vol", 0.7f);
            game.sens = sensS.value; AudioListener.volume = volS.value;
            RenderLook();
        }
    }
}
