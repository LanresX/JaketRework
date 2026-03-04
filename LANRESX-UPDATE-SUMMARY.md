# LanresX Update Summary

## ✅ Выполнено

### 1. Добавлена информация о LanresX

**Обновлённые файлы:**
- `README.md` - добавлена информация об авторе обновления
- `manifest.json` - обновлён URL на новый репозиторий
- `BUILD.md` - обновлены ссылки на репозиторий

**Новый GitHub:** https://github.com/LanresX/JaketRework

### 2. Добавлено приветственное сообщение при загрузке уровня

**Что добавлено:**
- Приветственное сообщение отображается при входе на любой уровень (кроме главного меню)
- Сообщение показывается в HUD после загрузки уровня
- Можно отключить в настройках

**Текст сообщения:**

**English:**
```
Welcome to JaketRework!
Updated to the latest ULTRAKILL version by LanresX
GitHub: https://github.com/LanresX
```

**Russian:**
```
Добро пожаловать в JaketRework!
Обновлено для последней версии ULTRAKILL от LanresX
GitHub: https://github.com/LanresX
```

**Изменённые файлы:**
- `assets/bundles/english.properties` - добавлено сообщение `welcome.developer`
- `assets/bundles/russian.properties` - добавлено сообщение `welcome.developer`
- `src/Jaket/World/World.cs` - добавлен код для отображения сообщения
- `src/Jaket/UI/Dialogs/Settings.cs` - добавлена настройка `SkipWelcomeMessage`

### 3. Добавлена настройка для отключения приветствия

**Новая настройка:**
- `Settings.SkipWelcomeMessage` - позволяет отключить приветственное сообщение
- Сохраняется в `jaket.skip-welcome-message` в PrefsManager
- По умолчанию: `false` (сообщение показывается)

**Как работает:**
```csharp
if (Scene != "Main Menu" && !Settings.SkipWelcomeMessage)
{
    Assets.Bundle.Hud2NS("welcome.developer");
}
```

### 4. Создана инструкция по привязке к GitHub

**Файл:** `GIT-SETUP.md`

**Содержит:**
- Пошаговую инструкцию по привязке проекта к GitHub
- Команды для настройки remote
- Рекомендации по .gitignore
- Полезные Git команды
- Структуру коммитов

**Основные команды:**
```bash
# Добавить remote
git remote add origin https://github.com/LanresX/JaketRework.git

# Отправить код
git branch -M main
git push -u origin main
```

## Технические детали

### Локализация

Приветственное сообщение добавлено в языковые файлы:
- `english.properties` - английская версия
- `russian.properties` - русская версия

Другие языки можно добавить позже по аналогии.

### Код приветствия

Добавлен обработчик события `Events.OnLoad` в `World.cs`:

```csharp
Events.OnLoad += () =>
{
    if (Scene != "Main Menu" && !Settings.SkipWelcomeMessage)
    {
        Assets.Bundle.Hud2NS("welcome.developer");
    }
};
```

Метод `Hud2NS` (Hud to Next Scene) отображает сообщение после загрузки сцены.

### Настройка

Добавлено свойство в `Settings.cs`:

```csharp
public static bool SkipWelcomeMessage
{
    get => pm.GetBool("jaket.skip-welcome-message", false);
    set => pm.SetBool("jaket.skip-welcome-message", value);
}
```

## Обновлённые документы

### README.md
- Добавлена информация о LanresX
- Обновлён URL репозитория
- Добавлена ссылка на GitHub

### manifest.json
- Обновлён `website_url` на новый репозиторий

### BUILD.md
- Обновлены инструкции по клонированию
- Обновлены ссылки на репозиторий

## Сборка и установка

### Сборка
```bash
dotnet build -c Debug
```

**Результат:**
- `bin/Debug/netstandard2.1/JaketRework.dll` (389 KB)

### Установка
Файлы скопированы в:
```
C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\BepInEx\plugins\JaketRework\
├── JaketRework.dll (обновлён)
├── *.properties (обновлены)
└── manifest.json (обновлён)
```

## Тестирование

### Как проверить приветственное сообщение:

1. Запустите ULTRAKILL
2. Загрузите любой уровень (не главное меню)
3. После загрузки должно появиться сообщение в HUD:
   ```
   Welcome to JaketRework!
   Updated to the latest ULTRAKILL version by LanresX
   GitHub: https://github.com/LanresX
   ```

### Как отключить сообщение:

В будущем можно добавить переключатель в настройки мода, или вручную через:
```csharp
Settings.SkipWelcomeMessage = true;
```

## Следующие шаги

### 1. Привязать к GitHub
Следуйте инструкциям в `GIT-SETUP.md`:
```bash
git remote add origin https://github.com/LanresX/JaketRework.git
git branch -M main
git push -u origin main
```

### 2. Создать Release на GitHub
- Tag: `v2.1.0`
- Title: `JaketRework v2.1.0 - Initial Release`
- Description: Updated Jaket mod for latest ULTRAKILL version
- Прикрепить файлы:
  - JaketRework.dll
  - assets.bundle
  - icon.png
  - manifest.json
  - *.properties

### 3. Обновить описание репозитория
- Название: JaketRework
- Описание: Multiplayer mod for ULTRAKILL - Updated for latest version by LanresX
- Topics: ultrakill, multiplayer, mod, bepinex, unity, jaket

### 4. Добавить другие языки (опционально)
Можно добавить приветственное сообщение в другие языковые файлы:
- `brazilianportuguese.properties`
- `filipino.properties`
- `french.properties`
- `german.properties`
- `italian.properties`
- `polish.properties`
- `spanish.properties`
- `ukrainian.properties`

Формат:
```properties
welcome.developer = [green]Welcome to JaketRework!\n[16][light]Updated to the latest ULTRAKILL version by [orange]LanresX[]\n[16][light]GitHub: [cyan]https://github.com/LanresX[]
```

## Файлы проекта

### Новые файлы:
- `GIT-SETUP.md` - инструкция по привязке к GitHub
- `LANRESX-UPDATE-SUMMARY.md` - этот файл

### Изменённые файлы:
- `README.md` - информация о LanresX
- `manifest.json` - новый URL
- `BUILD.md` - обновлённые ссылки
- `assets/bundles/english.properties` - приветственное сообщение
- `assets/bundles/russian.properties` - приветственное сообщение
- `src/Jaket/World/World.cs` - код приветствия
- `src/Jaket/UI/Dialogs/Settings.cs` - настройка отключения

## Контакты

**Автор обновления:** LanresX  
**GitHub:** https://github.com/LanresX  
**Репозиторий:** https://github.com/LanresX/JaketRework

**Оригинальный автор:** xzxADIxzx  
**Оригинальный репозиторий:** https://github.com/xzxADIxzx/Join-and-kill-em-together

---

**Версия:** 2.1.0  
**Дата обновления:** 05.03.2026  
**Статус:** Готово к публикации ✅
