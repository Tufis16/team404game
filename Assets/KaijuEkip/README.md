# Kaiju Ekibi (prototip)

2-4 kişilik co-op FPS. Şehre saldıran kaijuları parçalayan, parçaları çöp kamyonuna satan,
kanı temizleyen ve şehri onaran bir temizlik/müdahale ekibisiniz.
Ağ altyapısı Ters Tepki ile aynı: Mirror + FizzySteamworks (Steam) / KCP (yerel).

## Başlatma
1. Menü **Kaiju Ekibi > Sahneyi Kur** → `Assets/KaijuEkip/KaijuEkip.unity` oluşur ve Build listesinin başına eklenir.
2. Play → **ODA KUR**. Steam kapalıysa KCP ile yerel oda açılır.
3. İkinci oyuncu: ikinci kopya (build ya da ParrelSync) → kod kutusuna `localhost` → **KATIL**.

## Oynanış döngüsü
- Hazırlık süresi biter → şehrin dışından bir kaiju gelir, binalara yürür, ezer, vurur.
- Üstte kaijunun can barı. Uzuvlara verilen hasar uzvu koparır. Kopan uzuv **parça** olur:
  - Düştüğü yere çarpma hasarı verir.
  - Yerde durdukça çevresini çürütür.
- Kaiju ölünce kalan uzuvları ve gövdesi de parçalara ayrılır. Ardından 40 sn hazırlık başlar: temizlik, onarım, alışveriş.
- Parçaların üç boyutu var: KÜÇÜK, ORTA, DEV. Gravity Gun başta yalnızca küçükleri taşır:
  - Testere bir parçayı 2'ye böler.
  - Matkap bir parçayı 3 küçük parçaya ufalar.
- Parçayı kamyonun kasasına at → para (ekip kasası ortak).
- Kaiju kanı yere birikir: şehri çürütür, içinde yavaş yürürsün. Fırçayla temizlemek para kazandırır.
- Hasarlı binalar ve objeler tamir aletiyle onarılır. Yıkılmış olanlar da geri kalkar.
- Kamyonun yanında **E** → dükkan. 9 yükseltme var, fiyatları her seviyede ×1.6 artar.
- Oyun şu durumlarda biter:
  - Şehir bütünlüğü %30'un altına düşerse.
  - Bütün ekip düşerse. Düşen arkadaş **E** basılı tutularak kaldırılır.

## Aletler (1-7 / fare tekerleği)
| # | Alet | İşlev |
|---|------|-------|
| 1 | Lazer | Sürekli ışın, uzak menzil |
| 2 | Roketatar | Alan hasarı. Şehre de vurur |
| 3 | Testere | Yakın; uzuv keser, parçayı 2'ye böler |
| 4 | Matkap | Parçayı hızla 3'e ufalar; kaijuya zayıf |
| 5 | Gravity Gun | Sol tık tut/bırak, sağ tık fırlat |
| 6 | Fırça | Kan temizler |
| 7 | Tamir Aleti | Bina ve obje onarır |

## Görsel (PSX / Lethal Company havası)
- Kamera düşük çözünürlüklü bir RenderTexture'a çizer (varsayılan 300p).
- `KaijuEkip/PSXScreen` shader'ı görüntüyü renk seviyesi kısma ve 4x4 dither ile ekrana basar.
- Ayarlar `KEArt` bileşeninde. ESC menüsünden çözünürlük seçilir: 240p / 300p / 400p / KAPALI.
- Sahne: alacakaranlık, yoğun sis, soluk renkler.

## Kendi asset'lerini eklemek
"Oyun" nesnesindeki **KEArt** bileşeninde yuvalar var:
- Binalar: liste, rastgele seçilir.
- Sokak objeleri: lamba, çöp tenekesi, posta kutusu, bank, yangın musluğu.
- Kamyon.

Bir yuva doluysa küp yerine o model kullanılır. Model, verilen kutu boyutuna otomatik oturtulur: tabanı yerde, ortası merkezde.
Hasar görünümü modele de uygulanır: binalar alçalıp kararır, objeler devrilir.

## Kod (`Assets/KaijuEkip/Scripts/`)
- `Data/KEData.cs`: sabitler, alet/yükseltme değerleri, kaiju türleri (uzuv listeleri).
- `Data/KECity.cs`: tohumdan şehir üretimi (7x7 blok, orta blok meydan + kamyon). Hasar sonrası bina yüksekliği.
- `Sim/KESim.cs`: oyun mantığı. Yalnızca oda sahibinde çalışır, Unity sahnesine dokunmaz.
  - Kaiju yapay zekâsı.
  - Parça fiziği: yerçekimi, zemin/çatı, sürtünme.
  - Kan, roket, satış, yükseltme.
- `Net/KENet.cs`, `Net/KEMessages.cs`, `Net/KESteam.cs`: Mirror mesajları, Steam lobisi.
  - Steam lobi anahtarı: `ke_game = kaijuekip1`.
- `Game/KEGame.cs`: görüntüler, FPS kontrol, aletler, efektler, PSX ekranı.
- `Game/KEArt.cs`: asset yuvaları.
- `UI/KEUI.cs`: tüm arayüz (kodla kurulur).
- `UI/KESfx.cs`: kodla üretilen sesler. `Resources/KESounds/<ad>.wav` konursa o dosya çalınır.
- `Editor/KESetup.cs`: Sahneyi Kur menüsü.
