// Ters Tepki — veriler: elementler, tepkimeler, eşyalar (artı + yan etki), düşmanlar.
// Web sürümündeki data.js'in birebir karşılığı.
using System.Collections.Generic;
using UnityEngine;

namespace TersTepki
{
    public enum El : byte { None = 0, Fire = 1, Water = 2, Earth = 3, Shock = 4 }

    public static class Elements
    {
        // Çember: Su > Ateş > Toprak > Elektrik > Su (soldaki sağdakini 2 kat vurur, tersi yarım)
        public static readonly El[] All = { El.Fire, El.Water, El.Earth, El.Shock };
        public static string Name(El e) => e switch { El.Fire => "Ateş", El.Water => "Su", El.Earth => "Toprak", El.Shock => "Elektrik", _ => "Nötr" };
        public static string Key(El e) => e switch { El.Fire => "fire", El.Water => "water", El.Earth => "earth", El.Shock => "shock", _ => "none" };
        public static string StatusName(El e) => e switch { El.Fire => "Yanık", El.Water => "Islak", El.Earth => "Ağır", El.Shock => "Yüklü", _ => "" };
        public static Color Col(El e) => e switch
        {
            El.Fire => new Color32(0xff, 0x6a, 0x2a, 255),
            El.Water => new Color32(0x3a, 0xb0, 0xff, 255),
            El.Earth => new Color32(0xb0, 0x80, 0x40, 255),
            El.Shock => new Color32(0xff, 0xe0, 0x40, 255),
            _ => new Color32(0xd8, 0xd8, 0xe0, 255),
        };
        public static string Hex(El e) => "#" + ColorUtility.ToHtmlStringRGB(Col(e));
        public static El Beats(El e) => e switch { El.Fire => El.Earth, El.Water => El.Fire, El.Earth => El.Shock, El.Shock => El.Water, _ => El.None };
        // e'yi kim yener
        public static El BeatenBy(El e) { foreach (var k in All) if (Beats(k) == e) return k; return El.None; }
        public static float Mult(El atk, El def)
        {
            if (atk == El.None || def == El.None) return 1f;
            if (Beats(atk) == def) return 2f;
            if (Beats(def) == atk) return 0.5f;
            return 1f;
        }
        // düşman durum bitleri: yanık / ıslak / ağır / yüklü (elementten) + kör / yavaş
        public const int ST_BURN = 1, ST_WET = 2, ST_MUD = 4, ST_CHARGE = 8, ST_BLIND = 16, ST_SLOW = 32;
        public static int StatusBit(El e) => e switch { El.Fire => ST_BURN, El.Water => ST_WET, El.Earth => ST_MUD, El.Shock => ST_CHARGE, _ => 0 };
    }

    // tepkimeler: farklı iki element aynı düşmanda buluşunca
    public enum React : byte { None, Sok, Buhar, Camur, Patlama, Lav, Miknatis }
    public static class Reactions
    {
        public static React Of(El a, El b)
        {
            bool has(El x) => a == x || b == x;
            if (has(El.Water) && has(El.Shock)) return React.Sok;
            if (has(El.Fire) && has(El.Water)) return React.Buhar;
            if (has(El.Earth) && has(El.Water)) return React.Camur;
            if (has(El.Fire) && has(El.Shock)) return React.Patlama;
            if (has(El.Earth) && has(El.Fire)) return React.Lav;
            if (has(El.Earth) && has(El.Shock)) return React.Miknatis;
            return React.None;
        }
        public static string Name(React r) => r switch { React.Sok => "ŞOK", React.Buhar => "BUHAR", React.Camur => "ÇAMUR", React.Patlama => "PATLAMA", React.Lav => "LAV", React.Miknatis => "MIKNATIS", _ => "" };
        public static string Desc(React r) => r switch
        {
            React.Sok => "Etraftaki düşmanlara zincirleme elektrik",
            React.Buhar => "Büyük hasar ve düşman 2 sn kör",
            React.Camur => "Düşmanlar 4 sn çok yavaş",
            React.Patlama => "Alan hasarı",
            React.Lav => "Yerde yakan lav birikintisi",
            React.Miknatis => "Düşmanları bir noktaya çeker",
            _ => "",
        };
        public static Color Col(React r) => r switch
        {
            React.Sok => new Color32(0xa0, 0xe8, 0xff, 255), React.Buhar => new Color32(0xe8, 0xf0, 0xff, 255), React.Camur => new Color32(0x8a, 0x6a, 0x40, 255),
            React.Patlama => new Color32(0xff, 0xb0, 0x40, 255), React.Lav => new Color32(0xff, 0x4a, 0x10, 255), React.Miknatis => new Color32(0xd0, 0xc0, 0x60, 255), _ => Color.white,
        };
    }

