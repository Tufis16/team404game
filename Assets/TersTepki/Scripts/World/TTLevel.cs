// Seviye: sahnede elle kurulan dünyanın kökü ("Dünya" nesnesi).
// Sahnede bu bileşen varsa oyun dünyayı kodla kurmaz; çarpışmaları altındaki TTBlocker'lardan,
// sandık ve ışınlayıcı yerlerini TTChestSpot / TTTeleSpot'lardan alır.
// Herkeste aynı sahne olduğu için aynı tohumla herkes aynı sandık yerlerini seçer.
using System.Collections.Generic;
using UnityEngine;

namespace TersTepki
{
    [AddComponentMenu("Ters Tepki/Seviye (Dünya)")]
    [DisallowMultipleComponent]
    public class TTLevel : MonoBehaviour
    {
        [Tooltip("Her bölümde açılacak sandık sayısı. Daha fazla Sandık Yeri varsa aralarından rastgele seçilir.")]
        public int chestCount = 9;

        public Layout ToLayout(long seed)
        {
            var L = new Layout();
            var spots = GetComponentsInChildren<TTChestSpot>();
            var teles = GetComponentsInChildren<TTTeleSpot>();
            var R = TTSim.Rng(seed + 7);

            var idx = new List<int>(); for (int i = 0; i < spots.Length; i++) idx.Add(i);
            if (spots.Length > chestCount)
            {
                for (int i = idx.Count - 1; i > 0; i--) { int j = Mathf.Min(i, (int)(R() * (i + 1))); (idx[i], idx[j]) = (idx[j], idx[i]); }
                idx = idx.GetRange(0, Mathf.Max(0, chestCount)); idx.Sort();
            }
            foreach (int i in idx)
            {
                var t = spots[i].transform;
                L.chests.Add(new Vector2(t.position.x, t.position.z));
                L.chestYaw.Add(t.eulerAngles.y);
            }

            if (teles.Length > 0)
            {
                var p = teles[Mathf.Min(teles.Length - 1, (int)(R() * teles.Length))].transform.position;
                L.tele = new Vector2(p.x, p.z);
            }
            else { Debug.LogWarning("Ters Tepki: sahnede Işınlayıcı Yeri yok, varsayılan konum kullanılıyor."); L.tele = new Vector2(30, 0); }
            CollectBlockers(L.blockers);    // sim düşman mermilerini bunlarda durdurur
            return L;
        }

        public void CollectBlockers(List<(float x, float z, float r, float top)> into)
        {
            foreach (var b in GetComponentsInChildren<TTBlocker>())
                into.Add((b.transform.position.x, b.transform.position.z, b.WorldRadius, b.WorldTop));
        }
    }
}
