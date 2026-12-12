// Kaiju ve işçi modellerinin içe aktarma ayarları:
//  · Doku bağlama: FBX'ler dokuları modelcinin bilgisayarındaki yollarla arıyor (C:\Users\...\Downloads\...).
//    Burada her malzeme için model klasöründeki (alt klasörler dahil) doğru doku bulunur:
//    1) aynı dosya adı, 2) malzeme adıyla benzer ad (cabeza=head, cuerpo=body, brazos=manos...), 3) tek doku varsa o.
//  · Mesh okunabilir (Read/Write): kopan uzvun mesh'i modelden kesilir.
//  · Dokular Point filtre (PSX görünümü), yalnız ilk içe aktarmada.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace KaijuEkip.EditorTools
{
    public class KEModelImport : AssetPostprocessor
    {
        public const string VERSION = "ke_tex2";
        public override int GetPostprocessOrder() => 1000;   // URP'nin malzeme hazırlığından sonra

        public static bool Relevant(string p)
        {
            string l = p.Replace('\\', '/').ToLowerInvariant();
            return KECatalogBuilder.IsKaiju(p) || l.Contains("radiation workers");
        }

        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            if (assetPath.Replace('\\', '/').ToLowerInvariant().Contains("/urban/")) { mi.isReadable = true; return; }   // duvarların arka yüzü oyunda mesh'ten üretilir
            if (!Relevant(assetPath)) return;
            mi.isReadable = true;
        }

        void OnPreprocessTexture()
        {
            if (!Relevant(assetPath) || !assetImporter.importSettingsMissing) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
        }

        static readonly Dictionary<string, string[]> SYN = new Dictionary<string, string[]>
        {
            { "cabeza", new[] { "head", "cabeza", "face" } },
            { "cuerpo", new[] { "body", "cuerpo" } },
            { "brazos", new[] { "manos", "arm", "hand", "brazos", "guantelets" } },
            { "piernas", new[] { "piernas", "leg", "shoes" } },
            { "metal", new[] { "arma", "metal", "weapon" } },
            { "body", new[] { "body" } },
            { "mask", new[] { "mask" } },
        };

        void OnPreprocessMaterialDescription(MaterialDescription desc, Material mat, AnimationClip[] clips)
        {
            if (!Relevant(assetPath)) return;
            string dir = Path.GetDirectoryName(assetPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            var files = Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories)
                .Where(f => { var e = Path.GetExtension(f).ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".tga"; })
                .Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToList();
            if (files.Count == 0) return;

            string pick = null;
            // 1) FBX'in istediği dosya adı
            var names = new List<string>(); desc.GetTexturePropertyNames(names);
            foreach (var n in names)
            {
                if (!desc.TryGetProperty(n, out TexturePropertyDescription td)) continue;
                string want = Path.GetFileName((td.relativePath ?? td.path ?? "").Replace('\\', '/')).ToLowerInvariant();
                if (string.IsNullOrEmpty(want)) continue;
                pick = files.FirstOrDefault(f => Path.GetFileName(f).ToLowerInvariant() == want);
                if (pick != null) break;
            }
            // 2) malzeme adına benzeyen doku
            if (pick == null)
            {
                string mn = (desc.materialName ?? mat.name ?? "").ToLowerInvariant();
                foreach (var kv in SYN)
                {
                    if (!mn.Contains(kv.Key)) continue;
                    pick = files.FirstOrDefault(f => kv.Value.Any(w => Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Contains(w))
                                                     && !Path.GetFileNameWithoutExtension(f).Contains("(1)(1)"));
                    if (pick != null) break;
                }
            }
            // 3) tek doku ya da ilk doku (kopya adlı "(1)(1)" olanlardan kaçın)
            if (pick == null) pick = files.FirstOrDefault(f => !Path.GetFileNameWithoutExtension(f).EndsWith(")(1)")) ?? files[0];

            var tex = context.GetReferenceToAssetMainObject(pick) as Texture2D;
            if (!tex) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        }

        /// <summary>Bu ayarlar gelmeden önce içe aktarılmış modelleri bir kez yeniden içe aktar.</summary>
        public static void ReimportOld(IEnumerable<string> paths)
        {
            foreach (var p in paths)
            {
                if (!Relevant(p)) continue;
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (!mi || mi.userData == VERSION) continue;
                mi.userData = VERSION;
                mi.SaveAndReimport();
            }
        }
    }
}
