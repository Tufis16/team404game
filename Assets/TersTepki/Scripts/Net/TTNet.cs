// Ters Tepki ağ yöneticisi (Mirror). Oyuncu prefab'ı yok: her şey mesajlarla gider.
// Sunucu (oda sahibi) simülasyonu çalıştırır, 15 Hz durum + anlık görsel olaylar yayınlar.
// Taşıma: Steam açıksa FizzySteamworks (Steam P2P, NAT derdi yok), değilse KCP (yerel test / IP ile).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mirror;
using UnityEngine;

namespace TersTepki
{
    public class TTNet : NetworkManager
    {
        public static TTNet I;
        public const int MAX_PLAYERS = 4;

        // ---------- sunucu ----------
        class Seat { public string name; public byte look; public NetworkConnectionToClient conn; }
        readonly List<Seat> seats = new List<Seat>();
        public TTSim sim;
        readonly Dictionary<int, (Vector3 pos, float yaw)> ppos = new Dictionary<int, (Vector3, float)>();
        readonly Dictionary<int, PoseMsg> pextra = new Dictionary<int, PoseMsg>();
        float snapT;
        public string lobbyCode = "";

        // ---------- istemci tarafı olaylar (TTGame / TTUI dinler) ----------
        public event Action<LobbyMsg> OnLobby;
        public event Action<StartMsg> OnStartGame;
        public event Action<SnapMsg> OnSnap;
        public event Action<FxEvent[]> OnFx;
        public event Action<ShotFxMsg> OnShotFx;
        public event Action<string> OnDeny;
        public event Action OnLeft;
        public string myName = "KAŞİF";
        public byte myLook;
        public bool IsHost => NetworkServer.active;

        public override void Awake()
        {
            base.Awake();
            I = this;
            autoCreatePlayer = false;
            playerPrefab = null;
            maxConnections = MAX_PLAYERS;
        }

        /* Hangi taşıma kullanılacak: Steam varsa FizzySteamworks, yoksa KCP */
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
            seats.Clear(); sim = null; ppos.Clear(); pextra.Clear();
            NetworkServer.RegisterHandler<HelloMsg>(SvHello);
            NetworkServer.RegisterHandler<PoseMsg>(SvPose);
            NetworkServer.RegisterHandler<ActMsg>(SvAct);
            NetworkServer.RegisterHandler<ShotFxMsg>(SvShot);
            NetworkServer.RegisterHandler<AgainMsg>(SvAgain);
        }
        public override void OnStopServer() { base.OnStopServer(); seats.Clear(); sim = null; }

        void SvHello(NetworkConnectionToClient conn, HelloMsg m)
        {
            if (seats.Any(s => s.conn == conn)) return;
            if (sim != null) { conn.Send(new DenyMsg { why = "Kaçış başladı, bir sonrakine katıl." }); StartCoroutine(Kick(conn)); return; }
            if (seats.Count >= MAX_PLAYERS) { conn.Send(new DenyMsg { why = "Oda dolu." }); StartCoroutine(Kick(conn)); return; }
            string nm = string.IsNullOrWhiteSpace(m.name) ? "KAŞİF" : m.name.Trim();
            if (nm.Length > 14) nm = nm.Substring(0, 14);
            seats.Add(new Seat { name = nm, look = (byte)(m.look % TT.LOOKS.Length), conn = conn });
            BroadcastLobby();
        }
        System.Collections.IEnumerator Kick(NetworkConnectionToClient c) { yield return new WaitForSeconds(0.5f); if (c != null) c.Disconnect(); }

        public override void OnServerDisconnect(NetworkConnectionToClient conn)
        {
            int i = seats.FindIndex(s => s.conn == conn);
            if (i >= 0)
            {
                if (sim == null) { seats.RemoveAt(i); BroadcastLobby(); }
                else { seats[i].conn = null; if (i < sim.players.Count) { var p = sim.players[i]; p.down = true; p.hp = 0; } }
            }
            base.OnServerDisconnect(conn);
        }
        void BroadcastLobby()
        {
            var arr = seats.Select(s => new SeatInfo { name = s.name, look = s.look }).ToArray();
            for (int i = 0; i < seats.Count; i++) if (seats[i].conn != null) seats[i].conn.Send(new LobbyMsg { seats = arr, you = i, code = lobbyCode });
        }
        int PidOf(NetworkConnectionToClient conn) => seats.FindIndex(s => s.conn == conn);

        /* oda sahibi BAŞLAT'a basınca */
        public void ServerStartGame()
        {
            if (!NetworkServer.active || seats.Count == 0) return;
            sim = new TTSim(seats.Select(s => (s.name, (int)s.look)).ToList());
            ppos.Clear(); pextra.Clear();
            for (int i = 0; i < seats.Count; i++) if (seats[i].conn != null) seats[i].conn.Send(new StartMsg { you = i, seed = sim.seed });
            snapT = 0;
        }
        void SvAgain(NetworkConnectionToClient conn, AgainMsg m)
        {
            if (conn != NetworkServer.localConnection || sim == null || !sim.over) return;
            seats.RemoveAll(s => s.conn == null);
            ServerStartGame();
        }
        void SvPose(NetworkConnectionToClient conn, PoseMsg m)
        {
            int pid = PidOf(conn); if (pid < 0 || sim == null) return;
            if (float.IsNaN(m.pos.x) || m.pos.sqrMagnitude > 1e6f) return;
            ppos[pid] = (m.pos, m.yaw); pextra[pid] = m;
        }
        void SvAct(NetworkConnectionToClient conn, ActMsg m)
        {
            int pid = PidOf(conn); if (pid < 0 || sim == null) return;
            if (ppos.TryGetValue(pid, out var q)) { sim.players[pid].pos = q.pos; sim.players[pid].yaw = q.yaw; }   // eylem en güncel konumla
            long seed0 = sim.seed;
            sim.Act(pid, (TTSim.ActT)m.t, m.fid, m.yaw, m.h, m.id, m.k);
            FlushFx();
            if (sim.seed != seed0) { ppos.Clear(); SendSnap(); }   // yeni bölge: konumlar sıfırlandı
        }
        void SvShot(NetworkConnectionToClient conn, ShotFxMsg m)
        {
            int pid = PidOf(conn); if (pid < 0) return;
            m.pid = pid;
            NetworkServer.SendToAll(m, Channels.Unreliable);
        }

