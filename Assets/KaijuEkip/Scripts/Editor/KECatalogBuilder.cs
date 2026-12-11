// Asset kataloğunu kendiliğinden doldurur: Assets/KaijuEkip/Resources/KECatalog.asset
// - Unity açılınca katalog yoksa oluşturulur.
// - URBAN, Characters_psx, araba ya da Kaijus klasörlerine model eklenince/silinince yenilenir.
// - Elle: menü "Kaiju Ekibi > Asset Kataloğunu Yenile".
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace KaijuEkip.EditorTools
{
    [InitializeOnLoad]
    public static class KECatalogBuilder
    {
        const string DIR = "Assets/KaijuEkip/Resources";
        const string PATH = DIR + "/KECatalog.asset";
        const string GHOST = DIR + "/KE_Ghost.mat";

        static KECatalogBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!AssetDatabase.LoadAssetAtPath<KECatalog>(PATH)) Build(false);
            };
        }

        [MenuItem("Kaiju Ekibi/Asset Kataloğunu Yenile")]
        public static void BuildMenu() => Build(true);

        static List<string> AllModels()
        {
            return AssetDatabase.FindAssets("t:Model")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && !p.StartsWith("Assets/KaijuEkip/"))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToList();
        }

        // Assets/Kaijus, Assets/kaijus_models, Assets/Kaiju Models ... gibi klasörler
        public static bool IsKaiju(string p)
        {
            string l = p.Replace('\\', '/').ToLowerInvariant();
            return l.StartsWith("assets/kaiju") && !l.StartsWith("assets/kaijuekip");
        }

        static GameObject Load(string p) => AssetDatabase.LoadAssetAtPath<GameObject>(p);
        static string Name(string p) => Path.GetFileNameWithoutExtension(p);
        static string Low(string p) => p.Replace('\\', '/').ToLowerInvariant();

        static GameObject[] Pick(List<string> all, System.Func<string, bool> f) =>
            all.Where(f).Select(Load).Where(g => g).ToArray();

        public static void Build(bool log)
        {
            var all = AllModels();
            var cat = AssetDatabase.LoadAssetAtPath<KECatalog>(PATH);
            bool fresh = !cat;
            if (fresh)
            {
                if (!AssetDatabase.IsValidFolder(DIR)) AssetDatabase.CreateFolder("Assets/KaijuEkip", "Resources");
                cat = ScriptableObject.CreateInstance<KECatalog>();
            }

            // --- Bina duvar takımları ---
            var sets = new List<KECatalog.WallSet>();
            foreach (var st in new[] { "brick", "fancy_brick", "stuco" })
            {
                GameObject F(string suffix) =>
                    all.Where(p => Low(p).Contains("/building parts/") && Name(p) == st + suffix).Select(Load).FirstOrDefault(g => g);
                var ws = new KECatalog.WallSet
                {
                    name = st,
                    wall = F("_wall"),
                    window1 = F("_wall_window_1"),
                    window2 = F("_wall_window_2"),
                    door = F("_wall_door"),
                    oldDoor = F("_wall_old_door"),
                };
                if (ws.wall) sets.Add(ws);
            }
            cat.wallSets = sets.ToArray();

            // --- Sokak eşyaları ---
            cat.streetLights = Pick(all, p => Low(p).Contains("/traffic lights/") && Name(p).StartsWith("street_light"));
            cat.trafficLights = Pick(all, p => Low(p).Contains("/traffic lights/") && (Name(p) == "traffic_light" || Name(p) == "traffic_light_L"));
            cat.trashCans = Pick(all, p =>
                (Low(p).Contains("/litter/trashcan/") || Low(p).Contains("/litter/metal trashcan/"))
                && !Name(p).Contains("lid") && !Name(p).StartsWith("trashpile"));
            cat.dumpsters = Pick(all, p => Low(p).Contains("/litter/dumpsters/")
                && !Regex.IsMatch(Name(p), @"^dumpster_lid_") && !Name(p).StartsWith("dumpster_trashpile"));
            cat.busStops = Pick(all, p => Low(p).Contains("/bus stops/") && Name(p).StartsWith("busstop"));
            cat.barriers = Pick(all, p => Low(p).Contains("/cones & barriers/"));

            // --- Araçlar: yolunda "car" geçen herhangi bir klasör (ör. PSX_Style_Cars_by_GGBot...) ---
            cat.cars = Pick(all, p =>
            {
                string l = Low(p);
                if (l.Contains("/urban/") || l.Contains("/characters_psx") || IsKaiju(p)) return false;
                string dir = Path.GetDirectoryName(l).Replace('\\', '/');
                if (!Regex.IsMatch(dir, @"car")) return false;
                string n = Name(p).ToLowerInvariant();
                return !(n.Contains("wheel") || n.Contains("tire") || n.Contains("tyre") || n.Contains("rim"));
            });

            // --- Uzak siluet binalar ---
            cat.bigBuildings = Pick(all, p => Low(p).Contains("/buildings prebuild/"));

            // --- Oyuncu karakterleri: önce tulumlu (HM) olanlar ---
            var hm = Pick(all, p => Low(p).Contains("/characters_psx") && Name(p).EndsWith("_HM") && !Low(p).Contains("/rig/"));
            if (hm.Length == 0) hm = Pick(all, p => Low(p).Contains("/characters_psx") && Low(p).Contains("/no-rig/") && !Low(p).Contains("killer"));
            cat.avatars = hm;

            // --- Kaiju modelleri (Assets/Kaijus altında) ---
            cat.kaijuModels = Pick(all, p => IsKaiju(p));

            // --- Hayalet (şeffaf yer) malzemesi ---
            var gm = AssetDatabase.LoadAssetAtPath<Material>(GHOST);
            if (!gm)
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (!sh) sh = Shader.Find("Unlit/Transparent");
                if (sh)
                {
                    gm = new Material(sh);
                    KEAssets.MakeTransparent(gm, new Color(0.35f, 0.9f, 1f, 0.3f));
                    AssetDatabase.CreateAsset(gm, GHOST);
                }
            }
            cat.ghost = gm;

            if (fresh) AssetDatabase.CreateAsset(cat, PATH);
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            if (log)
                Debug.Log($"[Kaiju Ekibi] Katalog yenilendi: {cat.wallSets.Length} duvar takımı, {cat.streetLights.Length} lamba, {cat.trafficLights.Length} trafik ışığı, " +
                          $"{cat.trashCans.Length} çöp kutusu, {cat.dumpsters.Length} konteyner, {cat.busStops.Length} durak, {cat.barriers.Length} bariyer, " +
                          $"{cat.cars.Length} araba, {cat.bigBuildings.Length} siluet bina, {cat.avatars.Length} karakter, {cat.kaijuModels.Length} kaiju modeli.");
        }
    }

    // Model klasörleri değişince kataloğu yenile.
    class KECatalogWatcher : AssetPostprocessor
    {
        static bool Relevant(string p)
        {
            if (p.StartsWith("Assets/KaijuEkip/")) return false;
            if (!p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return false;
            string l = p.ToLowerInvariant();
            return l.Contains("/urban/") || l.Contains("characters_psx") || l.Contains("car") || KECatalogBuilder.IsKaiju(p);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(Relevant))
                EditorApplication.delayCall += () => KECatalogBuilder.Build(true);
        }
    }
}
