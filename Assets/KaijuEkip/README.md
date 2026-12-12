# Kaiju Ekibi (prototip)

2-4 kişilik co-op FPS. Şehre saldıran kaijuları parçalayan, parçaları çöp kamyonuna satan,
kanı temizleyen ve şehri onaran bir temizlik/müdahale ekibisiniz.
Ağ altyapısı Ters Tepki ile aynı: Mirror + FizzySteamworks (Steam) / KCP (yerel).

## Başlatma
1. `Assets/KaijuEkip/KaijuEkip.unity` sahnesini aç. Sahne yoksa menüden **Kaiju Ekibi > Sahneyi Kur**.
   - Şehir sahnede hazır durur ("Şehir" nesnesi). Play'de yeniden kurulmaz.
   - Sahnede şehir yoksa sahne açılınca kendiliğinden kurulur. Ardından sahneyi kaydet (Ctrl+S).
   - Yeni bir şehir için: **Kaiju Ekibi > Şehri Sahneye Kur (yeni şehir)**.
   - Parçaları (KEPiece) ve binaları (KEBuilding) elle taşıyabilir, kopyalayabilir, silebilirsin. Oyun sahnede ne varsa onu kullanır. Binaları döndürme.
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
- Binalar 3x3 m duvar parçalarından kurulu (URBAN Building Parts). Kaiju, roket ya da çarpma bir parçayı kırınca parça yerinden kopup düşer, üstündeki parçalar da çoğu zaman peşinden gelir.
- Kopan parçanın yeri **şeffaf (hayalet)** görünür. Parçayı Gravity Gun ile hayaletin yanına getir → **SOL TIK: YERİNE TAK**.
- Ya da Tamir Aleti ile hayalete basılı tut: parça yeniden kurulur. Hasarlı (kopmamış) parçalar da tamir aletiyle onarılır.
- Park etmiş arabalar Gravity Gun ile kaldırılıp kaijuya fırlatılabilir; çarpınca hasar verir. Kopan duvar parçaları da fırlatılabilir.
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
| 5 | Gravity Gun | Sol tık tut/bırak/yerine tak, sağ tık fırlat. Kaiju parçası, kopan duvar, araba |
| 6 | Fırça | Kan temizler |
| 7 | Tamir Aleti | Hasarlı parçayı onarır, eksik parçayı (hayalet) yeniden kurar |

## Görsel (PSX / Lethal Company havası)
- Kamera düşük çözünürlüklü bir RenderTexture'a çizer (varsayılan 300p).
- `KaijuEkip/PSXScreen` shader'ı görüntüyü renk seviyesi kısma ve 4x4 dither ile ekrana basar.
- Ayarlar `KEArt` bileşeninde. ESC menüsünden çözünürlük seçilir: 240p / 300p / 400p / KAPALI.
- Sahne: alacakaranlık, yoğun sis, soluk renkler.

## Asset'ler (otomatik katalog)
Modeller elle bağlanmaz. `Editor/KECatalogBuilder.cs` projedeki .fbx'leri tarar ve `Resources/KECatalog.asset`'i doldurur:
- Unity açılınca katalog yoksa kurar. İlgili klasöre model eklenince ya da silinince kendiliğinden yenilenir.
- Elle yenilemek için: menü **Kaiju Ekibi > Asset Kataloğunu Yenile**. Console'a kaç model bulduğunu yazar.

