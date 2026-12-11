// Kaiju Ekibi — sabitler, silahlar, yükseltmeler, kaiju türleri ve şehir yapıları.
// Saf veri: hem sunucu simülasyonu (KESim) hem de istemci görüntüsü (KEGame) buradan okur.
using UnityEngine;

namespace KaijuEkip
{
    public enum Wpn : byte { Lazer, Roket, Testere, Matkap, Gravity, Firca, Tamir }
    public enum Upg : byte { Lazer, Roket, Testere, Matkap, Gravity, Firca, Tamir, Kamyon, Zirh }
    public enum SKind : byte { Duvar, Lamba, Trafik, Cop, Konteyner, Durak, Bariyer, Araba }

    public static class KE
    {
        public const int MAX_PLAYERS = 4;

        // --- şehir ---
        public const int GRID = 5;            // 5x5 blok, ortadaki blok meydan (kamyon + doğuş)
        public const float BLOCK = 32f;       // blok kenarı (m)
        public const float ROAD = 12f;        // yol genişliği (m)
        public static float CELL => BLOCK + ROAD;
        public static float HALF => GRID * CELL * 0.5f;            // şehrin yarı genişliği
        public static float BOUND => HALF + 18f;                   // oyuncu sınırı

        // --- oyuncu ---
        public const float P_HP = 100f;
        public const float P_SPEED = 6.5f, P_SPRINT = 10f, P_JUMP = 6f, P_EYE = 1.6f;
        public const float REVIVE_TIME = 3f, REVIVE_DIST = 3f;

        // --- akış ---
        public const float FIRST_PREP = 25f;  // ilk kaijudan önce hazırlık
        public const float PREP = 40f;        // kaiju ölünce: temizlik + onarım + alışveriş
        public const float LOSE_CITY = 0.30f; // şehir bütünlüğü bunun altına inerse oyun biter

        // --- silahlar ---
        public const int WCOUNT = 7;
        public static readonly string[] WNAME = { "LAZER", "ROKETATAR", "TESTERE", "MATKAP", "GRAVİTY GUN", "FIRÇA", "TAMİR ALETİ" };
        public static readonly string[] WHINT =
        {
            "Sürekli ışın. Kaijuya orta hasar.",
            "Alan hasarı. Dikkat: şehre de zarar verir!",
            "Yakın mesafe kesici. Uzuvları hızlı keser, parçaları ikiye böler.",
            "Parça delici. Parçaları çok hızlı ufalar (3 küçük parçaya), kaijuya az işler.",
            "SOL TIK tut/bırak · SAĞ TIK fırlat. Parçaları kamyonun arkasına at.",
            "Kaiju kanını SOL TIK basılı tutarak temizle. Kan şehri çürütür, seni yavaşlatır.",
            "Hasarlı bina ve objeleri SOL TIK basılı tutarak onar.",
        };
        public static readonly Color[] WCOL =
        {
            new Color(1f, 0.25f, 0.2f), new Color(0.95f, 0.6f, 0.15f), new Color(0.8f, 0.8f, 0.85f), new Color(0.95f, 0.85f, 0.3f),
            new Color(0.35f, 0.85f, 1f), new Color(0.55f, 0.35f, 0.9f), new Color(0.4f, 1f, 0.45f),
        };
        public const float HIT_TICK = 0.1f;   // lazer/testere/tamir istemciden bu aralıkla gelir
        public const float LAZER_RANGE = 80f, SAW_RANGE = 4f, DRILL_RANGE = 3.5f, BRUSH_RANGE = 5f, FIX_RANGE = 7f, GRAB_RANGE = 14f;

