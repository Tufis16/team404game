// Kaiju Ekibi — Steam: başlatma, lobi (oda), 6 haneli oda kodu, arkadaş daveti, "Oyuna katıl". (Ters Tepki TTSteam kopyası)
// Oda = Steam lobisi; oyun bağlantısı FizzySteamworks ile oda sahibinin Steam kimliğine yapılır.
// Steam açık değilse (ya da Steamworks.NET yoksa) oyun KCP ile yerel/IP üzerinden çalışır.
using System;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace KaijuEkip
{
    public class KESteam : MonoBehaviour
    {
        public static KESteam I;
        public const uint APP_ID = 480;          // kendi App ID'n gelene kadar Spacewar
        public bool Ready { get; private set; }
        public string MyName { get; private set; } = "";
        public string Code { get; private set; } = "";
        public event Action<string> OnError;
        public event Action<string> OnHostAddress;   // katılınca: oda sahibinin Steam kimliği

#if !DISABLESTEAMWORKS
        CSteamID lobby;
        Callback<LobbyCreated_t> cbCreated;
        Callback<GameLobbyJoinRequested_t> cbJoinReq;
        Callback<LobbyEnter_t> cbEnter;
        CallResult<LobbyMatchList_t> crList;
        Action<bool> onCreated;
        bool hosting;

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            try
            {
                if (!Packsize.Test() || !DllCheck.Test()) Debug.LogWarning("Steamworks.NET: DLL sürüm uyarısı");
                Ready = SteamAPI.Init();
            }
            catch (Exception e) { Debug.LogWarning("Steam başlatılamadı: " + e.Message); Ready = false; }
            if (!Ready)
            {
                Debug.Log("Steam yok: KCP (yerel/IP) kullanılacak. Steam'i açıp oyunu yeniden başlat.");
                // FizzySteamworks, OnEnable'da 1 sn sonrasına Steam röle başlatmayı kurar; Steam yoksa
                // bu kırmızı hata basar. Zamanlanmış çağrıyı iptal edip bileşeni kapat.
                foreach (var mb in GetComponents<MonoBehaviour>())
                    if (mb && mb.GetType().Name.Contains("Fizzy")) { mb.CancelInvoke(); mb.enabled = false; }
                return;
            }
            MyName = SteamFriends.GetPersonaName();
            cbCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            cbJoinReq = Callback<GameLobbyJoinRequested_t>.Create(r => JoinLobby(r.m_steamIDLobby));
            cbEnter = Callback<LobbyEnter_t>.Create(OnLobbyEnter);
            crList = CallResult<LobbyMatchList_t>.Create(OnLobbyList);
        }
        void Start()
        {
            if (!Ready) return;
            // oyun Steam arkadaş listesinden "Oyuna katıl" ile açıldıysa: +connect_lobby <id>
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) JoinLobby(new CSteamID(id));
        }
        void Update() { if (Ready) SteamAPI.RunCallbacks(); }
        void OnApplicationQuit() { if (!Ready) return; LeaveLobby(); SteamAPI.Shutdown(); }

        /* oda aç: herkese açık lobi + 6 haneli kod (lobi aramasında bulunsun diye) */
        public void CreateLobby(Action<bool> done)
        {
            if (!Ready) { done(false); return; }
            onCreated = done;
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, KE.MAX_PLAYERS);
        }
        void OnLobbyCreated(LobbyCreated_t r)
        {
            if (r.m_eResult != EResult.k_EResultOK) { OnError?.Invoke("Steam lobisi açılamadı (" + r.m_eResult + ")"); onCreated?.Invoke(false); return; }
            lobby = new CSteamID(r.m_ulSteamIDLobby); hosting = true;
            Code = UnityEngine.Random.Range(100000, 1000000).ToString();
            SteamMatchmaking.SetLobbyData(lobby, "ke_game", "kaijuekip1");
            SteamMatchmaking.SetLobbyData(lobby, "ke_code", Code);
            SteamMatchmaking.SetLobbyData(lobby, "ke_host", SteamUser.GetSteamID().ToString());
            onCreated?.Invoke(true);
        }
        /* koda göre oda bul ve katıl */
        public void JoinByCode(string code)
        {
            if (!Ready) return;
            code = (code ?? "").Trim();
            if (code.Length >= 15 && ulong.TryParse(code, out var direct)) { JoinLobby(new CSteamID(direct)); return; }   // lobi numarası
            SteamMatchmaking.AddRequestLobbyListStringFilter("ke_game", "kaijuekip1", ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter("ke_code", code, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(5);
            crList.Set(SteamMatchmaking.RequestLobbyList());
        }
        void OnLobbyList(LobbyMatchList_t r, bool ioFail)
        {
            if (ioFail || r.m_nLobbiesMatching == 0) { OnError?.Invoke("Bu kodla açık oda yok."); return; }
            JoinLobby(SteamMatchmaking.GetLobbyByIndex(0));
        }
        void JoinLobby(CSteamID id) { hosting = false; SteamMatchmaking.JoinLobby(id); }
        void OnLobbyEnter(LobbyEnter_t r)
        {
            lobby = new CSteamID(r.m_ulSteamIDLobby);
            if (hosting) return;                                    // kendi lobimize girdik (oda sahibi)
            string host = SteamMatchmaking.GetLobbyData(lobby, "ke_host");
            Code = SteamMatchmaking.GetLobbyData(lobby, "ke_code");
            if (string.IsNullOrEmpty(host)) { OnError?.Invoke("Oda bilgisi okunamadı."); return; }
            if (host == SteamUser.GetSteamID().ToString()) { OnError?.Invoke("Bu senin kendi odan."); return; }
            OnHostAddress?.Invoke(host);
        }
        public void Invite() { if (Ready && lobby.IsValid()) SteamFriends.ActivateGameOverlayInviteDialog(lobby); }
        public void LeaveLobby() { if (Ready && lobby.IsValid()) SteamMatchmaking.LeaveLobby(lobby); lobby = CSteamID.Nil; hosting = false; Code = ""; }
#else
        void Awake() { I = this; Ready = false; }
        public void CreateLobby(Action<bool> done) => done(false);
        public void JoinByCode(string code) { OnError?.Invoke("Steam yok"); }
        public void Invite() { }
        public void LeaveLobby() { }
        void Unused() { OnHostAddress?.Invoke(""); }
#endif
    }
}
