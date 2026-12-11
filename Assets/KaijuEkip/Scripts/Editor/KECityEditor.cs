// Editör: şehri sahneye kurar (Play'de kodla kurulmaz, sahnede hazır görünür).
//  · Menü "Kaiju Ekibi > Şehri Sahneye Kur": yeni tohumla baştan kurar (eskisini siler).
//  · KaijuEkip sahnesi açıldığında şehir yoksa kendiliğinden kurulur; sahneyi kaydetmeyi unutma (Ctrl+S).
// Modeller prefab bağlantılı kopya olarak gelir; oluşan malzemeler Assets/KaijuEkip/Generated altına kaydedilir.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KaijuEkip.EditorTools
{
    [InitializeOnLoad]
    public static class KECityEditor
    {
        const string ScenePath = "Assets/KaijuEkip/KaijuEkip.unity";
        const string GenDir = "Assets/KaijuEkip/Generated";
        const string MatDir = GenDir + "/Materials";

        static KECityEditor()
        {
            EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += () => AutoBuild(s);
            EditorApplication.delayCall += () => AutoBuild(SceneManager.GetActiveScene());
        }

        static void AutoBuild(Scene s)
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!s.IsValid() || s.path != ScenePath) return;
            foreach (var go in s.GetRootGameObjects()) if (go.GetComponentInChildren<KECityScene>(true)) return;
            Debug.Log("[Kaiju Ekibi] Sahnede şehir yok, kuruluyor... Bittikten sonra sahneyi kaydet (Ctrl+S).");
            BuildInto(s, Random.Range(1, int.MaxValue));
        }

        [MenuItem("Kaiju Ekibi/Şehri Sahneye Kur (yeni şehir)", priority = 2)]
        static void Menu()
        {
            var s = SceneManager.GetActiveScene();
            bool has = Object.FindFirstObjectByType<KECityScene>();
            if (has && !EditorUtility.DisplayDialog("Kaiju Ekibi", "Sahnedeki şehir silinip yeni tohumla baştan kurulacak. Elle yaptığın değişiklikler gider.", "Kur", "Vazgeç")) return;
            BuildInto(s, Random.Range(1, int.MaxValue));
        }

        public static void BuildInto(Scene scene, long seed)
        {
            if (!AssetDatabase.LoadAssetAtPath<KECatalog>("Assets/KaijuEkip/Resources/KECatalog.asset")) KECatalogBuilder.Build(false);
            KEAssets.ResetCache();
            KECityBuilder.ClearCache();
            foreach (var old in Object.FindObjectsByType<KECityScene>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(old.gameObject);

            KEAssets.InstantiateHook = (pf, parent) =>
            {
                var g = PrefabUtility.InstantiatePrefab(pf, parent) as GameObject;
                return g ? g : Object.Instantiate(pf, parent, false);
            };
            KEAssets.PersistHook = SaveMat;
            try
            {
                EditorUtility.DisplayProgressBar("Kaiju Ekibi", "Şehir kuruluyor...", 0.5f);
                var root = new GameObject("Şehir");
                SceneManager.MoveGameObjectToScene(root, scene);
                var city = KECity.Make(seed, KEAssets.Kit);
                KECityBuilder.Build(city, seed, root.transform);
                Debug.Log($"[Kaiju Ekibi] Şehir sahneye kuruldu: {city.b.Count} bina, {city.s.Count} parça (tohum {seed}).");
            }
            finally
            {
                KEAssets.InstantiateHook = null; KEAssets.PersistHook = null;
                KEAssets.ResetCache(); KECityBuilder.ClearCache();
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static Material SaveMat(Material m, string key)
        {
            if (!AssetDatabase.IsValidFolder(GenDir)) AssetDatabase.CreateFolder("Assets/KaijuEkip", "Generated");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(GenDir, "Materials");
            foreach (char c in Path.GetInvalidFileNameChars()) key = key.Replace(c, '_');
            string p = MatDir + "/" + key + ".mat";
            var ex = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (ex) { EditorUtility.CopySerialized(m, ex); return ex; }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }
    }
}
