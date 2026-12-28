# Network Map (Мрежова карта)

**Network Map** is a free Windows program that finds the devices on your local network by itself and shows what is connected to what — by cable, Wi-Fi or as a virtual machine.

*Български — по-долу.*

## Features
- **Automatic discovery**: no setup, no lists to fill in. Works on any home or office network; each network gets its own profile.
- **Connection tree**: which device is behind which switch, router or access point.
- **Wi-Fi details**: access point, network name and signal of each device (MikroTik, Asus and SNMP devices, with your own login).
- **History and notifications**: new devices, outages, weak signal — in Windows and, if you set it up, by Telegram, e-mail or webhook.
- **Names**: from the devices themselves, from Excel/CSV or from Home Assistant.
- In 21 languages: English, Bulgarian, German, French, Spanish, Italian, Portuguese (Portugal and Brazil), Dutch, Polish, Czech, Hungarian, Romanian, Russian, Greek, Turkish, Swedish, Japanese, Korean, Chinese (Simplified) and Indonesian. Everything stays on your computer; passwords are encrypted with Windows (DPAPI).
- No telemetry, no ads. The program contacts maxasoft.app only to check for a new version (once a day, can be turned off; sends only the program name and version). Updates are installed only with a valid MaxaSoft signature. Telegram, e-mail, webhook and Home Assistant are used only if you set them up.

Scan only networks you own or are allowed to check.

## Download
Signed installer: [Releases](../../releases) and [maxasoft.app](https://maxasoft.app/). Requires Windows 10/11 x64 and the free [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).

## Build
Requirements: .NET SDK 10, Inno Setup 6.

```powershell
dotnet test tests\MrezhovaKarta.Tests
powershell -ExecutionPolicy Bypass -File tools\build-release.ps1        # unsigned
powershell -ExecutionPolicy Bypass -File tools\build-release.ps1 -Sign  # signed (maintainer only)
```

`MrezhovaKarta.exe --demo` shows a made-up network and scans nothing.

## License
MIT — see [LICENSE](LICENSE). `data/manuf.gz` (MAC address vendors) is the list published by the [Wireshark](https://www.wireshark.org/) project from the IEEE registry; it is not covered by the MIT license.

Published by **MaxaSoft**.

---

## Български
**Мрежова карта** е безплатна програма за Windows, която сама открива устройствата в локалната мрежа и показва кое към какво е свързано – с кабел, по Wi-Fi или като виртуална машина. Пази история на прекъсванията и известява за нови устройства. Всичко остава на вашия компютър, без телеметрия. Към maxasoft.app се свързва само за да провери за нова версия (веднъж на ден, може да се изключи; изпраща само името и версията си). Проверявайте само мрежи, които са ваши или за които имате разрешение. Подписаният инсталатор е в [Releases](../../releases) и на [maxasoft.app](https://maxasoft.app/).
