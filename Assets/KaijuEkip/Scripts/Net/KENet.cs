// Kaiju Ekibi ağ yöneticisi (Mirror). Oyuncu prefab'ı yok: her şey mesajla gider.
// Sunucu (oda sahibi) KESim'i çalıştırır; durum 15 Hz, yapı canları 5 Hz (değiştikçe), olaylar anında yayınlanır.
// Taşıma: Steam açıksa FizzySteamworks, değilse KCP (yerel test / IP).
using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace KaijuEkip
{
    public class KENet : NetworkManager
    {
        public static KENet I;

        class Seat { public string name; public NetworkConnectionToClient conn; }
        readonly List<Seat> seats = new List<Seat>();
        public KESim sim;
        float snapT, structT, structFullT, looseAllT;
        public string lobbyCode = "";

        public event Action<KLobbyMsg> OnLobby;
        public event Action<KStartMsg> OnStartGame;
        public event Action<KSnapMsg> OnSnap;
        public event Action<KStructMsg> OnStruct;
        public event Action<FxEv[]> OnFx;
        public event Action<string> OnDeny;
        public event Action OnLeft;
        public string myName = "TEMİZLİKÇİ";
        public bool IsHost => NetworkServer.active;

        public override void Awake()
        {
            base.Awake();
            I = this;
            autoCreatePlayer = false;
            playerPrefab = null;
            maxConnections = KE.MAX_PLAYERS;
        }

        public void PickTransport(bool steam)
        {
            Transport want = null;
            foreach (var t in GetComponents<Transport>())
            {
                bool isFizzy = t.GetType().Name.Contains("Fizzy");
                if (steam == isFizzy) { want = t; break; }
            }
            if (want == null) want = GetComponent<Transport>();
            transport = want;
            Transport.active = want;
        }

        // ================= SUNUCU =================
        public override void OnStartServer()
        {
            base.OnStartServer();
            seats.Clear(); sim = null;
            NetworkServer.RegisterHandler<KHelloMsg>(SvHello);
            NetworkServer.RegisterHandler<KPoseMsg>(SvPose);
            NetworkServer.RegisterHandler<KActMsg>(SvAct);
            NetworkServer.RegisterHandler<KAgainMsg>(SvAgain);
        }
        public override void OnStopServer() { base.OnStopServer(); seats.Clear(); sim = null; }

        void SvHello(NetworkConnectionToClient conn, KHelloMsg m)
        {
            if (seats.Any(s => s.conn == conn)) return;
            if (sim != null) { conn.Send(new KDenyMsg { why = "Vardiya başladı, bir sonrakine katıl." }); StartCoroutine(Kick(conn)); return; }
            if (seats.Count >= KE.MAX_PLAYERS) { conn.Send(new KDenyMsg { why = "Ekip dolu (en fazla 4)." }); StartCoroutine(Kick(conn)); return; }
            string nm = string.IsNullOrWhiteSpace(m.name) ? "TEMİZLİKÇİ" : m.name.Trim();
            if (nm.Length > 14) nm = nm.Substring(0, 14);
            seats.Add(new Seat { name = nm, conn = conn });
            BroadcastLobby();
        }
        System.Collections.IEnumerator Kick(NetworkConnectionToClient c) { yield return new WaitForSeconds(0.5f); if (c != null) c.Disconnect(); }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            int i = seats.FindIndex(s => s.conn == conn);
            if (i >= 0)
            {
                if (sim == null) { seats.RemoveAt(i); BroadcastLobby(); }
                else
                {
                    seats[i].conn = null;
                    if (i < sim.players.Count)
                    {
                        var p = sim.players[i]; p.gone = true; p.firing = false;
                        sim.DropAll(p);
                    }
                }
            }
            base.OnServerDisconnect(conn);
        }
        void BroadcastLobby()
        {
            var arr = seats.Select(s => new KSeat { name = s.name }).ToArray();
            for (int i = 0; i < seats.Count; i++) if (seats[i].conn != null) seats[i].conn.Send(new KLobbyMsg { seats = arr, you = i, code = lobbyCode });
        }
        int PidOf(NetworkConnectionToClient conn) => seats.FindIndex(s => s.conn == conn);

        public void ServerStartGame()
        {
            if (!NetworkServer.active || seats.Count == 0) return;
            long seed = UnityEngine.Random.Range(1, int.MaxValue);
            var cs = KECityScene.Find();   // KEGame sahnede yoksa Start'ta kurar
            var cityData = cs ? cs.City : KECity.Make(7, KEAssets.Kit);
            sim = new KESim(seed, seats.Select(s => s.name).ToList(), cityData);
            for (int i = 0; i < seats.Count; i++) if (seats[i].conn != null) seats[i].conn.Send(new KStartMsg { you = i, seed = seed });
            snapT = 0; structT = 0; structFullT = 0;
            SendStruct();
        }
        void SvAgain(NetworkConnectionToClient conn, KAgainMsg m)
        {
            if (conn != NetworkServer.localConnection || sim == null || !sim.Over) return;
            seats.RemoveAll(s => s.conn == null);
            ServerStartGame();
        }
        void SvPose(NetworkConnectionToClient conn, KPoseMsg m)
        {
            int pid = PidOf(conn); if (pid < 0 || sim == null) return;
            if (float.IsNaN(m.pos.x) || float.IsNaN(m.yaw) || m.pos.sqrMagnitude > 1e7f) return;
            sim.SetPose(pid, m.pos, m.yaw, m.pitch, m.wpn, m.firing);
        }
        void SvAct(NetworkConnectionToClient conn, KActMsg m)
        {
            int pid = PidOf(conn); if (pid < 0 || sim == null) return;
            sim.Act(pid, m);
            FlushFx();
        }

        public override void Update()
        {
            base.Update();
            if (!NetworkServer.active || sim == null) return;
            if (!sim.Over) sim.Tick(Mathf.Min(Time.deltaTime, 0.05f));
            FlushFx();
            snapT -= Time.deltaTime; structT -= Time.deltaTime; structFullT -= Time.deltaTime;
            looseAllT -= Time.deltaTime;
            if (snapT <= 0)
            {
                snapT = 1f / 15f;
                bool all = looseAllT <= 0; if (all) looseAllT = 1f;
                NetworkServer.SendToAll(sim.Snap(all));
            }
            if ((sim.structDirty && structT <= 0) || structFullT <= 0) SendStruct();
        }
        void SendStruct()
        {
            sim.structDirty = false; structT = 0.2f; structFullT = 2f;
            NetworkServer.SendToAll(new KStructMsg { hp = sim.StructBytes() });
        }
        void FlushFx()
        {
            if (sim == null) return;
            var fx = sim.TakeFx();
            if (fx.Count > 0) NetworkServer.SendToAll(new KFxMsg { fx = fx.ToArray() });
        }

        // ================= İSTEMCİ =================
        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterHandler<KLobbyMsg>(m => OnLobby?.Invoke(m));
            NetworkClient.RegisterHandler<KDenyMsg>(m => OnDeny?.Invoke(m.why));
            NetworkClient.RegisterHandler<KStartMsg>(m => OnStartGame?.Invoke(m));
            NetworkClient.RegisterHandler<KSnapMsg>(m => OnSnap?.Invoke(m));
            NetworkClient.RegisterHandler<KStructMsg>(m => OnStruct?.Invoke(m));
            NetworkClient.RegisterHandler<KFxMsg>(m => OnFx?.Invoke(m.fx));
        }
        public override void OnClientConnect()
        {
            base.OnClientConnect();
            NetworkClient.Send(new KHelloMsg { name = myName });
        }
        bool leaving;
        public override void OnClientDisconnect() { base.OnClientDisconnect(); if (!leaving) OnLeft?.Invoke(); leaving = false; }

        public void SendPose(Vector3 pos, float yaw, float pitch, Wpn w, bool firing)
        {
            if (NetworkClient.isConnected) NetworkClient.Send(new KPoseMsg { pos = pos, yaw = yaw, pitch = pitch, wpn = (byte)w, firing = firing }, Channels.Unreliable);
        }
        public void SendAct(ActT t, HitK kind = 0, int id = -1, Vector3 v = default, Vector3 d = default)
        {
            if (NetworkClient.isConnected) NetworkClient.Send(new KActMsg { t = (byte)t, kind = (byte)kind, id = id, v = v, d = d });
        }
        public void SendAgain() { if (NetworkClient.isConnected) NetworkClient.Send(new KAgainMsg()); }

        public void Leave()
        {
            leaving = NetworkClient.active;
            if (NetworkServer.active && NetworkClient.isConnected) StopHost();
            else if (NetworkClient.active) StopClient();
            else if (NetworkServer.active) StopServer();
        }
    }
}
