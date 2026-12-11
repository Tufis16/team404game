// Kaiju Ekibi ağ mesajları (Mirror NetworkMessage). Sunucu otoriteli anlık görüntü:
// istemci konum + eylem yollar, oda sahibi simülasyonu (KESim) çalıştırıp durumu herkese yayınlar.
using Mirror;
using UnityEngine;

namespace KaijuEkip
{
    // bağlantı / lobi
    public struct KHelloMsg : NetworkMessage { public string name; }
    public struct KSeat { public string name; }
    public struct KLobbyMsg : NetworkMessage { public KSeat[] seats; public int you; public string code; }
    public struct KDenyMsg : NetworkMessage { public string why; }
    public struct KStartMsg : NetworkMessage { public int you; public long seed; }
    public struct KAgainMsg : NetworkMessage { }

    // istemci -> sunucu
    public struct KPoseMsg : NetworkMessage { public Vector3 pos; public float yaw, pitch; public byte wpn; public bool firing; }
    public enum ActT : byte { Hit, Rocket, Grab, Drop, Throw, Buy, Revive }
    public enum HitK : byte { Limb, Body, Part, Struct, Blood }
    // Grab: kind 0 = kaiju parçası (id = parça id), kind 1 = şehir parçası (id = parça sırası)
    public struct KActMsg : NetworkMessage { public byte t, kind; public int id; public Vector3 v, d; }

    // sunucu -> herkes
    public struct KKaijuSnap { public bool alive; public byte type; public Vector3 pos; public float yaw, scale, atk, walk; public int hp, max, mask; }
    public struct KPlayerSnap { public byte id, wpn; public string name; public Vector3 pos; public float yaw, pitch, rev; public short hp, max; public bool down, firing, gone; }
    public struct KPartSnap { public int id; public byte tier, kt, cut, limb; public sbyte holder; public Vector3 pos, size; public Quaternion rot; }
    /// <summary>Yerinden kopmuş şehir parçası. id = parça sırası. rb = yeniden kurma ilerlemesi (0-255).</summary>
    public struct KLooseSnap { public int id; public Vector3 pos; public Quaternion rot; public sbyte holder; public byte rb; }
    public struct KBloodSnap { public int id; public Vector3 pos; public float amt; }
    public struct KSnapMsg : NetworkMessage
    {
        public byte phase, wave;          // phase: 0 hazırlık, 1 kaiju saldırıyor, 2 bitti
        public float timer, city;         // city: şehir bütünlüğü 0..1
        public int money;
        public byte[] upg;
        public string overWhy;
        public KKaijuSnap kaiju;
        public KPlayerSnap[] players;
        public KPartSnap[] parts;
        public KBloodSnap[] blood;
        public Vector3[] rockets;
        public KLooseSnap[] loose;       // looseAll=false ise yalnızca hareket edenler
        public bool looseAll;
    }
    /// <summary>Parça durumları: 0 = yerinden kopmuş, 1..255 = yerinde + can oranı.</summary>
    public struct KStructMsg : NetworkMessage { public byte[] hp; }

    public enum FxK : byte { Explosion, Stomp, Collapse, Detach, Sell, KaijuDie, Wave, Hurt, Down, Revived, Split, Impact, Msg, Buy, Clean, Rebuilt, ThrowHit }
    public struct FxEv { public byte k; public Vector3 a; public float f; public int i; public string s; }
    public struct KFxMsg : NetworkMessage { public FxEv[] fx; }
}