        public override void Update()
        {
            base.Update();
            if (!NetworkServer.active || sim == null) return;
            if (!sim.over) sim.Tick(Mathf.Min(Time.deltaTime, 0.05f), ppos);
            FlushFx();
            snapT -= Time.deltaTime;
            if (snapT <= 0) { snapT = 1f / 15f; SendSnap(); }
        }
        void FlushFx()
        {
            var fx = sim.TakeFx();
            if (fx.Count > 0) NetworkServer.SendToAll(new FxMsg { fx = fx.ToArray() });
        }
        static string ItemsStr(SimPlayer p) { var sb = new StringBuilder(); foreach (var kv in p.items) { if (sb.Length > 0) sb.Append(','); sb.Append(kv.Key).Append(':').Append(kv.Value); } return sb.ToString(); }
        void SendSnap()
        {
            var S = sim;
            var msg = new SnapMsg
            {
                seed = S.seed, stage = S.stage, t = S.t,
                phase = (byte)(S.phase == "tele" ? 1 : S.phase == "clear" ? 2 : S.phase == "over" ? 3 : 0),
                teleOn = S.tele.on, teleDone = S.tele.done, teleCharge = S.tele.charge, wave = (byte)S.wave,
                choosing = S.choosing.Select(x => (byte)x).ToArray(),
                players = S.players.Select(p =>
                {
                    pextra.TryGetValue(p.id, out var ex);
                    return new PSnap
                    {
                        id = (byte)p.id, look = (byte)p.look, name = p.name, items = ItemsStr(p),
                        offer = p.offers.Count > 0 ? string.Join(",", p.offers[0]) : "", offerN = (byte)p.offers.Count,
                        gold = p.gold, rr = p.rr, kills = p.kills, hp = (short)Mathf.Round(p.hp), max = (short)p.max,
                        down = p.down, rev = p.rev, pos = p.pos, yaw = p.yaw, pitch = ex.pitch, spd = ex.spd, air = ex.air,
                    };
                }).ToArray(),
                foes = S.foes.Select(f => new FSnap
                {
                    id = f.id, k = (byte)f.k, el = (byte)f.el, pos = new Vector3(f.x, f.y, f.z), ry = f.ry,
                    hp = Mathf.RoundToInt(f.hp), max = Mathf.RoundToInt(f.max), st = (byte)f.Mask, elite = f.elite, burn = f.burn > 0, boss = f.boss,
                }).ToArray(),
                shots = S.shots.Select(s => new SSnap { id = s.id, pos = new Vector3(s.x, s.y, s.z), el = (byte)s.el }).ToArray(),
                pools = S.pools.Select(l => new Vector2(l.x, l.z)).ToArray(),
                chests = S.chests.Select(c => new CSnap { id = (byte)c.id, open = c.open, cost = c.cost }).ToArray(),
            };
            NetworkServer.SendToAll(msg);
        }

        // ================= İSTEMCİ =================
        public override void OnStartClient()
        {
            base.OnStartClient();
            NetworkClient.RegisterHandler<LobbyMsg>(m => OnLobby?.Invoke(m));
            NetworkClient.RegisterHandler<DenyMsg>(m => OnDeny?.Invoke(m.why));
            NetworkClient.RegisterHandler<StartMsg>(m => OnStartGame?.Invoke(m));
            NetworkClient.RegisterHandler<SnapMsg>(m => OnSnap?.Invoke(m));
            NetworkClient.RegisterHandler<FxMsg>(m => OnFx?.Invoke(m.fx));
            NetworkClient.RegisterHandler<ShotFxMsg>(m => OnShotFx?.Invoke(m));
        }
        public override void OnClientConnect()
        {
            base.OnClientConnect();
            NetworkClient.Send(new HelloMsg { name = myName, look = myLook });
        }
        bool leaving;
        public override void OnClientDisconnect() { base.OnClientDisconnect(); if (!leaving) OnLeft?.Invoke(); leaving = false; }

        public void SendPose(Vector3 pos, float yaw, float pitch, float spd, bool air)
        {
            if (NetworkClient.isConnected) NetworkClient.Send(new PoseMsg { pos = pos, yaw = yaw, pitch = pitch, spd = spd, air = air }, Channels.Unreliable);
        }
        public void SendAct(TTSim.ActT t, int fid = -1, float yaw = 0, float h = 0, int id = -1, string k = null)
        {
            if (NetworkClient.isConnected) NetworkClient.Send(new ActMsg { t = (byte)t, fid = fid, yaw = yaw, h = h, id = id, k = k ?? "" });
        }
        public void SendShot(Vector3 a, Vector3 b, El el)
        {
            if (NetworkClient.isConnected) NetworkClient.Send(new ShotFxMsg { a = a, b = b, el = (byte)el }, Channels.Unreliable);
        }
        public void SendAgain() { if (NetworkClient.isConnected) NetworkClient.Send(new AgainMsg()); }

        public void Leave()
        {
            leaving = NetworkClient.active;
            if (NetworkServer.active && NetworkClient.isConnected) StopHost();
            else if (NetworkClient.active) StopClient();
            else if (NetworkServer.active) StopServer();
        }
    }
}