        public static float LazerDps(int l) => 45f * (1 + 0.3f * l);
        public static float SawDps(int l) => 130f * (1 + 0.3f * l);
        public static float DrillKaijuDps(int l) => 35f * (1 + 0.3f * l);
        public static float DrillPartDps(int l) => 260f * (1 + 0.35f * l);
        public static float SawPartDps(int l) => 110f * (1 + 0.3f * l);
        public static float BrushRate(int l) => 1.4f * (1 + 0.35f * l);         // saniyede silinen kan (birim)
        public static float RocketDmg(int l) => 260f * (1 + 0.3f * l);
        public static float RocketCd(int l) => 1.3f / (1 + 0.12f * l);
        public const float ROCKET_R = 7f, ROCKET_SPEED = 45f;
        public static float FixRate(int l) => 0.22f * (1 + 0.35f * l);           // saniyede max canın oranı
        public static int GravTier(int l) => 1 + Mathf.Min(2, l / 2);             // taşınabilen en büyük parça
        public static float SellMul(int l) => 1f + 0.25f * l;
        public static float PlayerMax(int l) => P_HP + 20f * l;

        // --- yükseltmeler (takım ortak; para da ortak) ---
        public const int UCOUNT = 9;
        public static readonly string[] UNAME = { "LAZER GÜCÜ", "ROKET GÜCÜ", "TESTERE DİŞİ", "MATKAP UCU", "GRAVİTY KAPASİTESİ", "FIRÇA KILI", "TAMİR HIZI", "KAMYON ALICISI", "EKİP ZIRHI" };
        public static readonly string[] UDESC =
        {
            "Lazer hasarı +%30", "Roket hasarı +%30, daha hızlı dolum", "Testere hasarı +%30", "Matkap delme hızı +%35",
            "Daha büyük parçaları taşı (2 seviyede bir boyut)", "Kan temizleme hızı +%35", "Onarım hızı +%35",
            "Parça satış fiyatı +%25", "Ekibin canı +20",
        };
        public static readonly int[] UBASE = { 120, 150, 120, 110, 200, 80, 90, 180, 140 };
        public const int UMAX = 10;
        public static int UpgCost(Upg u, int lvl) => Mathf.RoundToInt(UBASE[(int)u] * Mathf.Pow(1.6f, lvl) / 5f) * 5;

        // --- parçalar ---
        public static int PartValue(int tier, int wave) => Mathf.RoundToInt((tier == 1 ? 20 : tier == 2 ? 70 : 220) * (1 + 0.15f * (wave - 1)));
        public static float PartCutHp(int tier, int wave) => tier * 70f * (1 + 0.1f * (wave - 1));
        public const float PART_ROT_DPS = 2.2f;     // yerde duran parça, çevresine tier * bu kadar sn başı hasar
        // --- kan ---
        public const float BLOOD_ROT_DPS = 1.2f;    // kan birikintisi, üstündeki yapılara birim başı sn hasarı
        public const float BLOOD_SLOW = 0.55f;      // kanın içinde yürüme hızı çarpanı
        public const int BLOOD_PAY = 6;             // temizlenen her kan birimi
        public const float BLOOD_MAX = 12f;         // bir birikintide en çok kan
        public static float BloodRadius(float amt) => 1.2f + Mathf.Sqrt(Mathf.Max(0, amt)) * 1.1f;
        public static readonly string[] TIERNAME = { "", "KÜÇÜK", "ORTA", "DEV" };
        public static readonly Color[] TIERCOL = { Color.white, new Color(1f, 0.9f, 0.4f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.3f, 0.3f) };

