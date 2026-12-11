// Editör: menü "Kaiju Ekibi > Sahneyi Kur" — Assets/KaijuEkip/KaijuEkip.unity sahnesini baştan kurar.
// Eski Ters Tepki sahnesine dokunmaz; yeni sahneyi Build listesinin başına ekler.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KaijuEkip.EditorTools
{
    public static class KESetup
    {
        const string Dir = "Assets/KaijuEkip";
        const string ScenePath = Dir + "/KaijuEkip.unity";
        const string MatDir = Dir + "/Materials";

        static Type FindType(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => { try { return a.GetTypes(); } catch { return new Type[0]; } })
                .SelectMany(t => t).FirstOrDefault(t => t.Name == name && typeof(Component).IsAssignableFrom(t));

        [MenuItem("Kaiju Ekibi/Sahneyi Kur", priority = 1)]
        public static void BuildScene()
        {
            var kcpT = FindType("KcpTransport");
            var fizzyT = FindType("FizzySteamworks");
            if (kcpT == null) { EditorUtility.DisplayDialog("Kaiju Ekibi", "Mirror bulunamadı (KcpTransport yok).", "Tamam"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // alacakaranlık + sis (Lethal Company havası)
            var sun = UnityEngine.Object.FindFirstObjectByType<Light>();
            if (sun) { sun.transform.rotation = Quaternion.Euler(22, 55, 0); sun.intensity = 0.55f; sun.color = new Color(0.85f, 0.72f, 0.65f); sun.shadows = LightShadows.Hard; }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 18; RenderSettings.fogEndDistance = 185;
            RenderSettings.fogColor = new Color(0.13f, 0.135f, 0.15f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.33f, 0.38f); RenderSettings.ambientEquatorColor = new Color(0.22f, 0.21f, 0.22f); RenderSettings.ambientGroundColor = new Color(0.1f, 0.1f, 0.1f);
            RenderSettings.skybox = null;
            var cam = Camera.main;
            if (cam) { cam.nearClipPlane = 0.05f; cam.farClipPlane = 420; cam.fieldOfView = 72; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }

            // ağ
            var netGo = new GameObject("Ağ (NetworkManager)");
            var kcp = (Mirror.Transport)netGo.AddComponent(kcpT);
            if (fizzyT != null) netGo.AddComponent(fizzyT);
            else Debug.LogWarning("Kaiju Ekibi: FizzySteamworks bulunamadı, sadece KCP (yerel/IP) ile çalışır.");
            var net = netGo.AddComponent<KENet>();
            net.transport = kcp;
            netGo.AddComponent<KESteam>();

            // oyun
            var game = new GameObject("Oyun");
            game.AddComponent<AudioSource>();
            game.AddComponent<KESfx>();
            var art = game.AddComponent<KEArt>();
            art.lit = MatAsset("KE_Lit", "Universal Render Pipeline/Lit", Color.white);
            art.unlit = MatAsset("KE_Unlit", "Universal Render Pipeline/Unlit", Color.white);
            art.psxScreen = MatAsset("KE_PSXEkran", "KaijuEkip/PSXScreen", Color.white);
            game.AddComponent<KEGame>();
            game.AddComponent<KEUI>();

            KECityEditor.BuildInto(scene, UnityEngine.Random.Range(1, int.MaxValue));
            EditorSceneManager.SaveScene(scene, ScenePath);
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            PlayerSettings.runInBackground = true;
            EnsureAppId();
            Selection.activeGameObject = game;
            EditorUtility.DisplayDialog("Kaiju Ekibi", "Sahne kuruldu: " + ScenePath +
                "\n\nPlay → ODA KUR ile tek başına dene.\nİki kişi: ikinci kopya (ParrelSync / build) → IP'ye localhost yazıp KATIL." +
                "\n\nŞehir sahneye kuruldu ('Şehir' nesnesi). Yeniden kurmak için: Kaiju Ekibi > Şehri Sahneye Kur.", "Tamam");
        }

        static Material MatAsset(string name, string shader, Color c)
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m) return m;
            var sh = Shader.Find(shader);
            if (!sh) { Debug.LogWarning("Kaiju Ekibi: shader bulunamadı: " + shader); return null; }
            m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        public static void EnsureAppId()
        {
            var p = Path.Combine(Directory.GetCurrentDirectory(), "steam_appid.txt");
            if (!File.Exists(p)) File.WriteAllText(p, KESteam.APP_ID.ToString());
        }
    }

    public class KEPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1;
        public void OnPostprocessBuild(BuildReport report)
        {
            var dir = Path.GetDirectoryName(report.summary.outputPath);
            try { File.WriteAllText(Path.Combine(dir, "steam_appid.txt"), KESteam.APP_ID.ToString()); } catch (Exception e) { Debug.LogWarning(e.Message); }
        }
    }
}
