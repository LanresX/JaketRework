# Инструкция по загрузке на Thunderstore

## ✅ Готово к загрузке!

Все файлы собраны в папке: `ThunderstorePackage`

**Размер пакета:** 9.8 MB

## Содержимое пакета

- 🔧 **JaketRework.dll** - основной файл мода (366 KB)
- 📦 **assets.bundle** - ассеты (9.5 MB)
- 🖼️ **icon.png** - иконка мода
- 📋 **manifest.json** - метаданные
- 📖 **README.md** - описание
- 📝 **CHANGELOG.md** - список изменений
- 🌐 **9 языковых файлов** (.properties)

## Шаги для загрузки на Thunderstore

### 1. Создать ZIP архив

**Windows (через проводник):**
1. Откройте папку проекта
2. Найдите папку `ThunderstorePackage`
3. Щелкните правой кнопкой на папке
4. Выберите "Отправить" → "Сжатая ZIP-папка"
5. Переименуйте в `JaketRework-2.1.0.zip`

**Или через PowerShell:**
```powershell
Compress-Archive -Path ThunderstorePackage\* -DestinationPath JaketRework-2.1.0.zip -Force
```

### 2. Зайти на Thunderstore

1. Перейдите на https://thunderstore.io/
2. Войдите в аккаунт (или создайте новый)
3. Перейдите в раздел ULTRAKILL: https://thunderstore.io/c/ultrakill/

### 3. Загрузить пакет

1. Нажмите "Upload" в верхнем меню
2. Выберите категорию: **ULTRAKILL**
3. Заполните форму:

**Package name:** JaketRework

**Version:** 2.1.0

**Description (краткое):**
```
Multiplayer mod for ULTRAKILL - Updated for latest version by LanresX
```

**Full description (полное):**
```markdown
# JaketRework

Multiplayer mod for ULTRAKILL with multiple gamemodes, from cooperative campaign to arena-like versus.

**This is a reworked version of the original Jaket mod, updated for compatibility with the latest ULTRAKILL version by LanresX.**

## Features
- Integration with Steam (lobbies, invites, rich presence)
- Multiple gamemodes (Versus, Arms Race, and more coming)
- Full synchronization of players, enemies, bosses, and items
- Chat and emote system
- Customization options
- Translation into 9 languages

## Installation
1. Install BepInEx 5.4.21 or higher
2. Extract all files to `ULTRAKILL/BepInEx/plugins/JaketRework/`
3. Launch the game

## Requirements
- ULTRAKILL (latest version)
- BepInEx 5.4.21+

## Links
- **GitHub:** https://github.com/LanresX/JaketRework
- **Original Jaket:** https://github.com/xzxADIxzx/Join-and-kill-em-together
- **Discord:** https://discord.gg/USpt3hCBgn

## Credits
- **Original Author:** xzxADIxzx
- **Updated by:** LanresX
- **Contributors:** Sowler, Fumboy, Rey Hunter, Ardub, Kekson1a, Atlas
- **Translators:** Poyozito, Fraku, Theoyeah, Doomguy, Fenicemaster, sSAR, Becon, NotPhobos, Repenkos, Sowler
```

**Categories (выберите):**
- Mods
- Multiplayer

**Dependencies:**
- BepInEx-BepInExPack_ULTRAKILL (5.4.21 or higher)

**Website URL:**
```
https://github.com/LanresX/JaketRework
```

**Upload file:**
- Выберите `JaketRework-2.1.0.zip`

4. Нажмите "Submit"

### 4. После загрузки

1. Проверьте что страница мода отображается корректно
2. Протестируйте установку через mod manager (R2modman)
3. Поделитесь ссылкой в Discord сообществе

## Важные заметки

### Версионирование
- Текущая версия: **2.1.0**
- При следующем обновлении увеличьте версию в:
  - `manifest.json`
  - `Jaket.csproj`
  - `src/Jaket/Version.cs`

### Зависимости
Убедитесь что указали правильную версию BepInEx:
- Минимум: 5.4.21
- Рекомендуется: 5.4.23.4

### Совместимость
- ULTRAKILL Unity 2022.3.29
- .NET Standard 2.1

## Обновление мода

Для следующих версий:

1. Обновите версию в файлах (см. выше)
2. Обновите CHANGELOG.md
3. Пересоберите проект: `dotnet build -c Release`
4. Скопируйте файлы в ThunderstorePackage
5. Создайте новый ZIP
6. Загрузите на Thunderstore как новую версию

## Troubleshooting

**Проблема:** ZIP слишком большой (>25 MB)
**Решение:** Thunderstore принимает до 25 MB, наш пакет 9.8 MB - всё ОК

**Проблема:** Ошибка при загрузке
**Решение:** Убедитесь что:
- ZIP содержит файлы в корне (не в подпапке)
- manifest.json корректен
- icon.png размером 256x256

**Проблема:** Мод не работает после установки
**Решение:** Проверьте:
- BepInEx установлен и работает
- Версия ULTRAKILL актуальная
- Все файлы скопированы

## Контакты

**Автор обновления:** LanresX  
**GitHub:** https://github.com/LanresX  
**Репозиторий:** https://github.com/LanresX/JaketRework

**Оригинальный автор:** xzxADIxzx  
**Discord:** https://discord.gg/USpt3hCBgn

---

**Версия:** 2.1.0  
**Дата:** 05.03.2026  
**Статус:** Готово к загрузке ✅
