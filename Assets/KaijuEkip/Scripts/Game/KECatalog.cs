// Asset kataloğu: projedeki modellerin listesi. Editörde otomatik doldurulur (KECatalogBuilder),
// oyunda Resources/KECatalog olarak yüklenir. Elle düzenlemeye gerek yok; yeni asset eklenince yenilenir.
using System;
using UnityEngine;

namespace KaijuEkip
{
    public class KECatalog : ScriptableObject
    {
        [Serializable]
        public class WallSet
        {
            public string name;
            public GameObject wall, window1, window2, door, oldDoor;
            public GameObject Get(int type)
            {
                var g = type switch { 1 => window1, 2 => window2, 3 => door, 4 => oldDoor, _ => wall };
                return g ? g : wall;
            }
        }

        [Header("Bina parçaları (3x3 m duvar modülleri)")]
        public WallSet[] wallSets = new WallSet[0];
        [Header("Sokak")]
        public GameObject[] streetLights = new GameObject[0];
        public GameObject[] trafficLights = new GameObject[0];
        public GameObject[] trashCans = new GameObject[0];
        public GameObject[] dumpsters = new GameObject[0];
        public GameObject[] busStops = new GameObject[0];
        public GameObject[] barriers = new GameObject[0];
        [Header("Araçlar (fırlatılabilir)")]
        public GameObject[] cars = new GameObject[0];
        [Header("Uzak siluet binalar (kırılmaz)")]
        public GameObject[] bigBuildings = new GameObject[0];
        [Header("Oyuncu karakterleri")]
        public GameObject[] avatars = new GameObject[0];
        [Header("Kaiju modelleri (Assets/Kaijus) - henüz oyunda kullanılmıyor")]
        public GameObject[] kaijuModels = new GameObject[0];
        [Header("Malzeme")]
        public Material ghost;

        public GameObject[] Props(SKind k) => k switch
        {
            SKind.Lamba => streetLights,
            SKind.Trafik => trafficLights,
            SKind.Cop => trashCans,
            SKind.Konteyner => dumpsters,
            SKind.Durak => busStops,
            SKind.Bariyer => barriers,
            SKind.Araba => cars,
            _ => null,
        };
    }
}
