<p align="center">
  <a href="README.md"><img src="https://img.shields.io/badge/Language-English-blue?style=for-the-badge" alt="English"></a>
  <a href="README.ru.md"><img src="https://img.shields.io/badge/Язык-Русский-red?style=for-the-badge" alt="Русский"></a>
</p>

<p align="center">
  <a href="https://discord.gg/USpt3hCBgn"><img src="https://img.shields.io/badge/discord-server-5865F2?style=for-the-badge&logoColor=white&logo=discord" alt="Discord"></a>
  <a href="https://github.com/LanresX/JaketRework"><img src="https://img.shields.io/github/stars/LanresX/JaketRework?style=for-the-badge&color=FF77CC" alt="Stars"></a>
  <a href="https://github.com/LanresX/JaketRework/blob/main/LICENSE"><img src="https://img.shields.io/github/license/LanresX/JaketRework?style=for-the-badge" alt="License"></a>
  <a href="https://github.com/LanresX/JaketRework/releases"><img src="https://img.shields.io/badge/version-2.1.6-blue?style=for-the-badge" alt="Version"></a>
  <a href="https://boosty.to/lanres"><img src="https://img.shields.io/badge/support-boosty-orange?style=for-the-badge" alt="Boosty"></a>
</p>

<div align="center">
  <img src="assets/icon.png" alt="JaketRework Logo" width="180"/>

  # JaketRework

  Мультиплеерный мод для ULTRAKILL.
  Поддерживает [LanresX](https://github.com/LanresX). Основан на [Jaket](https://github.com/xzxADIxzx/Join-and-kill-em-together) от xzxADIxzx.

  [Установка](#установка) · [Подключение](#как-подключиться-друг-к-другу) · [Управление](#управление) · [Сборка](#сборка-из-исходников) · [Изменения](#список-изменений)
</div>

---

## О моде

JaketRework адаптирует оригинальный мультиплеерный мод Jaket под актуальную версию ULTRAKILL (`Unity 2022.3.29f1`). В моде есть Steam-лобби, кооперативная кампания, PvP-режимы и синхронизация игроков, боя, предметов, врагов, дверей и алтарей.

Сетевая часть переведена на игру Spacewar (чтобы можно было поиграть с пиратки). У всех игроков должен быть запущен Steam и установлена одинаковая версия мода.

## Установка

### Способ 1: Thunderstore Mod Manager / r2modman (рекомендуется)

1. Убедитесь, что в профиле ULTRAKILL установлен **BepInExPack**.
2. Если раньше стояла обычная версия Jaket или старый JaketRework, удалите или отключите её.
3. Скачайте свежий архив из [Releases](https://github.com/LanresX/JaketRework/releases) (`JaketRework-2.1.6.zip`).
4. В менеджере модов перейдите в **Settings → Profile → Import local mod** и выберите архив.
5. Запустите Steam, затем нажмите **Start modded**.

### Способ 2: Ручная установка (без менеджера модов)

1. Установите **BepInEx 5 (x64, версия 5.4.21 или выше)** из [BepInEx Releases](https://github.com/BepInEx/BepInEx/releases): распакуйте в папку `ULTRAKILL`, один раз запустите игру и закройте.
2. Удалите старый `JaketRework.dll`, если он лежал прямо в `BepInEx\plugins\`, и удалите старую папку `Jaket`, если она осталась.
3. Создайте папку `ULTRAKILL\BepInEx\plugins\JaketRework\`.
4. Распакуйте туда всё содержимое архива — рядом с `JaketRework.dll` обязательно должны лежать `assets.bundle` и папка `bundles\`:

```text
ULTRAKILL\
└── BepInEx\
    └── plugins\
        └── JaketRework\
            ├── JaketRework.dll
            ├── assets.bundle
            ├── icon.png
            ├── manifest.json
            ├── README.md
            └── bundles\
                ├── english.properties
                ├── russian.properties
                └── ... (9 файлов локализации)
```

5. Запустите Steam, затем откройте игру **напрямую через `ULTRAKILL.exe`**, а не кнопкой «Играть» в Steam.

### Проверка установки

После запуска в `ULTRAKILL\BepInEx\LogOutput.log` должны появиться строки:

```text
Loading [JaketRework 2.1.6]
[INIT] JaketRework has been initialized
```

В главном меню нажмите **F1**, чтобы открыть вкладку лобби. После загрузки уровня в чате появится приветственное сообщение.

## Как подключиться друг к другу

1. Перед запуском игры откройте Steam на каждом ПК.
2. **Хост:**
   - Откройте вкладку лобби (**F1**) и нажмите **Create a Lobby**.
   - Выберите **Public** или **Friends Only**, либо скопируйте код / отправьте приглашение через Steam.
3. **Друг:**
   - Подключитесь через **Browse Public Lobbies**, **Join by Code** или приглашение в Steam.
   - Клиент автоматически загрузит текущий уровень хоста.

## Решение проблем

- **В Steam отображается ULTRAKILL вместо Spacewar:** запускайте игру напрямую через `ULTRAKILL.exe` или через **Start modded** в менеджере модов, а не кнопкой «Играть» в Steam.
- **Вместо текста везде `OH NO`:** рядом с `JaketRework.dll` отсутствует папка `bundles\` с `.properties`-файлами.
- **Мод не загружается:** проверьте установку BepInEx 5 x64 и ошибки в `ULTRAKILL\BepInEx\LogOutput.log`.
- **Вылеты при запуске или подключении:** удалите старую папку `Jaket` и проверьте, что у всех игроков установлена версия `2.1.6`.
- **Баг-репорт по сети:** приложите свежий лог из `ULTRAKILL\BepInEx\plugins\JaketRework\logs\` (в него пишутся события `[LOBY]`, `[NET]`, `[SERVER]`, `[CLIENT]` и `[STEAM-NET]`).

## Управление

| Клавиша | Действие |
|---------|----------|
| **F1** | Вкладка лобби |
| **F2** | Список игроков |
| **F3** | Настройки |
| **Enter** | Чат |
| `/` | Команда чата (`/help` покажет список) |

## Что есть в моде

- **Steam-лобби и P2P:** публичные, приватные и лобби для друзей, приглашения Steam, вход по коду, браузер лобби и Rich Presence.
- **Режимы и команды:** до 5 команд, кооперативная кампания, Versus, Arena, Arms Race, Paint the World, Hide and Seek, Boss Rush и Hardcore.
- **Взаимодействие:** чат, колесо эмоций, метки на карте, индикаторы союзников, пользовательские PNG/JPEG-спреи (до 512 КБ с проверкой размеров), SAM TTS (`/tts`) и косметика.
- **Синхронизация мира и боя:** движение, оружие, цвета, руки, крюк, анимации, хитсканы, снаряды (гвозди, пилы, ракеты, ядра, отвёртка), монеты, предметы (черепа, факелы, рыбы, плюши), враги, волны Cyber Grind, двери (`DoorSync`), алтари (`AltarSync`) и кастомные уровни AngryLevelLoader.
- **Языки:** 9 встроенных `.properties`-файлов (английский, русский, украинский, польский, итальянский, немецкий, французский, филиппинский, бразильский португальский). Недостающие ключи и испанский язык автоматически берутся из английского файла.

## Совместимость

| Компонент | Версия | Примечание |
|-----------|--------|------------|
| JaketRework | `2.1.6` | Текущий релиз |
| ULTRAKILL | Последняя | Unity `2022.3.29f1` |
| BepInEx | `5.4.21+` | Проверено на `5.4.23.4` (x64) |
| Unity | `2022.3.29f1` | Версия движка |

## Сборка из исходников

Нужны **.NET SDK 8.0+**, **Git**, **ULTRAKILL** (Steam) и **BepInEx 5.4.21+**.

1. Склонируйте репозиторий:
   ```bash
   git clone https://github.com/LanresX/JaketRework.git
   cd JaketRework
   ```
2. Укажите путь к игре в `Path.props` через прямые слеши:
   ```xml
   <GamePath>C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL</GamePath>
   ```
3. Соберите Release:
   ```bash
   dotnet build Jaket.csproj -c Release
   ```
4. Скопируйте `bin/Release/netstandard2.1/JaketRework.dll`, `assets/assets.bundle`, `assets/icon.png`, `manifest.json`, `README.md` и `assets/bundles/` в `ULTRAKILL/BepInEx/plugins/JaketRework/`.

## Список изменений

### 2.1.6 (2026-12-25)

#### Исправления
- Исправлено появление Deathcatcher на клиенте без защитного корпуса в Cyber Grind.
- Защитный корпус теперь открывается одновременно с хостом и сразу пропадает после уничтожения Deathcatcher.
- Хост больше не отклоняет уничтожение открытого Deathcatcher от клиента и не переспавнивает его обратно.

### 2.1.5 (2026-12-23)

#### Что нового
- Добавлена синхронизация Spawner Arm для хоста и клиентов: спавн врагов, предметов, инструментов, строительных блоков, воды, удаление объектов и догрузка уже поставленных объектов для тех, кто зашёл позже.
- Обновиться до 2.1.5 нужно всем игрокам в лобби (добавлен новый сетевой пакет).

#### Исправления
- Исправлен спавн Gutterman и Guttertank на клиенте и убраны остатки контейнеров Deathcatcher после волны.
- Исправлена синхронизация Deathcatcher и внешний вид воскрешённых им врагов — на клиенте они теперь выглядят как в обычной игре.
- Убраны фейковые эффекты телепортации у Power и Mindflayer на клиенте.

### 2.1.4 (2026-12-22)

#### Исправления
- Исправлена проблема в Cyber Grind, когда у хоста оставались живые враги, невидимые и неуязвимые для клиентов.
- Пропавшие или преждевременно убитые на клиенте враги теперь автоматически восстанавливаются, если у хоста они ещё живы.
- Смена волны больше не удаляет и не скрывает навсегда врагов, которые всё ещё живы у хоста, а при перезапуске Cyber Grind границы волн корректно сбрасываются.
- Клиент теперь повторно запрашивает арену кибергринда, если новая волна пришла раньше её номера.
- Поднят лимит спавна врагов на волну в Cyber Grind.

### 2.1.3 (2026-12-21)

#### Что нового
- Синхронизируются волны в Cyber Grind от хоста: одна и та же сетка арены, те же враги и те же баффы здоровья/скорости.
- При возрождении на новой волне в Cyber Grind теперь нормально закрывается режим спектатора.
- Обновиться до 2.1.3 нужно всем игрокам в лобби (изменился сетевой формат).

#### Исправления
- Исправлены двойные и тройные спавны врагов, когда враг умирал или взрывался раньше времени.
- Убран откат HP врага вверх сразу после попадания клиента.
- Убийства от клиента больше не игнорируются для идолов, сталкеров и паноптикума на низком HP.
- Убран автобан клиентов за подбор предметов на уровнях (черепа, факелы и т. д.) — оставлен только лимит на спам.
- Исправлен вылет в анимации удара другого игрока и добавлены проверки для игроков и респавна.
- Убрано ложное предупреждение о несовместимости с PluginConfigurator и HandPaint.

### 2.1.2 (2026-12-20)
- Добавлены `EnemySync`, `DoorSync`, `AltarSync`, `P2PConnection`, `SpacewarPatch` и `AngryCompat`.
- Добавлена проверка границ в `Reader`/`Writer`, защита от перехвата чужих сущностей, лимиты буферов и проверка заголовков PNG/JPEG до декодирования спреев.
- Асинхронные коллбэки Addressables и Steam-лобби перенесены в главный поток Unity; `Events.Tasks` и `Log` сделаны потокобезопасными.
- Исправлены ошибки в снарядах, игроках, монетах, предметах, хитсканах, ближнем бое PvP, `Gameflow` и `World` (включая деление на ноль в `HealOnKill` и учёт хоста в Arms Race).
- Исправлены дублирующиеся ключи `gameconfig.briefs.No7` в итальянской, польской и украинской локализациях, очищены битые строки формата в немецкой и добавлен английский fallback в `Bundle.Load()`.
- Исправлены переназначение клавиш, управление привилегиями, поиск по лобби, границы и очистка аудио в SAM TTS.
- Проверка обновлений переведена на `LanresX/JaketRework`, `Version.DEBUG` выключен.

### 2.1.1
- Исправлено ложное срабатывание проверки несовместимых модов (игнорируются системные плагины BepInEx).
- Добавлены проверки на `null` в `Server.Update` и `Client.Update`.

### 2.1.0 (2026-03-05)
- Мод обновлён под Unity `2022.3.29f1` и актуальные API ULTRAKILL.
- Проект переименован в JaketRework под поддержкой LanresX.

## Авторы и переводы

- **Поддержка JaketRework:** [LanresX](https://github.com/LanresX) (Discord: `@lanres2`)
- **Автор оригинального Jaket:** [xzxADIxzx](https://github.com/xzxADIxzx)
- **Участники оригинала:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas
- **Переводчики:** Poyozito (португальский), Fraku (филиппинский), Theoyeah (французский), Doomguy (немецкий), Fenicemaster и sSAR (итальянский), Becon (польский), xzxADIxzx (русский), NotPhobos (испанский), Repenkos и Sowler (украинский)

## Ссылки и поддержка

- **GitHub:** https://github.com/LanresX/JaketRework
- **Issues и обсуждения:** [Issues](https://github.com/LanresX/JaketRework/issues) · [Discussions](https://github.com/LanresX/JaketRework/discussions)
- **Discord:** https://discord.gg/USpt3hCBgn
- **Поддержать LanresX:** [Boosty](https://boosty.to/lanres)
- **Поддержать автора оригинального Jaket:** [Buy Me a Coffee](https://buymeacoffee.com/adithedev) · [PayPal](https://www.paypal.com/donate/?hosted_button_id=7CW4FQWVBHQVS)
- **Оригинальный репозиторий:** https://github.com/xzxADIxzx/Join-and-kill-em-together

## Лицензия

MIT License. Подробности в [LICENSE](LICENSE).
