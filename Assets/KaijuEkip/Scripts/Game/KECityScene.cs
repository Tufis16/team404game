// Sahnedeki şehrin kökü ("Şehir"). Menü: Kaiju Ekibi > Şehri Sahneye Kur.
// Sahnede bu varsa oyun şehri kodla kurmaz; buradaki binaları/parçaları kullanır (sunucu ve istemci aynı sahneyi yükler).
using System.Collections.Generic;
using UnityEngine;

namespace KaijuEkip
{
    [DisallowMultipleComponent]
    public class KECityScene : MonoBehaviour
    {
        public long seed = 7;
        public Transform truck;
        public Transform[] spawns = new Transform[0];

        KECity cached;
        KEPiece[] pieces;

        public static KECityScene Find() => FindFirstObjectByType<KECityScene>();

        /// <summary>Sahnedeki parçalar, KECity.s ile aynı sıra.</summary>
        public KEPiece[] Pieces { get { if (cached == null) Build(); return pieces; } }

        /// <summary>Sahnedeki şehrin verisi. İlk çağrıda (parçalar yerindeyken) okunur ve saklanır.</summary>
        public KECity City { get { if (cached == null) Build(); return cached; } }

        void Build()
        {
            var bl = new List<BData>(); var map = new Dictionary<KEBuilding, int>();
            foreach (var b in GetComponentsInChildren<KEBuilding>())
            {
                map[b] = bl.Count;
                bl.Add(new BData { floors = b.floors, style = b.style, pos = b.transform.position, size = b.size, col = b.color });
            }
            pieces = GetComponentsInChildren<KEPiece>();
            var sl = new List<SData>();
            foreach (var p in pieces)
            {
                var t = p.transform;
                var bld = p.kind == SKind.Duvar ? p.GetComponentInParent<KEBuilding>() : null;
                sl.Add(new SData
                {
                    k = p.kind, v = p.variant, bld = bld && map.TryGetValue(bld, out int bi) ? bi : -1,
                    floor = p.floor, col = p.column, pos = t.position, size = p.size,
                    normal = p.kind == SKind.Duvar ? t.forward : Vector3.zero, rot = t.eulerAngles.y,
                    col3 = p.tint, max = KE.StructHp(p.kind),
                });
            }
            var sp = new Vector3[KE.MAX_PLAYERS];
            Vector3 tp = truck ? truck.position : transform.position;
            for (int i = 0; i < sp.Length; i++)
                sp[i] = spawns != null && spawns.Length > 0 && spawns[i % spawns.Length] ? spawns[i % spawns.Length].position : tp + new Vector3(-12, 0, -4.5f + i * 3);
            cached = KECity.Assemble(sl, bl, tp, truck ? truck.eulerAngles.y : 0, sp);
        }
    }
}
