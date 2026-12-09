# Banger Wheel for Live

**A free radial device launcher for Ableton Live on Windows (Live 11/12), by reframe.sound.**
Hold a mouse side button and a wheel opens under the cursor. Flick to a slice and release: that device (or preset) loads on the selected track.
Scroll to move through a slice's preset folders and presets. You can set up the slices from the settings window.

**Install:** download the repository (Code → Download ZIP), extract it, then run
`powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1`. It compiles with the C# compiler that ships with Windows, so you don't need to install anything.
In Live, go to Preferences → Link / Tempo / MIDI and set an empty **Control Surface** slot to **BangerWheel**.
License: MIT.

---

Ableton Live için weapon-wheel tarzı plug-in başlatıcı (Windows, Live 11/12).
Mouse'un yan tuşunu basılı tut, tekerlek imlecin altında açılır, bir dilime çek, bırak: cihaz seçili kanala yüklenir.

## Kurulum

Depoyu indir (Code → Download ZIP), klasöre çıkar, klasörde PowerShell'de çalıştır:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

Ek bir şey kurman gerekmez (Windows'un kendi C# derleyicisi kullanılır). Uygulama `%LOCALAPPDATA%\BangerWheel`'e,
Remote Script Live'ın User Library'sine kurulur.

## Bir kerelik kurulum adımı (Live'ın içinde)

1. Live'ı aç.
2. **Options → Preferences → Link / Tempo / MIDI**.
3. **Control Surface** sütununda boş bir satırı **BangerWheel** yap. Input ve Output "None" kalsın.

Bundan sonra Live her açıldığında tekerlek uygulaması kendiliğinden başlar, Live kapanınca kapanır.

## Kullanım

| Hareket | Ne yapar |
|---|---|
| Yan tuşu basılı tut + fareyi dilime çek + bırak | Dilimdeki cihazı yükler |
| Yan tuşa kısa bas | Tekerlek açık kalır, dilime sol tıkla seç |
| Mouse tekerleği veya ↑ ↓ | Vurgulu dilimin alt birimleri (preset klasörleri / presetler) arasında gezer |
| Shift + tekerlek veya ← → | Seçili alt birimin presetleri arasında gezer |
| Esc, sağ tık, ortada bırakmak | Vazgeçer |

Dış kenarında ince yay olan dilimlerin alt birimi vardır. Ortadaki daire neyin, hangi kanala yükleneceğini gösterir.

## Tekerleği değiştirmek

**Başlat menüsü → "Banger Wheel Ayarlar"** (ya da saat yanındaki turuncu simgeye çift tık).

- Soldaki tekerlekte bir dilime tıkla, sağdaki listeden ara ya da gez, **çift tıkla** ata.
- Bir **klasörü** dilime atarsan içindekiler o dilimin alt birimleri olur ("İçine gir" ile klasöre girip "ata").
- Tetik tuşu: Yan tuş 1 / Yan tuş 2 / Orta tuş, ya da "Tuş yakala" ile herhangi bir klavye tuşu
  (mouse yazılımın makro tuşuna F13 gibi bir tuş atadıysa onu yakalat).
- "Açılırken imlecin altındaki kanalı seç": tekerlek açılırken imlecin olduğu yere bir sol tık gönderir ki Live o kanalı seçsin.
  İmleç bir klip başlatma düğmesinin ya da mute/solo düğmesinin üstündeyse o düğmeye de basılmış olur. İstemezsen kapat;
  o zaman cihaz o an seçili olan kanala yüklenir.

Ayarlar `%LOCALAPPDATA%\BangerWheel\config.json` dosyasında durur, elle de düzenlenebilir.

## Dosyalar

| Yer | Ne |
|---|---|
| `%LOCALAPPDATA%\BangerWheel\BangerWheel.exe` | Tekerlek uygulaması |
| `%LOCALAPPDATA%\BangerWheel\src\` | Kaynak kodun kopyası (`build.ps1` ile yeniden derlenir) |
| `Documents\Ableton\User Library\Remote Scripts\BangerWheel\` | Live'ın içinde çalışan Remote Script |

## Nasıl çalışır

- `remote_script/BangerWheel/__init__.py`: Live'ın içinde çalışır, `127.0.0.1:47011` UDP portunu dinler,
  `browser.load_item()` ile cihazı seçili kanala yükler.
- `app/*.cs`: tekerlek (WPF, .NET Framework 4.8). Fare/klavye hook'u tetik tuşunu sadece Live öndeyken yakalar.
  Arkadaki buzlu cam, tekerleğin açıldığı bölgenin o anki görüntüsünün bulanıklaştırılmış hâlidir.

## Test ve sorun giderme

```powershell
# Remote Script'i sahte bir Live ile dener
python tools\mock_live.py

# Uygulamanın kendi testi (sonuçlar verilen klasöre yazılır)
& "$env:LOCALAPPDATA\BangerWheel\BangerWheel.exe" --selftest "$env:TEMP"

# Live açıkken Remote Script'e elle komut
powershell -ExecutionPolicy Bypass -File tools\send.ps1 ping
powershell -ExecutionPolicy Bypass -File tools\send.ps1 children audio_effects
```

- Tekerlek açılmıyorsa: Ayarlar penceresinin altındaki nokta yeşil mi? Kırmızıysa Control Surface seçili değildir.
- Live'ın kaydı: `%APPDATA%\Ableton\Live <sürüm>\Preferences\Log.txt` içinde "BangerWheel" satırlarına bak.
- Bir dilim "Yüklenemedi: bulunamadi" derse o cihaz Live'ın kütüphanesinde o isimle yoktur; Ayarlar'dan yeniden ata.
