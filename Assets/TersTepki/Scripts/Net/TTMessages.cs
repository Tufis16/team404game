// Ağ mesajları (Mirror NetworkMessage). Oyun, web sürümündeki gibi "sunucu otoriteli anlık görüntü" ile çalışır:
// her istemci kendi konumunu ve eylemlerini yollar, sunucu simülasyonu çalıştırır ve herkese durumu yayınlar.
using Mirror;
using UnityEngine;

namespace TersTepki
{
    public struct HelloMsg : NetworkMessage { public string name; public byte look; }
    public struct SeatInfo { public string name; public byte look; }
    public struct LobbyMsg : NetworkMessage { public SeatInfo[] seats; public int you; public string code; }
    public struct DenyMsg : NetworkMessage { public string why; }
    public struct StartMsg : NetworkMessage { public int you; public long seed; }

    // istemci -> sunucu
    public struct PoseMsg : NetworkMessage { public Vector3 pos; public float yaw, pitch, spd; public bool air; }
    public struct ActMsg : NetworkMessage { public byte t; public int fid, id; public float yaw, h; public string k; }
    public struct ShotFxMsg : NetworkMessage { public Vector3 a, b; public byte el; public int pid; }

    // sunucu -> herkes
    public struct PSnap
    {
        public byte id, look, offerN;
        public string name, items, offer;    // items: "kidney:2,rock:1" · offer: "a,b,c" ya da ""
        public int gold, rr, kills;
        public short hp, max;
        public bool down, air;
        public float rev, yaw, pitch, spd;
        public Vector3 pos;
    }
    public struct FSnap { public int id, hp, max; public byte k, el, st; public Vector3 pos; public float ry; public bool elite, burn, boss; }
    public struct SSnap { public int id; public Vector3 pos; public byte el; }
    public struct CSnap { public byte id; public bool open; public int cost; }
    public struct SnapMsg : NetworkMessage
    {
        public long seed;
        public int stage;
        public float t, teleCharge;
        public byte phase;            // 0 play (dalgalar), 1 titan, 2 clear, 3 over
        public byte wave;             // 1..TT.WAVES
        public bool teleOn, teleDone;
        public byte[] choosing;
        public PSnap[] players;
        public FSnap[] foes;
        public SSnap[] shots;
        public Vector2[] pools;
        public CSnap[] chests;
    }
    public struct FxMsg : NetworkMessage { public FxEvent[] fx; }
    public struct AgainMsg : NetworkMessage { }
}