        // --- yapılar ---
        public const int SKINDS = 8;
        public static readonly string[] SNAME = { "Duvar", "Sokak Lambası", "Trafik Lambası", "Çöp Tenekesi", "Konteyner", "Otobüs Durağı", "Bariyer", "Araba" };
        public static float StructHp(SKind k) => k switch
        {
            SKind.Duvar => 45f, SKind.Lamba => 30f, SKind.Trafik => 35f, SKind.Cop => 15f, SKind.Konteyner => 60f,
            SKind.Durak => 50f, SKind.Bariyer => 15f, _ => 80f,
        };
        /// <summary>Fırlatılınca kaijuya vuruş gücü ve çarpma etkisi.</summary>
        public static float Mass(SKind k) => k == SKind.Araba ? 3f : k == SKind.Konteyner ? 2.5f : k == SKind.Duvar ? 1.5f : k == SKind.Durak ? 1.5f : 0.7f;
        /// <summary>Modelin ölçüsü tuhafsa (birim hatası) bu yüksekliğe ölçeklenir.</summary>
        public static float ExpectedH(SKind k) => k switch
        {
            SKind.Lamba => 6f, SKind.Trafik => 5.5f, SKind.Cop => 1.1f, SKind.Konteyner => 1.6f, SKind.Durak => 2.6f, SKind.Bariyer => 0.9f, SKind.Araba => 1.5f, _ => 3f,
        };
        public const float WALL = 3f, WALL_T = 0.3f;          // duvar modülü (m) ve fizik kalınlığı
        public const float SNAP_DIST = 3.2f, SNAP_HP = 0.6f;  // gravity ile yerine takma mesafesi ve takılınca can oranı
        public static float RebuildTime(int l) => 3.5f / (1 + 0.35f * l);   // tamir aletiyle eksik parçayı yeniden kurma süresi
        public static float ThrowDmg(SKind k, float speed) => Mass(k) * speed * 4f;

        // oyuncu renkleri
        public static readonly Color[] PCOL = { new Color(1f, 0.75f, 0.2f), new Color(0.35f, 0.75f, 1f), new Color(0.5f, 1f, 0.5f), new Color(1f, 0.45f, 0.75f) };