    // eşyalar: up artı, down yan etki (yığıldıkça ikisi de büyür)
    public class ItemDef { public string key, name, icon, up, down; public El el; }
    public static class Items
    {
        public static readonly ItemDef[] All =
        {
            new ItemDef { key = "kidney", name = "Ateş Böbreği", el = El.Fire, icon = "BÖB", up = "Vuruşların yakar (yığın başına +4 yanma/sn).", down = "Can yenilenmen yarıya iner." },
            new ItemDef { key = "ember", name = "Kor Kalp", el = El.Fire, icon = "KOR", up = "Öldürdüğün düşman patlar (alan hasarı).", down = "Patlamaya yakınsan sen de yanarsın." },
            new ItemDef { key = "rain", name = "Yağmur Bezesi", el = El.Water, icon = "YAĞ", up = "Vuruşlar ıslatır; her 6 vuruşta +4 can.", down = "Hareket hızın %8 azalır." },
            new ItemDef { key = "wave", name = "Dalga Pulu", el = El.Water, icon = "DAL", up = "Islak düşmanlara +%40 hasar.", down = "Zıplaman %20 alçalır." },
            new ItemDef { key = "rock", name = "Kaya Derisi", el = El.Earth, icon = "KAY", up = "+35 maks can, %12 hasar azaltma.", down = "Hareket hızın %12 azalır, atılma daha geç dolar." },
            new ItemDef { key = "quake", name = "Deprem Taşı", el = El.Earth, icon = "DEP", up = "Yüksekten inince şok dalgası (hasar + Ağır).", down = "İnince yarım saniye sersemlersin." },
            new ItemDef { key = "coil", name = "Kıvılcım Bobini", el = El.Shock, icon = "BOB", up = "Vuruşlar yakındaki 2 düşmana sıçrar.", down = "Sıçrama bazen ortağını da çarpar." },
            new ItemDef { key = "boots", name = "Şimşek Ayakkabı", el = El.Shock, icon = "AYK", up = "+%25 hız, atılma daha uzun.", down = "Durursan statik birikir, kendini çarparsın." },
            new ItemDef { key = "glass", name = "Cam Kemik", el = El.None, icon = "CAM", up = "+%40 hasar.", down = "−%25 maks can." },
            new ItemDef { key = "magnet", name = "Mıknatıs Kalp", el = El.None, icon = "MIK", up = "Altınlar sana uçar, +%20 ateş hızı.", down = "Düşman mermileri de sana kayar." },
            new ItemDef { key = "bond", name = "Kan Bağı", el = El.None, icon = "KAN", up = "Ortağına yakınken ikiniz de +%25 hasar.", down = "Uzaklaşınca ikiniz de yavaşça can kaybedersiniz." },
            new ItemDef { key = "martyr", name = "Fedakâr Serum", el = El.None, icon = "SER", up = "Verdiğin hasarın %8'i ortağına can olur.", down = "Ortağın hasar alınca %20'sini sen de alırsın." },
        };
        static Dictionary<string, ItemDef> map;
        public static ItemDef Get(string k)
        {
            if (map == null) { map = new Dictionary<string, ItemDef>(); foreach (var i in All) map[i.key] = i; }
            return k != null && map.TryGetValue(k, out var d) ? d : null;
        }
    }

