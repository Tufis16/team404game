// Editör yardımcıları:
//  · Menü "Ters Tepki/Sahneyi Kur": oyun sahnesini (Assets/TersTepki/TersTepki.unity) baştan kurar ve Build ayarlarına ekler.
//  · Pixel art dokular (Resources/TTSprites) bulanıklaşmasın diye nokta filtresi, sıkıştırmasız, gerçek boyut.
//  · Derleme sonrası steam_appid.txt'yi oyunun yanına kopyalar (App ID 480 ile test için).
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TersTepki.EditorTools
{
    public static class TTSetup
    {
        const string ScenePath = "Assets/TersTepki/TersTepki.unity";

        static Type FindType(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => { try { return a.GetTypes(); } catch { return new Type[0]; } })
                .SelectMany(t => t).FirstOrDefault(t => t.Name == name && typeof(Component).IsAssignableFrom(t));

        [MenuItem("Ters Tepki/Sahneyi Kur", priority = 1)]
        public static void BuildScene()
        {
            var kcpT = FindType("KcpTransport");
            var fizzyT = FindType("FizzySteamworks");
            if (kcpT == null) { EditorUtility.DisplayDialog("Ters Tepki", "Mirror bulunamadı. Önce Mirror'ı projeye ekle (README'deki 1. adım).", "Tamam"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // ışık ve sis
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            if (sun) { sun.transform.rotation = Quaternion.Euler(50, -30, 0); sun.intensity = 1.25f; sun.color = new Color(1f, 0.96f, 0.88f); sun.shadows = LightShadows.Soft; }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 40; RenderSettings.fogEndDistance = 120;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.9f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.78f, 0.9f); RenderSettings.ambientEquatorColor = new Color(0.55f, 0.6f, 0.55f); RenderSettings.ambientGroundColor = new Color(0.3f, 0.32f, 0.25f);
            var cam = Camera.main; if (cam) { cam.nearClipPlane = 0.05f; cam.farClipPlane = 400; cam.fieldOfView = 72; }

            // ağ
            var netGo = new GameObject("Ağ (NetworkManager)");
            var kcp = (Mirror.Transport)netGo.AddComponent(kcpT);
            if (fizzyT != null) netGo.AddComponent(fizzyT);
            else Debug.LogWarning("Ters Tepki: FizzySteamworks bulunamadı, sadece KCP (yerel/IP) ile çalışır. Steam için README'deki adımları izle.");
            var net = netGo.AddComponent<TTNet>();
            net.transport = kcp;
            netGo.AddComponent<TTSteam>();

            // oyun + arayüz + ses
            var game = new GameObject("Oyun");
            game.AddComponent<AudioSource>();
            game.AddComponent<TTSfx>();
            game.AddComponent<TTGame>();
            game.AddComponent<TTUI>();

            // dünya: sahneye kalıcı olarak kurulur, elle düzenlenebilir
            BuildWorldInScene(MenuSeed);

            Directory.CreateDirectory("Assets/TersTepki");
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            PlayerSettings.productName = "Ters Tepki";
            PlayerSettings.runInBackground = true;
            EnsureAppId();
            EditorUtility.DisplayDialog("Ters Tepki", "Sahne kuruldu: " + ScenePath + "\nPlay'e basıp ODA KUR ile dene.\n\nSteam ile denemek için Steam açık olmalı.", "Tamam");
        }

        // ---------- Dünya ----------
        const long MenuSeed = 12345;
        const string WorldDir = "Assets/TersTepki/World";

        [MenuItem("Ters Tepki/Dünyayı Sahneye Kur", priority = 2)]
        public static void BuildWorldMenu()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog("Ters Tepki", "Önce Play'den çık.", "Tamam"); return; }
            var old = UnityEngine.Object.FindFirstObjectByType<TTLevel>();
            if (old && !EditorUtility.DisplayDialog("Ters Tepki",
                    "Sahnede zaten bir Dünya var. Silinip baştan kurulsun mu?\nElle yaptığın değişiklikler kaybolur (Ctrl+Z ile geri alınabilir).",
                    "Yeniden kur", "Vazgeç")) return;
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            var root = BuildWorldInScene(MenuSeed);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        /// <summary>Tohumdan dünyayı aktif sahneye kurar: zemin, kayalar, sütunlar, dağlar, çimen, sandık ve ışınlayıcı yerleri.</summary>
        public static GameObject BuildWorldInScene(long seed)
        {
            if (!AssetDatabase.IsValidFolder(WorldDir)) AssetDatabase.CreateFolder("Assets/TersTepki", "World");
            var mats = new TTWorldGen.Mats
            {
                ground = MatAsset("Zemin", TTWorldGen.GroundCol),
                rock = MatAsset("Kaya", TTWorldGen.RockCol),
                rock2 = MatAsset("Kaya2", TTWorldGen.Rock2Col),
                pillar = MatAsset("Sutun", TTWorldGen.PillarCol),
                grass = MatAsset("Cimen", TTWorldGen.GrassCol),
            };
            var L = TTSim.MakeProcLayout(seed);
            var root = new GameObject("Dünya");
            root.AddComponent<TTLevel>();
            var meshes = new System.Collections.Generic.List<Mesh>();
            TTWorldGen.BuildDecor(root.transform, seed, L, mats, meshes.Add);

            var gChests = new GameObject("Sandık Yerleri").transform; gChests.SetParent(root.transform, false);
            var rnd = TTSim.Rng(seed + 199);
            for (int i = 0; i < L.chests.Count; i++)
            {
                var s = new GameObject("Sandık Yeri " + (i + 1)); s.transform.SetParent(gChests, false);
                s.transform.position = new Vector3(L.chests[i].x, 0, L.chests[i].y);
                s.transform.rotation = Quaternion.Euler(0, (float)rnd() * 360, 0);
                s.AddComponent<TTChestSpot>();
            }
            var tele = new GameObject("Işınlayıcı Yeri"); tele.transform.SetParent(root.transform, false);
            tele.transform.position = new Vector3(L.tele.x, 0, L.tele.y);
            tele.AddComponent<TTTeleSpot>();

            // kaya mesh'leri sahneye gömülmesin: tek bir asset dosyasında dursun
            string meshPath = WorldDir + "/KayaMeshleri_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".asset";
            for (int i = 0; i < meshes.Count; i++)
            {
                meshes[i].name = "Kaya " + i;
                if (i == 0) AssetDatabase.CreateAsset(meshes[i], meshPath); else AssetDatabase.AddObjectToAsset(meshes[i], meshPath);
            }
            AssetDatabase.SaveAssets();
            Undo.RegisterCreatedObjectUndo(root, "Dünyayı Sahneye Kur");
            return root;
        }

        // malzeme zaten varsa olduğu gibi kullan (kullanıcı rengini değiştirmiş olabilir)
        static Material MatAsset(string name, Color c)
        {
            string p = WorldDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m) return m;
            m = TTWorldGen.Lit(c); AssetDatabase.CreateAsset(m, p);
            return m;
        }

        [MenuItem("Ters Tepki/Sprite Ayarlarını Yenile", priority = 20)]
        public static void ReimportSprites() { AssetDatabase.ImportAsset("Assets/TersTepki/Resources/TTSprites", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); }

        public static void EnsureAppId()
        {
            var p = Path.Combine(Directory.GetCurrentDirectory(), "steam_appid.txt");
            if (!File.Exists(p)) File.WriteAllText(p, TTSteam.APP_ID.ToString());
        }
    }

    // pixel art: nokta filtresi, sıkıştırmasız, boyutu olduğu gibi
    public class TTSpriteImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("TersTepki/Resources/TTSprites/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
        }
    }

    // derleme sonrası: steam_appid.txt oyunun exe'sinin yanına
    public class TTPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPostprocessBuild(BuildReport report)
        {
            var dir = Path.GetDirectoryName(report.summary.outputPath);
            try { File.WriteAllText(Path.Combine(dir, "steam_appid.txt"), TTSteam.APP_ID.ToString()); } catch (Exception e) { Debug.LogWarning(e.Message); }
        }
    }
}
