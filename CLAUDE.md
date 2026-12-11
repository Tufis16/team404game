# team404game

## AKTİF OYUN: Kaiju Ekibi (`Assets/KaijuEkip/`)
- Yeni ana oyun. Ters Tepki (aşağıda) eski oyun olarak duruyor; ona dokunma, ondan kod çağırma.
- Sahne: `Assets/KaijuEkip/KaijuEkip.unity`. Menü **Kaiju Ekibi > Sahneyi Kur** ile oluşturulur.
- Ayrıntılar: `Assets/KaijuEkip/README.md`.
- Tür: 2-4 kişilik co-op FPS. Temizlik/müdahale ekibi kaijuyla dövüşür:
  - Kopan uzuvlar parça olur. Parçalar düştüğü yere hasar verir, yerde durdukça çevreyi çürütür.
  - Parçalar kesilip (testere 2'ye, matkap 3'e) gravity gun ile çöp kamyonuna atılır ve satılır.
  - Binalar 3x3 m duvar parçalarından kurulu. Kırılan parça kopar; yeri şeffaf görünür. Gravity gun ile yerine takılır ya da tamir aletiyle yeniden kurulur. Arabalar fırlatılabilir.
  - Kan fırçayla temizlenir. Bina ve objeler tamir aletiyle onarılır.
  - Ekonomi incremental: ekip kasası ortak, 9 yükseltme.
- Mimari Ters Tepki ile aynı:
  - Sunucu otoriteli saf C# sim (`KESim`). Prefab yok, her şey Mirror mesajıyla gider (`KENet`).
  - Steam lobisi (`KESteam`, anahtar `ke_game=kaijuekip1`). Steam yoksa KCP.
- Görsel: PSX / Lethal Company havası.
  - Düşük çözünürlüklü RenderTexture + `KaijuEkip/PSXScreen` shader'ı (posterize + dither), sis, alacakaranlık.
  - Modeller otomatik katalogdan gelir (`Editor/KECatalogBuilder.cs` → `Resources/KECatalog.asset`): URBAN, Characters_psx, "car" içeren klasörler, `Assets/Kaijus/`. Model yoksa küp/silindir.
  - Şehir sahneye kayıtlı (`KECityScene` + `KEBuilding` + `KEPiece`), editör menüsü `Editor/KECityEditor.cs` kurar. Play'de yeniden kurulmaz; sahnede yoksa sabit tohumla kodla kurulur.
  - Kaijular iskeletli modeller (`kaijus_models`): `KEAnim` (Playables) ile animasyon, uzuvlar en yakın kemiğe bağlı.
  - Model yerleştirme: kökün kendi dönüşü korunur (Blender FBX kökü -90° döner), ölçek/ortalama "Ayar" ara nesnesinde.
- Koordinat: Unity standardı. İleri yönü `(sin yaw, 0, cos yaw)`, Ters Tepki'deki three.js çevirisi burada YOK.
- Henüz Unity içinde denenmedi. Kod yalnızca Unity referans DLL'leri + taslaklarla derlenip kontrol edildi.

---

# Ters Tepki (ESKİ OYUN, Unity)

Jam teması: **"Yan etki"**. Co-op FPS, 1-4 oyuncu, Steam üzerinden. Web sürümünden (three.js + PeerJS) Unity'ye taşındı.
Kullanıcıyla Türkçe konuş. Oyun içi metinler Türkçe.