## Sesler
- `Assets/Audio/` altındaki klipler kataloğa (`sounds`) girer. `UI/KESfx.cs` içindeki `FILES` tablosu oyun içi anahtarı dosya adına bağlar (ör. `roar` → `sfx_kaiju_roar`). `_1`, `_2` gibi varyantlardan her seferinde rastgele biri çalar.
- Tabloda dosyası olmayan anahtar için kodla üretilen yedek ses çalar. `Resources/KESounds/<anahtar>` konursa o her şeyden önce gelir.
- Döngüler: alet sesleri (lazer, testere, matkap, fırça, tamir, gravity), şehir uğultusu, kaiju sahnedeyken kaçışan insanlar.
- 3B sesler: kamyon motoru (satışta geri vites bip'i), uçan roket, yürüyen kaijunun ayak sesleri.

| Ne | Nereden |
|----|---------|
| Duvar parçaları | `URBAN/Building Parts`: brick / fancy_brick / stuco `_wall`, `_wall_window_1/2`, `_wall_door`, `_wall_old_door` |
| Lamba, trafik ışığı | `URBAN/Traffic lights` |
| Çöp kutusu, konteyner | `URBAN/Litter` (kapaklar hariç) |
| Durak, bariyer | `URBAN/Bus stops`, `URBAN/Cones & Barriers` |
| Arabalar | Yolunda "car" geçen herhangi bir klasör (ör. `PSX_Style_Cars_by_GGBot_(August2023)`). Teker modelleri hariç |
| Uzak siluet binalar | `URBAN/Buildings Prebuild` |
| Oyuncular | `Characters_psx` tulumlu (`_HM`) karakterler |
| Kaiju modelleri | `Assets/kaiju*` klasörleri (ör. `kaijus_models`), ada göre sıralı: GRAVVOK, RAVENHIDE, Watcher (GÖZCÜ) |
| Animasyonlu oyuncular | `Radiation Workers` paketi (idle/run/dead), yoksa Characters_psx tulumlular |

Modellerin pivotları dağınık olduğu için `Game/KEAssets.cs` her modeli mesh sınırlarından ölçer ve ortalar. Duvarlar 3x3 m'ye, arabalar uzunlamasına oturtulur. Tek yüzlü duvarlar iki yüzlü çizilir.
Bir türün modeli yoksa o tür küp/silindir prototip olarak görünür.

### Kaijular
- `KEData.cs` > `Kaijus.ALL`: sıra katalogdaki modellerle eşleşir. `height` = modelin boyu (m).
- Uzuv konumları modelin dinlenme pozuna göre verilir. Oyunda her uzuv en yakın kemiğe bağlanır.
- İsabet kutuları kemikleri izler. Uzuv kopunca o kemiğin ölçeği 0 yapılır, o kısım görünmez olur.
- Animasyonlar klip adına göre seçilir: idle, walk (RAVENHIDE için dört ayaklı yürüyüş), attack/bite/slash, roar.
- Watcher'da tek klip var ("all"). Model içe aktarma ayarlarındaki Animation sekmesinde klipleri bölüp adlandırırsan (idle, walk, attack…) katalog onları kendiliğinden kullanır.
- Kopan uzuv modelden kesilir: kaiju ilk kurulduğunda bekleme pozu dondurulur, üçgenler uzuv kemiklerine göre ayrılır. Ölünce gövde sol/sağ iki yarıya bölünür. Testere/matkapla kesilen küçük parçalar kaijunun derisiyle kaplı kutu.
- Kemik adı uzuv adıyla aynıysa (ör. `Kafa`, `Sol_Kol`, `KE_SagBacak`; Türkçe harf ve boşluk fark etmez) doğrudan o kemik kullanılır, yoksa en yakın kemik.
- Dokular: `Editor/KEModelImport.cs` FBX'teki bozuk doku yollarını model klasöründeki dosyalarla eşler, mesh'i okunabilir yapar.
- Model yanlış yöne bakıyorsa `Resources/KECatalog` içinde o kaijunun `yaw` değerini değiştir.

## Kod (`Assets/KaijuEkip/Scripts/`)
- `Data/KEData.cs`: sabitler, alet/yükseltme değerleri, kaiju türleri (uzuv listeleri).
- `Data/KECity.cs`: tohumdan şehir üretimi (5x5 blok, orta blok meydan + kamyon). Binalar duvar parçalarından (SData), bina kayıtları (BData).
- `Sim/KESim.cs`: oyun mantığı. Yalnızca oda sahibinde çalışır, Unity sahnesine dokunmaz.
  - Kaiju yapay zekâsı.
  - Parça fiziği: yerçekimi, zemin/çatı, sürtünme.
  - Kopan bina parçaları (SLoose): düşme, taşıma, yerine takma, fırlatma hasarı.
  - Kan, roket, satış, yükseltme.
- `Net/KENet.cs`, `Net/KEMessages.cs`, `Net/KESteam.cs`: Mirror mesajları, Steam lobisi.
  - Steam lobi anahtarı: `ke_game = kaijuekip1`.
- `Game/KEGame.cs`: görüntüler, FPS kontrol, aletler, efektler, PSX ekranı.
- `Game/KEArt.cs`: malzemeler ve PSX ayarları.
- `Game/KECatalog.cs`, `Game/KEAssets.cs`: asset kataloğu, model ölçme/yerleştirme, hayalet malzemesi.
- `UI/KEUI.cs`: tüm arayüz (kodla kurulur).
- `UI/KESfx.cs`: kodla üretilen sesler. `Resources/KESounds/<ad>.wav` konursa o dosya çalınır.
- `Editor/KESetup.cs`: Sahneyi Kur menüsü.
- `Editor/KECatalogBuilder.cs`: otomatik asset kataloğu.
