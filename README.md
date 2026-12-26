<p align="center">
  <img src="docs/logo.png" width="560" alt="Sonic Pico Park Mod Manager">
</p>

<p align="center">
  <img src="docs/ai-disclosure.svg">
</p>

**English**

I used ChatGPT and Codex to build this mod manager. I want to say that up front because I understand why low-effort AI-generated projects frustrate people.

I couldn’t find a mod manager for Sonic Pico Park, so I decided to try making one. I don’t have much coding experience, and AI helped me get the tool working.

Thanks for understanding.

**Русский**

Данный менеджер был создан с помощью ChatGPT и Codex.
Хочу сказать об этом сразу, потому что прекрасно понимаю, что людей раздражают проекты с некачественным использованием ИИ.

Я не нашёл в открытом доступе менеджер модов для Sonic Pico Park и решил попробовать сделать свой. У меня мало опыта в программировании, и ИИ помог мне довести программу до рабочего состояния.

Спасибо за понимание.

# Sonic Pico Park Mod Manager

**v0.1 · Sonic Pico Park 1.0.2 · Windows x64 · C# / Avalonia UI**

[Build from source / Сборка из исходников](DEVELOPMENT.md)

## English

Import mods from a folder or ZIP archive, change textures and character names, and launch the game from the manager. Mods are distributed separately.

1. Close the game. If another manager has applied mods, restore the original files with that manager first.
2. Run `SppModManager.exe`. Check the game folder in **Settings**.
3. Choose **Import mod** or drag a ZIP archive or mod folder onto the window. Check the mods you want to enable.
4. Click **Apply**, then **Launch game**.

Right-click a mod to view its details, edit its metadata, open its folder, export a ZIP or delete it. Importing another mod with the same name replaces the existing folder.

To restore the game, close it, clear all checkboxes and click **Apply**. Keep the `SppModManager Backups` folder in the game directory. It contains the original files.

## Русский

Менеджер позволяет менять текстуры и имена персонажей, управлять модами и запускать игру. Моды распространяются отдельно.

1. Закройте игру. Если вы применяли моды в другом менеджере, сначала восстановите через него оригинальные файлы.
2. Запустите `SppModManager.exe`. В настройках проверьте путь к игре.
3. Нажмите **Импорт мода** или перетащите ZIP-архив либо папку мода в окно. Отметьте нужные моды.
4. Нажмите **Применить**, затем **Запустить игру**.

Щёлкните по моду правой кнопкой мыши, чтобы посмотреть сведения, отредактировать данные, открыть папку, экспортировать ZIP или удалить мод. При импорте мода с тем же названием менеджер заменяет его папку.

Чтобы восстановить игру, закройте её, снимите все галочки и нажмите **Применить**. Сохраните папку `SppModManager Backups` в каталоге игры. В ней лежат оригинальные файлы.
