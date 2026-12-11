# Ters Tepki — Unity (Mirror + FizzySteamworks)

Web sürümünün Unity 6 karşılığı. Birinci şahıs (FPS) co-op, 1-4 oyuncu, Steam üzerinden.
Kendi elin ve silahın ekranın altında 2D pixel art, düşmanlar ve diğer oyuncular kameraya bakan 2D sprite (Doom tarzı).

## Kurulum (bir kez)

1. **Mirror**: Unity Asset Store'dan ücretsiz "Mirror" paketini al ve projeye aktar
   (Window > Package Manager > My Assets > Mirror > Download / Import).
   Alternatif: https://github.com/MirrorNetworking/Mirror/releases adresindeki `.unitypackage` dosyasını çift tıkla.
2. **Steamworks.NET** ve **FizzySteamworks** `Packages/manifest.json` içine eklendi; Unity açılınca kendisi indirir
   (bilgisayarda git kurulu olmalı). Mirror gelene kadar Console'da kırmızı hata görmen normal.
3. Hatalar gidince üst menüden **Ters Tepki > Sahneyi Kur**. Sahne `Assets/TersTepki/TersTepki.unity` olarak açılır
   ve Build ayarlarında ilk sahne yapılır.
4. Play'e bas.

## Oynamak

- **Steam açıkken**: ODA KUR → 6 haneli kod çıkar. Arkadaşın kodu yazıp KATIL der ya da lobideki
  "STEAM'DEN ARKADAŞ DAVET ET" ile davet edersin. Test App ID'si 480 (Spacewar). İki ayrı bilgisayar ve iki Steam hesabı gerekir.
- **Steam kapalıyken**: yerel test (KCP). ODA KUR, diğer pencerede/bilgisayarda kod yerine IP yaz (aynı bilgisayar: `localhost`).
  Aynı bilgisayarda iki oyuncu denemek için bir kopyayı Build edip exe'yi aç, diğeri editörde çalışsın.

Kontroller: WASD yürü · fare bak · sol tık ateş · sağ tık element yeteneği · Shift atıl · Boşluk zıpla ·
E sandık / ışınlayıcı · TAB eşyalar ve tepkimeler · ESC menü.

## Yapı

- `Scripts/Data/TTData.cs` — elementler, tepkimeler, eşyalar, düşmanlar (web `data.js`).
- `Scripts/Sim/TTSim.cs` — sunucu simülasyonu (web `sim.js` ile birebir; aynı tohumdan aynı harita).
- `Scripts/Net/TTNet.cs` — Mirror NetworkManager. Oyuncu prefab'ı yok: her şey mesajla (TTMessages.cs).
  Oda sahibi simülasyonu çalıştırır, 15 Hz durum + anlık olaylar yayınlar; herkes kendi konumunu ve vuruşlarını yollar.
- `Scripts/Net/TTSteam.cs` — Steam başlatma, lobi, kod, davet, "Oyuna katıl".
- `Scripts/Game/TTGame.cs` — dünya, FPS kontrol, ateş, sprite'lar, efektler.
- `Scripts/UI/TTUI.cs` — menü, lobi, HUD, ekrandaki el+silah, sandık kartları, TAB, duraklatma, oyun sonu (kodla kurulur).
- `Scripts/UI/TTSfx.cs` — kodla üretilen sesler (istersen `Resources/TTSounds/<ad>.wav` koy).
- `Resources/TTSprites/` — pixel art sprite şeritleri. Aynı boyutta kendi çizimini koyarsan o kullanılır.
- `Scripts/Editor/TTSetup.cs` — sahne kurma menüsü, pixel art içe aktarma ayarı, build sonrası `steam_appid.txt`.

Kendi App ID'n gelince `TTSteam.APP_ID` değerini ve proje kökündeki `steam_appid.txt`'yi değiştir.
