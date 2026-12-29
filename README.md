<p align="center">
  <img src="docs/logo.png" width="560" alt="Sonic Pico Park Mod Manager">
</p>

<p align="center">
  <img src="docs/ai-disclosure.svg" alt="AI WAS USED">
</p>

## English

Native **C++17 / `libnx` / `SDL2`** port of [SmileyWorld's Sonic Pico Park Mod Manager](https://github.com/SmileyWorld/Sonic-Pico-Park-Mod-Manager) for modded **Nintendo Switch** consoles running **Atmosphere (LayeredFS)**.

Built with AI assistance (Gemini) on top of the original open-source architecture by SmileyWorld.

### Installation & Usage
1. Download `SppModManager.nro` from the [Releases](https://github.com/Chelix2014/Sonic-Pico-Park-Mod-Manager-Switch-Port/releases) page and place it into `sdmc:/switch/` on your Switch SD card.
2. Launch **Sonic Pico Park Mod Manager** via Homebrew Launcher (Album). On first launch, it automatically creates `sdmc:/mods/SonicPicoPark/_base/`.
3. Copy the original unpatched `resources.assets.resS` from your *SONIC PICO PARK* (`0100A1A029580000`) RomFS dump (`romfs/Data/resources.assets.resS`) into `sdmc:/mods/SonicPicoPark/_base/`.
4. Place mod folders (containing `mod.json` and `*.spp`, identical to the PC version) into `sdmc:/mods/SonicPicoPark/`.

### Controls
* **D-Pad Up / Down:** Select mod
* **A:** Toggle mod enabled / disabled
* **X:** Apply enabled mods to LayeredFS (`sdmc:/atmosphere/contents/0100A1A029580000/romfs/Data/`)
* **Y:** Switch Light / Dark theme
* **L / R:** Switch language (`RU` / `EN`)
* **+ (Plus):** Launch *SONIC PICO PARK* (`0100A1A029580000`)
* **B:** Exit

---

## Русский

Нативный порт [Sonic Pico Park Mod Manager](https://github.com/SmileyWorld/Sonic-Pico-Park-Mod-Manager) от SmileyWorld для прошитой **Nintendo Switch** (**Atmosphere / LayeredFS**), написанный на **C++17 / `libnx` / `SDL2`**.

Собрано с помощью ИИ (Gemini) на базе открытого исходного кода оригинала от SmileyWorld.

### Установка и запуск
1. Скачай `SppModManager.nro` со страницы [Releases](https://github.com/Chelix2014/Sonic-Pico-Park-Mod-Manager-Switch-Port/releases) и закинь в папку `sdmc:/switch/` на SD-карте Switch.
2. Запусти **Sonic Pico Park Mod Manager** через Homebrew Launcher («Альбом»). При первом запуске программа сама создаст папку `sdmc:/mods/SonicPicoPark/_base/`.
3. Положи оригинальный (непатченный) файл `resources.assets.resS` из дампа RomFS игры *SONIC PICO PARK* (`0100A1A029580000/romfs/Data/resources.assets.resS`) в `sdmc:/mods/SonicPicoPark/_base/`.
4. Закинь папки с модами (внутри `mod.json` и `*.spp`, как в ПК-версии) в `sdmc:/mods/SonicPicoPark/`.

### Управление
* **Крестовина Вверх / Вниз:** Выбор мода
* **A:** Включить / выключить мод
* **X:** Применить выбранные моды в LayeredFS (`sdmc:/atmosphere/contents/0100A1A029580000/romfs/Data/`)
* **Y:** Переключить тему (`Light` / `Dark`)
* **L / R:** Переключить язык (`RU` / `EN`)
* **+ (Plus):** Запустить *SONIC PICO PARK* (`0100A1A029580000`)
* **B:** Выход