        public static Vector3 Fwd(float yaw, float pitch)
        {
            float cp = Mathf.Cos(pitch * Mathf.Deg2Rad);
            return new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * cp, Mathf.Sin(pitch * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad) * cp);
        }
        public static string Money(int m) => "$" + m.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
    }

    // ---------------- KAİJU TÜRLERİ ----------------
    // Uzuvlar gövdeye göre yerel konum/boyutla tanımlanır (ölçek 1). Sunucu da aynı veriyle isabet/parça hesaplar.
    public struct LimbDef
    {
        public string name; public Vector3 pos, size; public int tier; public bool leg, arm;
        public LimbDef(string n, Vector3 p, Vector3 s, int t, bool leg = false, bool arm = false) { name = n; pos = p; size = s; tier = t; this.leg = leg; this.arm = arm; }
    }
    public class KaijuDef
    {
        public string name; public Color col, col2;
        public float hp, speed, reach, atkDmg, atkCd, bodyR;
        public Vector3 bodyPos, bodySize;
        public LimbDef[] limbs;
    }

    public static class Kaijus
    {
        public static readonly KaijuDef[] ALL =
        {
            new KaijuDef
            {
                name = "GORGOROS", col = new Color(0.32f, 0.42f, 0.28f), col2 = new Color(0.75f, 0.7f, 0.45f),
                hp = 7000, speed = 2.6f, reach = 9f, atkDmg = 70, atkCd = 3.2f, bodyR = 4.5f,
                bodyPos = new Vector3(0, 11, 0), bodySize = new Vector3(6, 8, 4.5f),
                limbs = new[]
                {
                    new LimbDef("Kafa",       new Vector3(0, 17, 1.5f),  new Vector3(3.5f, 3.5f, 4.5f), 2),
                    new LimbDef("Sol Kol",    new Vector3(-4.2f, 12, 1), new Vector3(1.6f, 6, 1.6f),    2, arm: true),
                    new LimbDef("Sağ Kol",    new Vector3(4.2f, 12, 1),  new Vector3(1.6f, 6, 1.6f),    2, arm: true),
                    new LimbDef("Sol Bacak",  new Vector3(-1.8f, 3.5f, 0), new Vector3(2.4f, 7, 2.6f),  3, leg: true),
                    new LimbDef("Sağ Bacak",  new Vector3(1.8f, 3.5f, 0),  new Vector3(2.4f, 7, 2.6f),  3, leg: true),
                    new LimbDef("Kuyruk",     new Vector3(0, 6, -5.5f),  new Vector3(2, 2, 7),          3),
                    new LimbDef("Sırt Dikeni",new Vector3(0, 15.5f, -2.4f), new Vector3(1, 3, 1),       1),
                },
            },
            new KaijuDef
            {
                name = "KABUKZİLLA", col = new Color(0.55f, 0.22f, 0.16f), col2 = new Color(0.9f, 0.6f, 0.4f),
                hp = 8000, speed = 3.2f, reach = 10f, atkDmg = 60, atkCd = 2.6f, bodyR = 6f,
                bodyPos = new Vector3(0, 6, 0), bodySize = new Vector3(11, 4.5f, 8),
                limbs = new[]
                {
                    new LimbDef("Sol Kıskaç", new Vector3(-5.5f, 6, 6.5f), new Vector3(3, 2.5f, 5), 2, arm: true),
                    new LimbDef("Sağ Kıskaç", new Vector3(5.5f, 6, 6.5f),  new Vector3(3, 2.5f, 5), 2, arm: true),
                    new LimbDef("Bacak 1",    new Vector3(-6.5f, 2.5f, 2.5f),  new Vector3(1.2f, 5, 1.2f), 1, leg: true),
                    new LimbDef("Bacak 2",    new Vector3(-6.5f, 2.5f, -2.5f), new Vector3(1.2f, 5, 1.2f), 1, leg: true),
                    new LimbDef("Bacak 3",    new Vector3(6.5f, 2.5f, 2.5f),   new Vector3(1.2f, 5, 1.2f), 1, leg: true),
                    new LimbDef("Bacak 4",    new Vector3(6.5f, 2.5f, -2.5f),  new Vector3(1.2f, 5, 1.2f), 1, leg: true),
                    new LimbDef("Göz Sapı",   new Vector3(0, 9.5f, 3), new Vector3(1.4f, 3, 1.4f), 1),
                },
            },
            new KaijuDef
            {
                name = "ÇOKKOLLU", col = new Color(0.4f, 0.25f, 0.5f), col2 = new Color(0.85f, 0.55f, 0.8f),
                hp = 6500, speed = 2.2f, reach = 12f, atkDmg = 55, atkCd = 2.2f, bodyR = 5f,
                bodyPos = new Vector3(0, 12, 0), bodySize = new Vector3(8, 9, 8),
                limbs = new[]
                {
                    new LimbDef("Dokunaç 1", new Vector3(-4.5f, 4.5f, 3),  new Vector3(1.8f, 9, 1.8f), 2, leg: true),
                    new LimbDef("Dokunaç 2", new Vector3(4.5f, 4.5f, 3),   new Vector3(1.8f, 9, 1.8f), 2, leg: true),
                    new LimbDef("Dokunaç 3", new Vector3(-4.5f, 4.5f, -3), new Vector3(1.8f, 9, 1.8f), 2, leg: true),
                    new LimbDef("Dokunaç 4", new Vector3(4.5f, 4.5f, -3),  new Vector3(1.8f, 9, 1.8f), 2, leg: true),
                    new LimbDef("Kol Dokunaç Sol", new Vector3(-6, 13, 2), new Vector3(1.4f, 8, 1.4f), 2, arm: true),
                    new LimbDef("Kol Dokunaç Sağ", new Vector3(6, 13, 2),  new Vector3(1.4f, 8, 1.4f), 2, arm: true),
                    new LimbDef("Taç",       new Vector3(0, 18, 0),       new Vector3(5, 3, 5),       3),
                },
            },
        };
        public const float LIMB_HP_FRAC = 0.14f;   // her uzvun canı = kaiju canı * bu
    }
}
