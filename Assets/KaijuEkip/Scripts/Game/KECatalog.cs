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

        [Serializable]
        public class AnimModel
        {
            public string name;
            public GameObject model;
            public AnimationClip[] clips = new AnimationClip[0];
            [Tooltip("Model yanlış yöne bakıyorsa düzelt (derece)")]
            public float yaw;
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
        [Header("İskeletli + animasyonlu modeller")]
        [Tooltip("Assets/kaiju* klasörleri. Sıra = kaiju türü (KEData Kaijus.ALL)")]
        public AnimModel[] kaijus = new AnimModel[0];
        [Tooltip("Radiation Workers gibi animasyonlu oyuncu karakterleri (varsa avatars yerine kullanılır)")]
        public AnimModel[] workers = new AnimModel[0];
        [Header("Sesler (Assets/Audio altındaki tüm klipler; KESfx adlarına göre seçer)")]
        public AudioClip[] sounds = new AudioClip[0];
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