## Teknoloji
- Unity 6000.3 (6.3 LTS), URP 17.3, **yalnızca yeni Input System** (eski `Input.*` kullanma), uGUI.
- Ağ: **Mirror** (Asset Store'dan içe aktarılır), taşıma **FizzySteamworks** (Steam P2P). Steam yoksa **KcpTransport** (port 7777, IP/localhost).
- **Steamworks.NET** ve FizzySteamworks `Packages/manifest.json` içinde git paketi olarak var.
- Steam App ID: test için **480** (Spacewar). `TTSteam.APP_ID` ve kökteki `steam_appid.txt`.
- Unity MCP (CoplayDev unity-mcp) kurulu: Console'u okuyup derleme hatalarını düzeltebilirsin.

## Görsel tarz
- Birinci şahıs. Kendi el + silahın ekranın altında **2D pixel art** (uGUI RawImage, uvRect ile kare seçimi).
- Düşmanlar ve diğer oyuncular kameraya dönen **2D sprite billboard** (Doom tarzı). **3D karakter yok** (kullanıcının isteği).
- Dünya basit low-poly: zemin silindiri, kayalar, sütunlar, dağ halkası, çimen, sandıklar, ışınlayıcı.
- Sprite'lar `Assets/TersTepki/Resources/TTSprites/` içinde yatay şerit PNG:
  - `imp/blob/golem/wisp.png` 4 kare; `titan_{fire,water,earth,shock}.png`.
  - `player_{görünüm0-3}_{renk0-3}.png` 10 kare: 0-2 ön, 3-5 arka, 6-8 yan (sola bakar, sağa için çevrilir), 9 yerde/baygın.
  - `vm_{none,fire,water,earth,shock}_{görünüm}.png` 4 kare (640x100): bekleme, ateş, yetenek, tekme. Silahın rengi baskın elemente göre değişir.
  - Editor'deki `TTSpriteImport` bunları Point filtre, sıkıştırmasız, mipmap'siz içe aktarır.

## Oynanış (web sürümüyle aynı kurallar)
- 4 element: **Ateş, Su, Toprak, Şok**. Silahın elementi taşıdığın eşyaların çoğunluğuna göre belirlenir.
- **Tepkimeler** — farklı iki element aynı düşmanda buluşunca:
  - Su+Şok **ŞOK**: zincirleme elektrik.
  - Ateş+Su **BUHAR**: büyük hasar, 2 sn kör.
  - Toprak+Su **ÇAMUR**: 4 sn çok yavaş.
  - Ateş+Şok **PATLAMA**: alan hasarı.
  - Toprak+Ateş **LAV**: yerde yakan birikinti.
  - Toprak+Şok **MIKNATIS**: düşmanları bir noktaya çeker.
- Element yetenekleri (sağ tık):
  - Ateş: Alev Püskürt.
  - Su: Dalga.
  - Toprak: Yer Sarsıntısı.
  - Şok: Zincir Yıldırım.
  - Elementsiz: Ağır Atış.
- **12 eşya**, hepsinde bir artı ve bir **yan etki** var (temanın kalbi). Yığıldıkça ikisi de büyür. Sandıktan 3 kart çıkar, biri seçilir; altınla YENİLE yapılabilir.
  - Ateş:
    - Ateş Böbreği: yakar, ama can yenilenmen yarıya iner.
    - Kor Kalp: öldürdüğün düşman patlar, ama yakınsan sen de yanarsın.
  - Su:
    - Yağmur Bezesi: ıslatır ve can verir, ama yavaşlatır.
    - Dalga Pulu: ıslak düşmana +%40 hasar, ama zıplaman alçalır.
  - Toprak:
    - Kaya Derisi: can ve zırh verir, ama yavaşlatır.
    - Deprem Taşı: inişte şok dalgası çıkarır, ama sersemletir.
  - Şok:
    - Kıvılcım Bobini: vuruş sıçrar, ama ortağı da çarpabilir.
    - Şimşek Ayakkabı: hız verir, ama durunca statik birikip seni çarpar.
  - Elementsiz:
    - Cam Kemik: +hasar, ama −can.
    - Mıknatıs Kalp: altın çeker ve ateş hızı verir, ama mermiler de sana kayar.
  - Co-op:
    - Kan Bağı: yakındayken ikiniz de güçlenirsiniz, ama uzakta ikiniz de can kaybedersiniz.
    - Fedakâr Serum: verdiğin hasar ortağına can olur, ama onun hasarının bir kısmını sen alırsın.
- Düşmanlar:
  - Kor Cini: ateş, yakın dövüş.
  - Su Pelteği: su, menzilli.
  - Toprak Devi: toprak, iri.
  - Kıvılcım Ruhu: şok, uçan ve menzilli.
  - Patron **Element Titanı**: elementi döner.
  - Zorluk zamanla ve bölümle artar.
- Akış (web sürümünden farklı): **5 dalga × 30 sn** (`TT.WAVES`, `TT.WAVE_TIME`), her dalga başında düşman yığını; altın topla, sandık aç → son dalga bitince **Titan kendiliğinden gelir** (oyuncuların yakınında) → Titan ölünce ışınlayıcı açılır → E ile sonraki bölüm. Işınlayıcıyı E ile başlatma ve halkada durma kuralı kaldırıldı.
- Ateş hızı başta düşük (`TT.P_RATE` 3.8/sn), alınan her eşya +%7 (`TT.RATE_PER_ITEM`).
- Co-op: düşen ortak E basılı tutularak kaldırılır. Herkes düşerse oyun biter. TEKRAR DENE yalnızca oda sahibinde.
- Kontroller:
  - WASD: yürü.
  - Fare: bak.
  - Sol tık: ateş. Sağ tık: element yeteneği.
  - Shift: atıl. Boşluk: zıpla.
  - E: sandık / ışınlayıcı / ortak kaldırma.
  - TAB: eşyalar + tepkime tablosu. ESC: duraklat (hassasiyet, ses).

## Mimari (`Assets/TersTepki/Scripts/`)
- `Data/TTData.cs` — veriler:
  - Elementler (El), tepkimeler, eşyalar, düşmanlar, yetenek adları.
  - Sabitler `TT`: oyuncu canı 110, arena yarıçapı 42, ışınlayıcı 60 sn, sandık fiyatı.
- `Sim/TTSim.cs` — oyun mantığı:
  - **Saf C#, Unity'den bağımsız**. Yalnızca **oda sahibinde** çalışır (otoriter sunucu).
  - Web `sim.js`'nin birebir çevirisi: aynı tohumdan aynı harita çıkar (LCG `Rng`).
  - `Tick(dt, oyuncuKonumları)` çağrılır; `Act(pid, ActT, ...)` oyuncu eylemlerini işler.
  - `TakeFx()` görsel olayları (FxEvent) verir.
  - `phase`: play / tele / clear / over.
- `Net/TTMessages.cs` — Mirror mesaj struct'ları:
  - Bağlantı ve lobi: Hello, Lobby, Deny, Start.
  - Oyuncudan sunucuya: Pose, Act, ShotFx.
  - Sunucudan herkese: Snap (oyuncu, düşman, mermi, sandık durumları), Fx.
  - Diğer: Again.
- `Net/TTNet.cs` — `NetworkManager` alt sınıfı:
  - **Oyuncu prefab'ı yok**, `autoCreatePlayer=false`; her şey mesajla gider.
  - Sunucu: `Update`'te sim'i ilerletir, olayları hemen, durumu 15 Hz yollar.
  - İstemci: konumunu 20 Hz güvenilmez kanaldan, vuruşlarını güvenilir kanaldan yollar.
  - `PickTransport(steam)`: Steam hazırsa FizzySteamworks, değilse KCP.
  - En fazla 4 oyuncu; oyun başlayınca yeni katılım reddedilir.
- `Net/TTSteam.cs` — Steam tarafı:
  - `SteamAPI.Init` ve callback'ler.
  - Lobi kurma: herkese açık lobiye `tt_game`, 6 haneli `tt_code` ve `tt_host` verileri yazılır.
  - Kodla katılma: string filtreleriyle lobi araması.
  - Steam davetleri ve `+connect_lobby` ile katılma.
  - `DISABLESTEAMWORKS` tanımlıysa boş sürümü (stub) devreye girer.
- `Game/TTGame.cs` — dünyayı kurar ve oyunun ekrandaki tarafını yürütür:
  - FPS hareket: zıplama, atılma, kaya çarpışması.
  - Nişan: ışın-küre testi, kayalar görüşü keser.
  - Sprite'ları snap'ten günceller: yöne göre kare, sallanma, durum partikülleri, can barları.
  - Efektler: iz, patlama, halka, koni, yıldırım.
  - `HandleFx` tüm FxK olaylarını işler.
- `UI/TTUI.cs` — **tüm arayüz kodla kurulur** (Canvas 1920x1080), sahnede hazır UI yok:
  - Ekranlar: menü (isim, görünüm, ODA KUR, kod + KATIL), lobi, HUD, eşya kartları, TAB, duraklatma, oyun sonu.
  - Ayarlar PlayerPrefs'e kaydedilir.
- `UI/TTSfx.cs` — sesler kodla üretilir. `Resources/TTSounds/<ad>.wav` konursa o dosya kullanılır.
- `World/` — sahnede elle düzenlenebilir dünya:
  - `TTLevel` ("Dünya" kökü): sahnede varsa dünya kodla kurulmaz. `ToLayout(seed)` sandık/ışınlayıcı yerlerini verir; `TTGame` bunu `TTSim.LayoutOverride`'a bağlar (sim yine Unity'den bağımsız).
  - `TTBlocker`: çarpışma/nişan engeli (dikey silindir: radius, height). Kendi modellerine eklenir, `Reset`'te modele oturur.
  - `TTChestSpot`, `TTTeleSpot`: işaretçiler. `chestCount`'tan fazla sandık yeri varsa her bölümde tohumla seçilir.
  - `TTWorldGen`: tohumdan zemin/kaya/sütun/dağ/çimen üretir (editör ve TTLevel'siz eski yol ortak kullanır).
  - Zemin düz kabul edilir (y=0); arena sınırı yine `TT.ARENA` çemberi, dağlar sadece görsel.
- `Editor/TTSetup.cs`:
  - Menü **Ters Tepki > Dünyayı Sahneye Kur**: aktif sahneye "Dünya"yı kurar; malzemeler ve kaya mesh'leri `Assets/TersTepki/World/` altına asset olarak kaydedilir.
  - Menü **Ters Tepki > Sahneyi Kur**: `Assets/TersTepki/TersTepki.unity` sahnesini oluşturur.
    - "Ağ (NetworkManager)" nesnesi: KcpTransport + FizzySteamworks + TTNet + TTSteam.
    - "Oyun" nesnesi: AudioSource + TTSfx + TTGame + TTUI.
  - Build sonrası exe'nin yanına `steam_appid.txt` kopyalar.

## Koordinat notu (three.js'ten çeviri)
- İleri yönü `(-sin yaw, 0, -cos yaw)`.
- Kamera dönüşü `Euler(-pitch°, yaw°+180, 0)`.
- Hareket formülü:
  - `wx = -ix*cos + iz*sin`
  - `wz = ix*sin + iz*cos`
- Bu formüller değişirse kontroller ters döner.

## Bilinen dikkat noktaları
- Unity nesnelerinde `??` / `?.` kullanma (fake-null). `if (!x)` yaz.
- NetworkManager'ın `Awake/Start/Update` metotları `override` edilip `base` çağrılmalı.
- Steam, `StartHost`'tan önce başlatılmış olmalı. TTSteam bunu Awake'te yapar.
- 480 App ID binlerce geliştiriciyle ortak, lobi araması kalabalık olabilir. Gerçek App ID gelince sorun kalmaz.

## Durum
- Kod, Unity içinde **henüz derlenip denenmedi**. İlk iş:
  1. Mirror'ı içe aktar.
  2. Console hatalarını temizle.
  3. Sahneyi Kur ile sahneyi oluştur.
  4. Play ile iki oyuncu test et: Steam'siz KCP + localhost ya da iki bilgisayar.
- Eski `Assets/Scripts/Core` ve `Assets/Scenes` kullanıcının önceki işleri. Sorulmadan dokunma.