    public enum FoeKind : byte { Imp, Blob, Golem, Wisp, Titan }
    public enum AtkKind { Melee, Ranged, Boss }
    public class FoeDef { public string key, name; public El el; public bool rotate, fly; public float hp, spd, dmg, rng, cost, r, h, shot, size; public int gold; public AtkKind kind; }
    public static class Foes
    {
        public static readonly FoeDef[] All =
        {
            new FoeDef { key = "imp", name = "Kor Cini", el = El.Fire, hp = 60, spd = 5.2f, dmg = 9, rng = 1.6f, kind = AtkKind.Melee, cost = 1, gold = 6, r = 0.45f, h = 1.1f, size = 1.5f },
            new FoeDef { key = "blob", name = "Su Pelteği", el = El.Water, hp = 85, spd = 2.6f, dmg = 10, rng = 16, kind = AtkKind.Ranged, cost = 1.3f, gold = 7, r = 0.6f, h = 1.0f, shot = 14, size = 1.5f },
            new FoeDef { key = "golem", name = "Toprak Devi", el = El.Earth, hp = 260, spd = 1.9f, dmg = 22, rng = 2.4f, kind = AtkKind.Melee, cost = 3, gold = 16, r = 0.95f, h = 2.6f, size = 3.2f },
            new FoeDef { key = "wisp", name = "Kıvılcım Ruhu", el = El.Shock, hp = 50, spd = 3.6f, dmg = 8, rng = 18, kind = AtkKind.Ranged, cost = 1.2f, gold = 7, r = 0.4f, h = 1.0f, fly = true, shot = 22, size = 1.3f },
            new FoeDef { key = "titan", name = "Element Titanı", el = El.None, rotate = true, hp = 1600, spd = 1.6f, dmg = 26, rng = 26, kind = AtkKind.Boss, cost = 0, gold = 120, r = 1.6f, h = 4.2f, shot = 16, size = 6.2f },
        };
        public static FoeDef Get(FoeKind k) => All[(int)k];
    }

    // sağ tık yeteneği baskın elemente göre
    public static class Alt
    {
        public static string Name(El e) => e switch { El.Fire => "Alev Püskürt", El.Water => "Dalga", El.Earth => "Yer Sarsıntısı", El.Shock => "Zincir Yıldırım", _ => "Ağır Atış" };
        public static string Desc(El e) => e switch { El.Fire => "Öndeki koniye ateş ve yanık.", El.Water => "Önündekileri iter ve ıslatır.", El.Earth => "Etrafına hasar ve Ağır.", El.Shock => "Öndeki 4 düşmana sıçrayan yıldırım.", _ => "Tek hedefe 3 kat hasar." };
    }

    public static class TT
    {
        public const float P_HP = 110, P_SPD = 7.2f, P_JUMP = 8.4f, P_DMG = 14, P_RATE = 3.8f, P_DASHCD = 3.2f, P_ALTCD = 4.5f, P_REGEN = 1.2f;
        public const float RATE_PER_ITEM = 0.07f;   // alınan her eşya ateş hızını %7 artırır (9 eşyada ~6.2 atış/sn)
        public static int ChestCost(int stage) => Mathf.RoundToInt(25 * (1 + (stage - 1) * 0.6f));
        public const float WAVE_TIME = 30f;   // bir dalganın süresi (sn)
        public const int WAVES = 5;           // bu kadar dalga bitince Element Titanı gelir
        public const float ARENA = 42f;       // yarıçap
        public static readonly Color[] PCOL = { new Color32(0x5a, 0xc8, 0xff, 255), new Color32(0xff, 0xa8, 0x4a, 255), new Color32(0x9a, 0xff, 0x6a, 255), new Color32(0xff, 0x6a, 0xd0, 255) };
        public static readonly string[] LOOKS = { "KAŞİF", "SİMYACI", "MADENCİ", "TEKNİSYEN" };
    }
}
