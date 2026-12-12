# Ghost Display Tuner 1.2.0

IPS noutbuk ekranını **OLED görünüşünə** yaxınlaşdıran və açılan proqrama görə ekran profilini **avtomatik** dəyişən Windows proqramı.
ASUS ROG + RTX 5060 Laptop (1920×1200, 165 Hz) üçün hazırlanıb, istənilən NVIDIA kompüterində işləyir.

![Ekran](Documentation/ekran.png)

## Yüklə

| Fayl | Nə üçün |
|---|---|
| [Ghost-Display-Tuner-Setup-1.2.0-x64.exe](https://github.com/knownns/GhostDisplay/releases/latest) | Quraşdırıcı (admin lazım deyil): Start menyusu, masaüstü qısayolu, avtostart, Uninstall |
| [Ghost-Display-Tuner-1.2.0-portable.exe](https://github.com/knownns/GhostDisplay/releases/latest) | Quraşdırmasız, birbaşa işləyir |
| [SHA256SUMS.txt](https://github.com/knownns/GhostDisplay/releases/latest) | Faylların düzgünlüyünü yoxlamaq üçün |

İmzalanmayıb — Windows "Windows protected your PC" desə: **More info → Run anyway**.

## Funksiyalar

**Ekran**
- 5 sürüşkən, dərhal tətbiq olunur: rəng canlılığı (NVIDIA NVAPI), qara dərinliyi (gamma 0.80–1.50), kontrast, rəng temperaturu, parlaqlıq
- 7 preset: OLED, OLED Max, Oyun, Kino, İş / Kod, Foto (dəqiq rəng), Gecə
- Kalibrasiya: 6 tam ekran test (qara/ağ səviyyəsi, boz balansı, gamma 2.2, rəng zolaqları, tam qara) — test açıq ikən W/S, A/D, Z/X ilə canlı tənzimləmə

- **Əvvəl / Sonra** düyməsi: basılı saxlayanda standart ekranı göstərir — fərqi dərhal görürsünüz
- **Öz presetləriniz**: istənilən ayarı adla yadda saxlayın; preset düymələrində, tray menyusunda və proqram qaydalarında görünür

**Monitor**
- Fiziki parlaqlıq (noutbuk ekranının arxa işığı, WMI)
- Yenilənmə tezliyi bir kliklə (məs. 60 / 165 Hz)
- Batareya avtomatikası: batareyada seçilən tezlik və preset (məs. 60 Hz + Gecə), şarjda ən yüksək tezlik və əsas görünüş
- Ekran məlumatı: GPU, çözünürlük/Hz, enerji mənbəyi, NVIDIA/gamma vəziyyəti

**Avtomatik**
- Proqrama görə preset: `cs2.exe` açılanda **Oyun**, `vlc.exe` → **Kino**, `Code.exe` → **İş / Kod** … (siyahı redaktə olunur, "Son açılan proqramı götür" düyməsi)
- Gecə rejimi: seçilən saatlarda (məs. 23:00–07:00) avtomatik **Gecə** preseti
- Prioritet: proqram qaydası → batareya → gecə rejimi → əsas görünüş

**Avtomatik düzəlişlər (Diaqnostika)**
| Yoxlama | Düzəliş |
|---|---|
| NVIDIA rəng canlılığı əlçatandır? | Armoury Crate-i açır (GPU Mode → Ultimate) |
| Gamma diapazonu (GdiIcmGammaRange) | Bir kliklə qoyur (UAC) |
| Köhnə `Ekran-OLED.ps1` tapşırığı | Silir (başlanğıcda avtomatik) |
| Windows Gecə işığı açıqdır? | Ayarı açır |
| Qaranlıq rejim | Bir kliklə aktiv edir |
| Avtostart | Bir kliklə aktiv edir |

Başlanğıcda problem tapılsa, tray bildirişi göstərilir.

**Ayarlar**
- Windows ilə gizli başlama (`--tray`), daimi tətbiq (oyun/drayver sıfırlasa 8 s-də geri qaytarır), qısayollar, çıxanda ekranı standarta qaytarma, zavod ayarları
- Ayarların ixracı/idxalı (`.ini`), öz presetlərinin idarəsi

**Qısayollar**: `Ctrl+Alt+1…7` presetlər · `Ctrl+Alt+0` fasilə (standart ekran) aç/bağla

| | |
|---|---|
| ![Monitor](Documentation/monitor.png) | ![Avtomatik](Documentation/avtomatik.png) |
| ![Ayarlar](Documentation/ayarlar.png) | ![Diaqnostika](Documentation/diaqnostika.png) |

![Kalibrasiya](Documentation/kalibrasiya.png)

## Tələblər
- Windows 10/11 x64, .NET Framework 4.8 (Windows-da hazırdır)
- NVIDIA drayveri; ekran NVIDIA-ya qoşulu olmalıdır (ASUS: Armoury Crate → GPU Mode → **Ultimate**)

## Faylların yeri
- Proqram: `%LOCALAPPDATA%\Programs\Ghost Display Tuner\`
- Ayarlar və jurnal: `%APPDATA%\GhostDisplay\settings.ini`, `log.txt` (silinəndə saxlanılır)

## İnterfeys
Bütün elementlər (sürüşkənlər, açarlar, düymələr) proqramın özü tərəfindən çəkilir və ekranın miqyasına (100–300 % DPI) uyğunlaşır — yazılar üst-üstə düşmür. Pəncərə ekrana sığmasa, bölmələr sürüşdürülür.

## Build
`Source/build.sh` — Mono `mcs` (+ System.Management) (C# 6, .NET Framework 4.5 hədəfi, x64) + NSIS. Nəticə `Installer/` qovluğuna yazılır (repoda saxlanılmır — hazır fayllar **Releases** bölməsindədir).

## Məhdudiyyətlər
- IPS ekran əsl OLED qarası verə bilməz (arxa işıq); proqram mümkün olan ən dərin qaranı verir.
- Bəzi exclusive-fullscreen oyunlar gamma cədvəlini sıfırlayır — "Daim tətbiq et" bunu 8 s ərzində bərpa edir.
