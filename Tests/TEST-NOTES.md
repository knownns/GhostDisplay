# Test qeydləri — 1.2.0

| Test | Mühit | Nəticə |
|---|---|---|
| Kompilyasiya (mcs x64, 0 xəta, 0 xəbərdarlıq) | Ubuntu 24.04 / Mono 6.8 | ✅ |
| 4 bölmənin açılması, presetlər, sürüşkənlər, qayda siyahısı, gecə saatları, `settings.ini` yazılması | Mono WinForms + Xvfb | ✅ (Documentation/*.png) |
| Diaqnostika siyahısı və düzəliş düymələri göstərilir | Mono WinForms + Xvfb | ✅ |
| Kalibrasiya: 6 test, klaviatura | Mono WinForms + Xvfb | ✅ |
| NSIS quraşdırıcının yığılması | makensis 3.09 | ✅ |
| 5 bölmə 100 % və 150 % miqyasda — yazılar üst-üstə düşmür | Mono WinForms + Xvfb (`GHOST_UI_SCALE`) | ✅ |
| "Preset kimi saxla" → yeni düymə + `UserPreset.*` ayarda | Mono WinForms + Xvfb | ✅ |
| 1.1.0 Windows-da: `NVIDIA: OK`, `Gamma: OK` | İstifadəçinin kompüteri | ✅ (1.2.0 eyni nüvəni istifadə edir) |
| Monitor: WMI parlaqlıq, Hz dəyişmə, batareya avtomatikası | Windows 11 | ⏳ istifadəçi tərəfindən |
| NVAPI vibrance + gamma ramp (eyni çağırışlar PowerShell skriptində) | İstifadəçinin kompüteri (RTX 5060) | ✅ `vibrance=OK gamma=OK` |
| Proqramın özünün Windows-da tam yoxlanışı (qısayollar, avtomatik keçid, UAC düzəlişləri) | Windows 11 | ⏳ istifadəçi tərəfindən |

Linux-da NVAPI/GDI olmadığı üçün status sətrində xəbərdarlıq və qısayolların qeydiyyatsızlığı gözləniləndir.
