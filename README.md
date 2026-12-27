# Fosfor

[![CI](https://github.com/07enesavci/fosfor/actions/workflows/ci.yml/badge.svg)](https://github.com/07enesavci/fosfor/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/github/license/07enesavci/fosfor)](LICENSE)
[![Release](https://img.shields.io/github/v/release/07enesavci/fosfor?sort=semver)](https://github.com/07enesavci/fosfor/releases)

Ekranın üstüne çizer, bastığın tuşları ve tıkladığın yerleri gösterir. Ders anlatan, sunum yapan ve video çekenler için.

<img src="docs/fosfor.png" width="392" alt="Fosfor penceresi"> <br>
<img src="docs/araclar.png" width="720" alt="Çizim araç çubuğu: kalem, fosforlu kalem, çizgi, ok, kutu, daire, silgi, renkler">

## İndirme

[**Fosfor.exe**](../../releases/latest/download/Fosfor.exe) dosyasını indir ve çift tıkla. Kurulum yok, tek dosya. Kaldırmak için dosyayı ve `%AppData%\Fosfor` klasörünü sil.

Exe imzalı değildir. Windows ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir: **Ek bilgi**, sonra **Yine de çalıştır**. Bazı antivirüsler de uyarabilir; nedeni aşağıda, Gizlilik bölümünde.

## Çizim

`Ctrl + F11` çizimi açar. Aynı kısayol fareye döner; çizimler ekranda kalır, sen programı kullanırsın.

| Tuş | İş |
|---|---|
| `1` – `7` | Kalem, fosforlu kalem, çizgi, ok, kutu, daire, silgi |
| `Shift` | Düz çizgi, kare, tam daire |
| Fare tekerleği | Kalınlık |
| `Ctrl + Z`, `Ctrl + Y` | Geri al, yinele |
| `Delete` | Hepsini sil |
| `Esc` | Çizimleri sil ve kapat |

Saat düğmesi açıkken her çizim 3 saniye sonra kendiliğinden kaybolur.

## Tuşlar ve tıklamalar

`Ctrl + Shift + F11` tuş göstermeyi açar.

- **Yalnız kısayollar:** `Ctrl + C`, `F5`, `Esc` gibi tuşlar görünür. Yazdığın harfler görünmez.
- **Bütün tuşlar:** yazdığın her harf görünür. **Şifre yazmadan önce kapat.**

Program her açılışta tuş gösterme kapalı başlar.

## Gizlilik

Tuşları göstermek için Windows'un giriş kancası kullanılır (`src/Fosfor/Native/InputWatcher.cs`). Tuşlar yalnızca ekrana yazılır; saklanmaz, gönderilmez. İki anahtar da kapalıyken hiçbir şey dinlenmez. Bazı antivirüsler bu tür programlara uyarı verebilir.

Yönetici izni ve internet gerekmez. Ayarlar `%AppData%\Fosfor` klasöründedir.

## Bilinen sınırlar

- Yönetici olarak çalışan bir program öndeyken tuşlar ve tıklamalar görünmez.
- Özel tam ekran (exclusive fullscreen) oyunların üstüne çizilemez.

## Derleme

Windows ve .NET SDK 9 veya üstü gerekir. Program .NET Framework 4.8 kullanır; Windows 10 (1903+) ve 11'de hazır gelir.

```
dotnet build Fosfor.sln -c Release
dotnet test Fosfor.sln -c Release
```

Exe `src/Fosfor/bin/Release/net48` klasörüne yazılır. `Category=Desktop` testleri birkaç saniye pencere açar. Gerçek klavye ve fare isteyenler oturum kilitliyken atlanır.
