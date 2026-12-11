// Kaiju Ekibi — arayüz: menü, lobi, HUD (üstte kaiju can barı), harita, dükkan, duraklatma, oyun sonu.
// Hepsi kodla kurulur (uGUI); sahneye elle bir şey eklemek gerekmez.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace KaijuEkip
{
    public class KEUI : MonoBehaviour
    {
        public static KEUI I;
        KENet net; KEGame game; KESteam steam; KESfx sfx;
        RectTransform root; Font font;
        static readonly Color BG = new Color(0.03f, 0.035f, 0.03f, 0.85f), GREEN = new Color(0.55f, 1f, 0.55f), AMBER = new Color(1f, 0.78f, 0.3f), DIM = new Color(0.62f, 0.66f, 0.6f), RED = new Color(1f, 0.38f, 0.32f);

        GameObject menu, lobby, hud, shop, pause, over;
        // menü
        InputField nameIn, codeIn; Text menuMsg, steamInfo;
        // lobi
        Text roomCode, seatList, lobbyNote; Button startBtn, inviteBtn;
        // hud
        GameObject kBar; Image kFill; Text kName, kHp, phaseT, waveT, moneyT, cityT, partyT, hpT, promptT, bannerT, bannerS, holdT, downT;
        Image cityFill, hpFill, vignette, revFill; GameObject revBar;
        Image[] slotBg = new Image[KE.WCOUNT]; Text[] slotT = new Text[KE.WCOUNT]; Text wHint; Image rocketCd;
        RectTransform toastBox; readonly List<(Text t, float life)> toasts = new List<(Text, float)>();
        Text moneyPop; float moneyPopT, bannerTm;
        // harita
        RectTransform map; Image mapBg; KECity mapCity; readonly List<Image> mapB = new List<Image>(); readonly List<int> mapBIdx = new List<int>(); readonly List<Image> dots = new List<Image>(); int dotN; Text mapHint;
        // dükkan
        Text shopMoney; readonly Text[] upName = new Text[KE.UCOUNT], upInfo = new Text[KE.UCOUNT]; readonly Button[] upBtn = new Button[KE.UCOUNT]; readonly Text[] upBtnT = new Text[KE.UCOUNT];
        // duraklatma
        Slider sensS, volS; Text psxT;
        // son
        Text overT, overS; Button againBtn;

        void Awake() { I = this; }
        void Start()
        {
            net = KENet.I ? KENet.I : FindFirstObjectByType<KENet>(); game = KEGame.I ? KEGame.I : FindFirstObjectByType<KEGame>();
            steam = KESteam.I ? KESteam.I : FindFirstObjectByType<KESteam>(); sfx = KESfx.I ? KESfx.I : FindFirstObjectByType<KESfx>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas(); BuildMenu(); BuildLobby(); BuildHud(); BuildShop(); BuildPause(); BuildOver();
            Load();
            net.OnLobby += OnLobby;
            net.OnDeny += why => { net.Leave(); ShowMenu(why); };
            net.OnLeft += () => { if (game.inGame || lobby.activeSelf) ShowMenu("Bağlantı koptu."); };
            steam.OnError += e => menuMsg.text = e;
            steam.OnHostAddress += addr => { net.PickTransport(true); net.networkAddress = addr; Join(); };
            ShowMenu(null);
        }

        // ================= YARDIMCILAR =================
        void BuildCanvas()
        {
            var go = new GameObject("Arayüz"); var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 10;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            root = go.GetComponent<RectTransform>();
            if (!FindFirstObjectByType<EventSystem>()) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>(); }
        }
        public bool PointerOverUI() => EventSystem.current && EventSystem.current.IsPointerOverGameObject() && Cursor.lockState != CursorLockMode.Locked;
        static readonly Vector2 C = new Vector2(0.5f, 0.5f);
        RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }
        Image Box(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col)
        {
            var rt = Rect(parent, name, aMin, aMax, pivot, pos, size); var im = rt.gameObject.AddComponent<Image>(); im.color = col; im.raycastTarget = false; return im;
        }
        Text Label(Transform parent, string txt, int size, Color col, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sz)
        {
            var rt = Rect(parent, "Yazı", aMin, aMax, pivot, pos, sz); var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = col; t.alignment = anchor; t.text = txt; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.85f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }
        Text Fill(Transform parent, string txt, int size, Color col, TextAnchor a) => Label(parent, txt, size, col, a, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero);
        Button Btn(Transform parent, string txt, Vector2 pos, Vector2 size, System.Action onClick, Color? col = null, Vector2? anchor = null)
        {
            var a = anchor ?? C;
            var im = Box(parent, "Düğme", a, a, C, pos, size, col ?? new Color(0.14f, 0.17f, 0.14f, 0.95f)); im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>(); var cb = b.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.3f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            b.onClick.AddListener(() => { if (sfx) sfx.Play("ui"); onClick(); });
            Fill(im.transform, txt, 26, Color.white, TextAnchor.MiddleCenter);
            return b;
        }
        InputField Input(Transform parent, string placeholder, Vector2 pos, Vector2 size)
        {
            var im = Box(parent, "Giriş", C, C, C, pos, size, new Color(0.06f, 0.07f, 0.06f, 1)); im.raycastTarget = true;
            var tx = Label(im.transform, "", 28, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, C, Vector2.zero, new Vector2(-20, 0));
            tx.raycastTarget = true; tx.supportRichText = false;
            var ph = Label(im.transform, placeholder, 26, new Color(1, 1, 1, 0.35f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, C, Vector2.zero, new Vector2(-20, 0));
            var f = im.gameObject.AddComponent<InputField>(); f.textComponent = tx; f.placeholder = ph; f.characterLimit = 20;
            return f;
        }
        Slider MakeSlider(Transform parent, Vector2 pos, float min, float max, float val, System.Action<float> on)
        {
            var bg = Box(parent, "Kaydırıcı", C, C, C, pos, new Vector2(360, 18), new Color(0.2f, 0.22f, 0.2f, 1)); bg.raycastTarget = true;
            var fillArea = Rect(bg.transform, "Dolgu", Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero);
            var fill = Box(fillArea, "D", Vector2.zero, new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, AMBER);
            var handleArea = Rect(bg.transform, "TutAlan", Vector2.zero, Vector2.one, C, Vector2.zero, new Vector2(-20, 0));
            var handle = Box(handleArea, "Tut", new Vector2(0, 0.5f), new Vector2(0, 0.5f), C, Vector2.zero, new Vector2(24, 34), Color.white); handle.raycastTarget = true;
            var s = bg.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max; s.value = val; s.onValueChanged.AddListener(v => on(v));
            return s;
        }
        GameObject Screen(string name, Color bg) { var im = Box(root, name, Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero, bg); im.raycastTarget = bg.a > 0; return im.gameObject; }
        Image Bar(Transform parent, Vector2 aMin, Vector2 pivot, Vector2 pos, Vector2 size, Color bg, Color fg, out Image fill)
        {
            var b = Box(parent, "Çubuk", aMin, aMin, pivot, pos, size, bg);
            fill = Box(b.transform, "Dolu", Vector2.zero, Vector2.one, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, fg);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0;
            fill.sprite = WhiteSprite();
            return b;
        }
        static Sprite white;
        static Sprite WhiteSprite()
        {
            if (white) return white;
            var tex = Texture2D.whiteTexture; white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)); return white;
        }
        void SetOnly(GameObject g) { foreach (var s in new[] { menu, lobby, hud, shop, pause, over }) if (s) s.SetActive(s == g); }

        // ================= MENÜ =================
        void BuildMenu()
        {
            menu = Screen("Menü", new Color(0, 0, 0, 0.3f));
            var p = Box(menu.transform, "Kutu", C, C, C, Vector2.zero, new Vector2(780, 800), BG).transform;
            Label(p, "KAİJU EKİBİ", 88, AMBER, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(760, 110));
            Label(p, "Temizlik ve müdahale ekibi · kaijuyu parçala, parçaları sat, şehri onar · 2-4 kişi co-op", 22, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -135), new Vector2(740, 60));
            nameIn = Input(p, "ADIN", new Vector2(0, 170), new Vector2(520, 64));
            Btn(p, "ODA KUR", new Vector2(0, 70), new Vector2(520, 76), Host, new Color(0.22f, 0.38f, 0.18f, 1));
            codeIn = Input(p, "ODA KODU / IP", new Vector2(-90, -30), new Vector2(340, 70));
            Btn(p, "KATIL", new Vector2(175, -30), new Vector2(170, 70), JoinCode);
            menuMsg = Label(p, "", 24, RED, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, -115), new Vector2(720, 70));
            steamInfo = Label(p, "", 20, DIM, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(740, 90));
            Btn(p, "ÇIK", new Vector2(0, 60), new Vector2(200, 56), () => Application.Quit(), new Color(0.25f, 0.1f, 0.1f, 0.95f), new Vector2(0.5f, 0));
        }
        public void ShowMenu(string msg)
        {
            game.EndGame();
            SetOnly(menu); menuMsg.text = msg ?? "";
            steamInfo.text = steam.Ready ? $"Steam: <color=#8af09a>{KEGame.Esc(steam.MyName)}</color> · Arkadaşlarını Steam'den davet edebilir ya da 6 haneli kodu verebilirsin."
                                         : "<color=#ffcf4a>Steam kapalı</color>: yerel test modu (KCP). Katılmak için kod yerine IP yaz (aynı bilgisayar: localhost).";
            if (steam.Ready && string.IsNullOrWhiteSpace(nameIn.text)) nameIn.text = steam.MyName;
        }
        string MyName() { var n = (nameIn.text ?? "").Trim(); return n.Length == 0 ? "TEMİZLİKÇİ" : n.Length > 14 ? n.Substring(0, 14) : n; }
        void Host()
        {
            Save(); net.myName = MyName(); menuMsg.text = "Oda açılıyor…";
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
            Save(); net.myName = MyName();
            var code = (codeIn.text ?? "").Trim();
            if (code.Length == 0) { menuMsg.text = steam.Ready ? "6 haneli oda kodunu yaz ya da Steam davetini kabul et." : "IP adresi yaz (aynı bilgisayar: localhost)."; return; }
            menuMsg.text = "Odaya bağlanılıyor…";
            if (steam.Ready) steam.JoinByCode(code);
            else { net.PickTransport(false); net.networkAddress = code; Join(); }
        }
        void Join() { net.myName = MyName(); net.StartClient(); ShowLobby(); lobbyNote.text = "Bağlanılıyor…"; }

        // ================= LOBİ =================
        void BuildLobby()
        {
            lobby = Screen("Lobi", new Color(0, 0, 0, 0.3f));
            var p = Box(lobby.transform, "Kutu", C, C, C, Vector2.zero, new Vector2(760, 760), BG).transform;
            Label(p, "EKİP", 50, AMBER, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(700, 70));
            roomCode = Label(p, "", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(700, 60));
            inviteBtn = Btn(p, "STEAM'DEN ARKADAŞ DAVET ET", new Vector2(0, 190), new Vector2(560, 64), () => steam.Invite(), new Color(0.16f, 0.28f, 0.4f, 1));
            seatList = Label(p, "", 30, Color.white, TextAnchor.UpperCenter, C, C, new Vector2(0.5f, 1), new Vector2(0, 130), new Vector2(680, 220));
            lobbyNote = Label(p, "", 22, DIM, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, -120), new Vector2(700, 60));
            startBtn = Btn(p, "VARDİYAYI BAŞLAT", new Vector2(0, -210), new Vector2(520, 80), () => net.ServerStartGame(), new Color(0.22f, 0.45f, 0.22f, 1));
            Btn(p, "AYRIL", new Vector2(0, -300), new Vector2(240, 60), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); }, new Color(0.25f, 0.1f, 0.1f, 0.95f));
        }
        void ShowLobby()
        {
            SetOnly(lobby);
            bool host = net.IsHost;
            startBtn.gameObject.SetActive(host); inviteBtn.gameObject.SetActive(steam.Ready && host);
            roomCode.text = steam.Ready ? $"KOD: <color=#ffcf4a>{steam.Code}</color>" : host ? "YEREL ODA (KCP · port 7777)" : "";
            lobbyNote.text = host ? "Ekip gelince başlat (2-4 kişi önerilir, tek başına da denenir)." : "Oda sahibinin başlatması bekleniyor…";
            seatList.text = "";
        }
        void OnLobby(KLobbyMsg m)
        {
            if (game.inGame) return;
            if (!lobby.activeSelf) ShowLobby();
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < m.seats.Length; i++)
                sb.Append($"<color={KEGame.Hex(KE.PCOL[i % 4])}>{KEGame.Esc(m.seats[i].name)}</color>  <size=22><color=#a8b0a8>{(i == 0 ? "ODA SAHİBİ" : "")}{(i == m.you ? (i == 0 ? " · SEN" : "SEN") : "")}</color></size>\n");
            seatList.text = sb.ToString();
            if (!string.IsNullOrEmpty(m.code) && steam.Ready) roomCode.text = $"KOD: <color=#ffcf4a>{m.code}</color>";
        }

        // ================= HUD =================
        void BuildHud()
        {
            hud = Screen("HUD", new Color(0, 0, 0, 0));
            var h = hud.transform;
            vignette = Box(h, "Vinyet", Vector2.zero, Vector2.one, C, Vector2.zero, Vector2.zero, new Color(0.7f, 0, 0, 0));
            // nişangâh
            Box(h, "Nişan", C, C, C, Vector2.zero, new Vector2(4, 4), Color.white);
            for (int i = 0; i < 4; i++)
            {
                var off = i == 0 ? new Vector2(0, 12) : i == 1 ? new Vector2(0, -12) : i == 2 ? new Vector2(-12, 0) : new Vector2(12, 0);
                Box(h, "Nişan", C, C, C, off, i < 2 ? new Vector2(2, 8) : new Vector2(8, 2), new Color(1, 1, 1, 0.7f));
            }
            // üst orta: kaiju can barı
            kBar = Bar(h, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(900, 30), new Color(0.12f, 0.03f, 0.03f, 0.9f), new Color(0.75f, 0.12f, 0.1f), out kFill).gameObject;
            kName = Label(kBar.transform, "", 30, Color.white, TextAnchor.LowerCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(0, 40));
            kHp = Fill(kBar.transform, "", 20, Color.white, TextAnchor.MiddleCenter);
            phaseT = Label(h, "", 34, AMBER, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(1000, 50));
            // sol üst: dalga, para, şehir
            var tl = Box(h, "Ekip", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(440, 170), BG).transform;
            waveT = Label(tl, "", 22, DIM, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(-32, 30));
            moneyT = Label(tl, "", 46, GREEN, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -36), new Vector2(-32, 56));
            cityT = Label(tl, "", 20, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(16, -100), new Vector2(-32, 26));
            Bar(tl, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -132), new Vector2(408, 18), new Color(0.15f, 0.12f, 0.1f, 1), new Color(0.5f, 0.75f, 0.9f), out cityFill);
            partyT = Label(h, "", 22, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -200), new Vector2(440, 200));
            // sol alt: can
            var bl = Box(h, "Can", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(20, 20), new Vector2(440, 76), BG).transform;
            Label(bl, "CAN", 18, DIM, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -6), new Vector2(100, 24));
            Bar(bl, new Vector2(0, 0), Vector2.zero, new Vector2(14, 12), new Vector2(412, 30), new Color(0.18f, 0.05f, 0.05f, 1), new Color(0.4f, 0.85f, 0.4f), out hpFill);
            hpT = Label(bl, "", 22, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(14, 12), new Vector2(412, 30));
            // alt orta: alet yuvaları
            var slots = Rect(h, "Aletler", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(KE.WCOUNT * 128, 92));
            for (int i = 0; i < KE.WCOUNT; i++)
            {
                slotBg[i] = Box(slots, "Yuva", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(i * 128, 0), new Vector2(120, 92), BG);
                Box(slotBg[i].transform, "Renk", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 5), KE.WCOL[i]);
                Label(slotBg[i].transform, (i + 1).ToString(), 20, DIM, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -8), new Vector2(40, 24));
                slotT[i] = Label(slotBg[i].transform, KE.WNAME[i], 17, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, C, new Vector2(0, -8), new Vector2(-8, -30));
            }
            rocketCd = Box(slotBg[(int)Wpn.Roket].transform, "Bekleme", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.6f));
            wHint = Label(h, "", 22, DIM, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 122), new Vector2(1100, 34));
            Label(h, "<b>WASD</b> yürü · <b>SHIFT</b> koş · <b>BOŞLUK</b> zıpla · <b>1-7 / TEKER</b> alet · <b>E</b> kamyon/kaldır · <b>M</b> harita · <b>ESC</b> menü", 18, new Color(1, 1, 1, 0.5f), TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 12), new Vector2(900, 30));
            // orta: ipucu, kaldırma, afiş
            promptT = Label(h, "", 26, Color.white, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, -110), new Vector2(1200, 80));
            revBar = Bar(h, C, C, new Vector2(0, -160), new Vector2(300, 14), new Color(0.1f, 0.1f, 0.1f, 0.9f), GREEN, out revFill).gameObject;
            holdT = Label(h, "", 22, new Color(0.5f, 0.9f, 1f), TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 60), new Vector2(900, 30));
            bannerT = Label(h, "", 60, Color.white, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 250), new Vector2(1600, 90));
            bannerS = Label(h, "", 26, DIM, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 190), new Vector2(1600, 50));
            downT = Label(h, "", 50, RED, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 40), new Vector2(1400, 160));
            moneyPop = Label(h, "", 40, GREEN, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(470, -50), new Vector2(400, 60));
            toastBox = Rect(h, "Bildirimler", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 60), new Vector2(640, 300));
            var vl = toastBox.gameObject.AddComponent<VerticalLayoutGroup>(); vl.childAlignment = TextAnchor.LowerLeft; vl.childControlHeight = true; vl.childControlWidth = true; vl.childForceExpandHeight = false; vl.spacing = 4;
            // harita (sağ üst; M ile büyür)
            map = Rect(h, "Harita", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(280, 280));
            mapBg = map.gameObject.AddComponent<Image>(); mapBg.color = new Color(0.04f, 0.06f, 0.04f, 0.85f); mapBg.raycastTarget = false;
            map.gameObject.AddComponent<RectMask2D>();
            mapHint = Label(h, "<b>M</b> harita", 16, DIM, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -302), new Vector2(280, 24));
        }
        public void ShowHud() { SetOnly(hud); bannerT.text = bannerS.text = ""; foreach (var t in toasts) if (t.t) Destroy(t.t.gameObject); toasts.Clear(); }

        public void Toast(string msg)
        {
            if (string.IsNullOrEmpty(msg) || !hud) return;
            var t = Label(toastBox, msg, 22, Color.white, TextAnchor.LowerLeft, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(640, 28));
            toasts.Add((t, 6f));
            while (toasts.Count > 7) { if (toasts[0].t) Destroy(toasts[0].t.gameObject); toasts.RemoveAt(0); }
        }
        public void MoneyPop(string s) { moneyPop.text = s; moneyPopT = 1.6f; }
        public void Banner(string a, string b) { bannerT.text = a; bannerS.text = b; bannerTm = 5f; }

        // ================= DÜKKAN =================
        void BuildShop()
        {
            shop = Screen("Dükkan", new Color(0, 0, 0, 0.45f));
            var p = Box(shop.transform, "Kutu", C, C, C, Vector2.zero, new Vector2(1100, 900), BG).transform;
            Label(p, "KAMYON DÜKKANI", 54, AMBER, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(1000, 70));
            shopMoney = Label(p, "", 34, GREEN, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(1000, 44));
            for (int i = 0; i < KE.UCOUNT; i++)
            {
                int u = i; float y = -160 - i * 74;
                var row = Box(p, "Satır", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1040, 66), new Color(1, 1, 1, 0.04f)).transform;
                upName[i] = Label(row, "", 26, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(16, 10), new Vector2(560, 0));
                upInfo[i] = Label(row, "", 19, DIM, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(16, -16), new Vector2(720, 0));
                upBtn[i] = Btn(row, "", new Vector2(-110, 0), new Vector2(200, 54), () => net.SendAct(ActT.Buy, 0, u), new Color(0.2f, 0.35f, 0.18f, 1), new Vector2(1, 0.5f));
                upBtnT[i] = upBtn[i].GetComponentInChildren<Text>();
            }
            Btn(p, "KAPAT (ESC)", new Vector2(0, 50), new Vector2(300, 60), () => game.SetShop(false), new Color(0.25f, 0.1f, 0.1f, 0.95f), new Vector2(0.5f, 0));
        }
        public void ShowShop(bool on) { shop.SetActive(on); }
        void UpdateShop()
        {
            var V = game.V;
            shopMoney.text = "EKİP KASASI: " + KE.Money(V.money);
            for (int i = 0; i < KE.UCOUNT; i++)
            {
                int lvl = V.upg != null && i < V.upg.Length ? V.upg[i] : 0;
                upName[i].text = $"{KE.UNAME[i]}  <color=#ffcf4a>Sv.{lvl}</color>";
                string extra = (Upg)i == Upg.Gravity ? $" · şu an: {KE.TIERNAME[KE.GravTier(lvl)]} parçalara kadar" : "";
                upInfo[i].text = KE.UDESC[i] + extra;
                if (lvl >= KE.UMAX) { upBtnT[i].text = "EN ÜST"; upBtn[i].interactable = false; continue; }
                int cost = KE.UpgCost((Upg)i, lvl);
                upBtnT[i].text = KE.Money(cost);
                upBtn[i].interactable = V.money >= cost;
            }
        }

        // ================= DURAKLATMA =================
        void BuildPause()
        {
            pause = Screen("Duraklat", new Color(0, 0, 0, 0.55f));
            var p = Box(pause.transform, "Kutu", C, C, C, Vector2.zero, new Vector2(700, 640), BG).transform;
            Label(p, "DURAKLATILDI", 52, AMBER, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(660, 70));
            Label(p, "Fare hassasiyeti", 24, Color.white, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 180), new Vector2(500, 30));
            sensS = MakeSlider(p, new Vector2(0, 145), 0.2f, 3f, 1f, v => { game.sens = v; Save(); });
            Label(p, "Ses", 24, Color.white, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 95), new Vector2(500, 30));
            volS = MakeSlider(p, new Vector2(0, 60), 0f, 1f, 0.7f, v => { AudioListener.volume = v; Save(); });
            psxT = Label(p, "", 24, Color.white, TextAnchor.MiddleCenter, C, C, C, new Vector2(0, 5), new Vector2(600, 30));
            int[] opts = { 240, 300, 400, 0 }; string[] names = { "240p", "300p", "400p", "KAPALI" };
            for (int i = 0; i < opts.Length; i++) { int o = opts[i]; Btn(p, names[i], new Vector2(-225 + i * 150, -40), new Vector2(140, 50), () => { game.SetPsxHeight(o); PlayerPrefs.SetInt("ke_psx", o); RenderPsx(); }); }
            Btn(p, "DEVAM", new Vector2(0, -130), new Vector2(360, 66), () => { game.paused = false; ShowPause(false); }, new Color(0.22f, 0.4f, 0.2f, 1));
            Btn(p, "MENÜYE DÖN", new Vector2(0, -215), new Vector2(360, 60), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); }, new Color(0.25f, 0.1f, 0.1f, 0.95f));
        }
        void RenderPsx() { int h = KEArt.I ? KEArt.I.psxHeight : 0; psxT.text = "PSX çözünürlüğü: <color=#ffcf4a>" + (h > 0 ? h + "p" : "KAPALI") + "</color>"; }
        public void ShowPause(bool on) { pause.SetActive(on); if (on) RenderPsx(); game.LockMouse(!on); }

        // ================= SON =================
        void BuildOver()
        {
            over = Screen("Son", new Color(0.05f, 0, 0, 0.7f));
            var p = Box(over.transform, "Kutu", C, C, C, Vector2.zero, new Vector2(820, 520), BG).transform;
            overT = Label(p, "", 64, RED, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(780, 90));
            overS = Label(p, "", 28, Color.white, TextAnchor.UpperCenter, C, C, new Vector2(0.5f, 1), new Vector2(0, 110), new Vector2(760, 160));
            againBtn = Btn(p, "TEKRAR DENE", new Vector2(0, -90), new Vector2(380, 70), () => net.SendAgain(), new Color(0.22f, 0.4f, 0.2f, 1));
            Btn(p, "MENÜYE DÖN", new Vector2(0, -180), new Vector2(380, 60), () => { net.Leave(); steam.LeaveLobby(); ShowMenu(null); }, new Color(0.25f, 0.1f, 0.1f, 0.95f));
        }

        // ================= HER KARE =================
        void Update()
        {
            if (!game || !game.inGame || !game.hasV) return;
            var V = game.V; float dt = Time.deltaTime;
            bool isOver = V.phase == 2;
            if (isOver && !over.activeSelf)
            {
                over.SetActive(true); hud.SetActive(false); shop.SetActive(false); pause.SetActive(false); game.LockMouse(false);
                overT.text = string.IsNullOrEmpty(V.overWhy) ? "VARDİYA BİTTİ" : V.overWhy;
                overS.text = $"Ulaşılan kaiju: <color=#ffcf4a>{V.wave}</color>\nŞehir bütünlüğü: %{Mathf.RoundToInt(V.city * 100)}\nKasa: {KE.Money(V.money)}";
                againBtn.gameObject.SetActive(net.IsHost);
            }
            else if (!isOver && over.activeSelf) { over.SetActive(false); ShowHud(); }
            if (isOver) return;
            if (shop.activeSelf) UpdateShop();
            if (!hud.activeSelf) return;

            // kaiju barı / evre
            var K = V.kaiju;
            kBar.SetActive(K.alive);
            if (K.alive)
            {
                kFill.fillAmount = K.max > 0 ? (float)K.hp / K.max : 0;
                kName.text = Kaijus.ALL[K.type % Kaijus.ALL.Length].name + $"  <size=20><color=#a8b0a8>KAİJU #{V.wave}</color></size>";
                kHp.text = $"{K.hp:N0} / {K.max:N0}";
                phaseT.text = "";
            }
            else phaseT.text = V.phase == 0 ? $"SONRAKİ KAİJU: <b>{Mathf.CeilToInt(Mathf.Max(0, V.timer))}</b> sn · temizle, onar, yükselt" : "";
            waveT.text = $"VARDİYA · KAİJU {V.wave}";
            moneyT.text = KE.Money(V.money);
            int cp = Mathf.RoundToInt(V.city * 100);
            cityT.text = $"ŞEHİR BÜTÜNLÜĞÜ  <color={(V.city < KE.LOSE_CITY + 0.15f ? "#ff6a5a" : "#ffffff")}>%{cp}</color>  <size=16><color=#a8b0a8>(%{Mathf.RoundToInt(KE.LOSE_CITY * 100)} altı = kayıp)</color></size>";
            cityFill.fillAmount = V.city; cityFill.color = V.city < KE.LOSE_CITY + 0.15f ? new Color(0.9f, 0.3f, 0.25f) : new Color(0.5f, 0.75f, 0.9f);
            // ekip
            var sb = new System.Text.StringBuilder();
            foreach (var p in V.players)
            {
                if (p.id == game.me) continue;
                string st = p.gone ? "<color=#777>ayrıldı</color>" : p.down ? "<color=#ff6a5a>DÜŞTÜ</color>" : $"{p.hp}/{p.max}";
                sb.Append($"<color={KEGame.Hex(KE.PCOL[p.id % 4])}>■</color> {KEGame.Esc(p.name)}  <size=18>{st} · {KE.WNAME[p.wpn % KE.WCOUNT]}</size>\n");
            }
            partyT.text = sb.ToString();
            // ben
            if (game.HaveMe)
            {
                var me = game.MyP;
                hpFill.fillAmount = me.max > 0 ? (float)me.hp / me.max : 0;
                hpT.text = $"{me.hp} / {me.max}";
                downT.text = me.down ? "DÜŞTÜN\n<size=28>Ekip arkadaşın E basılı tutarak seni kaldırabilir</size>" : "";
            }
            for (int i = 0; i < KE.WCOUNT; i++)
            {
                bool sel = i == (int)game.wpn;
                slotBg[i].color = sel ? new Color(0.2f, 0.26f, 0.18f, 0.95f) : BG;
                slotT[i].color = sel ? Color.white : DIM;
            }
            int rl = V.upg != null && V.upg.Length > (int)Upg.Roket ? V.upg[(int)Upg.Roket] : 0;
            rocketCd.rectTransform.sizeDelta = new Vector2(0, 92 * Mathf.Clamp01(game.rocketCd / KE.RocketCd(rl)));
            wHint.text = $"<color={KEGame.Hex(KE.WCOL[(int)game.wpn])}>{KE.WNAME[(int)game.wpn]}</color> · {KE.WHINT[(int)game.wpn]}";
            promptT.text = game.prompt;
            revBar.SetActive(game.reviveProg > 0); revFill.fillAmount = game.reviveProg;
            holdT.text = game.holdingId >= 0 ? "PARÇA TUTULUYOR · kamyona götür" : "";
            vignette.color = new Color(0.7f, 0, 0, game.hurtFlash * 0.45f);
            // afiş, para, bildirimler
            if (bannerTm > 0) { bannerTm -= dt; float a = Mathf.Clamp01(bannerTm); bannerT.color = new Color(1, 1, 1, a); bannerS.color = new Color(DIM.r, DIM.g, DIM.b, a); }
            if (moneyPopT > 0) { moneyPopT -= dt; moneyPop.color = new Color(GREEN.r, GREEN.g, GREEN.b, Mathf.Clamp01(moneyPopT)); } else moneyPop.text = "";
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var (t, life) = toasts[i]; life -= dt;
                if (life <= 0 || !t) { if (t) Destroy(t.gameObject); toasts.RemoveAt(i); continue; }
                toasts[i] = (t, life); t.color = new Color(1, 1, 1, Mathf.Clamp01(life));
            }
            UpdateMap();
        }

        // ================= HARİTA =================
        Vector2 MapPt(Vector3 w, float size)
        {
            float k = size / (KE.BOUND * 2 + 40);
            return new Vector2(w.x * k, w.z * k);
        }
        void UpdateMap()
        {
            float size = game.bigMap ? 860 : 280;
            map.anchorMin = map.anchorMax = game.bigMap ? C : new Vector2(1, 1);
            map.pivot = game.bigMap ? C : new Vector2(1, 1);
            map.anchoredPosition = game.bigMap ? Vector2.zero : new Vector2(-20, -20);
            map.sizeDelta = new Vector2(size, size);
            mapHint.gameObject.SetActive(!game.bigMap);
            var city = game.city;
            if (city != mapCity)
            {
                foreach (var b in mapB) if (b) Destroy(b.gameObject); mapB.Clear(); mapBIdx.Clear();
                mapCity = city;
                foreach (var bd in city.b)
                {
                    int bi = bd.id;
                    var im = Box(map, "B", C, C, C, Vector2.zero, Vector2.zero, Color.grey);
                    mapB.Add(im); mapBIdx.Add(bi);
                }
            }
            for (int i = 0; i < mapB.Count; i++)
            {
                var d = city.b[mapBIdx[i]];
                mapB[i].rectTransform.anchoredPosition = MapPt(d.pos, size);
                mapB[i].rectTransform.sizeDelta = MapPt(d.size, size);
                float f = 1;
                if (game.shp != null && d.pieces.Count > 0)
                {
                    int sum = 0; foreach (int pi in d.pieces) sum += game.shp[pi];
                    f = sum / (255f * d.pieces.Count);
                }
                mapB[i].color = f <= 0 ? new Color(0.35f, 0.12f, 0.1f, 0.9f) : Color.Lerp(new Color(0.75f, 0.45f, 0.2f, 0.9f), new Color(0.38f, 0.42f, 0.38f, 0.9f), f);
            }
            dotN = 0;
            var V = game.V;
            foreach (var b in V.blood) Dot(b.pos, size, new Color(0.6f, 0.05f, 0.08f, 0.9f), Mathf.Max(4, KE.BloodRadius(b.amt) * 2 * size / (KE.BOUND * 2 + 40)));
            foreach (var p in V.parts) Dot(p.pos, size, KE.TIERCOL[p.tier], 4 + p.tier * 2);
            Dot(city.truckPos, size, new Color(0.3f, 1f, 0.4f), 12);
            if (V.kaiju.alive) Dot(V.kaiju.pos, size, new Color(1f, 0.15f, 0.1f), 18 * V.kaiju.scale);
            foreach (var p in V.players)
            {
                if (p.gone) continue;
                Dot(p.id == game.me ? game.MyPos : p.pos, size, KE.PCOL[p.id % 4], p.id == game.me ? 11 : 8);
                if (p.id == game.me)
                {
                    var f = KE.Fwd(game.MyYaw, 0);
                    Dot(game.MyPos + f * (KE.BOUND * 0.04f + 4), size, Color.white, 5);
                }
            }
            for (int i = dotN; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
        }
        void Dot(Vector3 w, float size, Color c, float px)
        {
            if (dotN >= dots.Count) dots.Add(Box(map, "Nokta", C, C, C, Vector2.zero, Vector2.one, Color.white));
            var d = dots[dotN++]; if (!d.gameObject.activeSelf) d.gameObject.SetActive(true);
            d.transform.SetAsLastSibling();
            d.rectTransform.anchoredPosition = MapPt(w, size); d.rectTransform.sizeDelta = new Vector2(px, px); d.color = c;
        }

        // ================= AYARLAR =================
        void Save()
        {
            PlayerPrefs.SetString("ke_name", nameIn ? nameIn.text : "");
            if (sensS) PlayerPrefs.SetFloat("ke_sens", sensS.value); if (volS) PlayerPrefs.SetFloat("ke_vol", volS.value);
        }
        void Load()
        {
            nameIn.text = PlayerPrefs.GetString("ke_name", "");
            sensS.value = PlayerPrefs.GetFloat("ke_sens", 1f); volS.value = PlayerPrefs.GetFloat("ke_vol", 0.7f);
            game.sens = sensS.value; AudioListener.volume = volS.value;
            if (PlayerPrefs.HasKey("ke_psx")) game.SetPsxHeight(PlayerPrefs.GetInt("ke_psx"));
        }
    }
}
