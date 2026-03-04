# Переименование мода: Jaket → JaketRework

## ✅ Выполнено

Мод успешно переименован из **Jaket** в **JaketRework** по запросу разработчика игры.

## Изменённые файлы

### 1. Код плагина (src/Jaket/Plugin.cs)
- **BepInPlugin ID:** `xzxADIxzx.Jaket` → `xzxADIxzx.JaketRework`
- **Имя плагина:** `"Jaket"` → `"JaketRework"`
- **Логи инициализации:**
  - `"[INIT] Jaket bootloader has been created"` → `"[INIT] JaketRework bootloader has been created"`
  - `"[INIT] Jaket has been initialized"` → `"[INIT] JaketRework has been initialized"`

### 2. Конфигурация проекта (Jaket.csproj)
- **AssemblyName:** `Jaket` → `JaketRework`
- **Выходной файл:** `Jaket.dll` → `JaketRework.dll`

### 3. Манифест (manifest.json)
- **name:** `"Jaket"` → `"JaketRework"`

### 4. Документация
- **README.md:** Добавлена заметка о том, что это reworked версия
- **BUILD.md:** Обновлены все упоминания Jaket на JaketRework
- **TESTING-INSTRUCTIONS.md:** Обновлены пути и названия

### 5. Тестовые скрипты
- **test-mod-loading.ps1:** Обновлены пути и проверки для JaketRework

## Новая структура установки

### Расположение файлов
```
C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\BepInEx\plugins\JaketRework\
├── JaketRework.dll (389,120 bytes)
├── assets.bundle (9,808,218 bytes)
├── icon.png (7,227 bytes)
├── manifest.json (273 bytes)
└── *.properties (9 языковых файлов)
```

### Старая папка
Старая папка `BepInEx\plugins\Jaket\` может быть удалена, чтобы избежать конфликтов.

## Проверка установки

Выполнено:
- ✅ Проект пересобран с новым названием
- ✅ Создана папка `JaketRework` в plugins
- ✅ Все файлы скопированы в новую папку
- ✅ Проверена целостность установки

## Что изменится для пользователей

### В BepInEx логах
Вместо:
```
Loading [Jaket 2.1.0]
[INIT] Jaket bootloader has been created
[INIT] Jaket has been initialized
```

Теперь будет:
```
Loading [JaketRework 2.1.0]
[INIT] JaketRework bootloader has been created
[INIT] JaketRework has been initialized
```

### Папка установки
- **Старая:** `BepInEx/plugins/Jaket/`
- **Новая:** `BepInEx/plugins/JaketRework/`

### Имя DLL
- **Старое:** `Jaket.dll`
- **Новое:** `JaketRework.dll`

## Совместимость

### BepInEx Plugin ID
Изменён с `xzxADIxzx.Jaket` на `xzxADIxzx.JaketRework`. Это означает:
- BepInEx будет видеть это как **новый плагин**
- Старая версия Jaket и JaketRework могут конфликтовать, если установлены одновременно
- **Рекомендация:** Удалить старую папку `Jaket` перед установкой `JaketRework`

### Сохранения и настройки
Namespace кода остался `Jaket`, поэтому:
- Внутренняя логика не изменилась
- Совместимость с сохранениями должна сохраниться
- Настройки могут потребовать переноса (зависит от того, как BepInEx хранит конфиги)

## Следующие шаги

### Для тестирования
1. Удалить старую папку `Jaket` (опционально, но рекомендуется):
   ```powershell
   Remove-Item "C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\BepInEx\plugins\Jaket" -Recurse -Force
   ```

2. Запустить ULTRAKILL

3. Проверить логи BepInEx на наличие:
   - `Loading [JaketRework 2.1.0]`
   - `[INIT] JaketRework bootloader has been created`
   - `[INIT] JaketRework has been initialized`

4. Запустить тест:
   ```powershell
   .\test-mod-loading.ps1
   ```

### Для публикации
1. Обновить описание на Thunderstore
2. Указать что это reworked версия
3. Добавить инструкции по миграции со старой версии
4. Обновить ссылки в README на новый репозиторий

## Технические детали

### Сборка
```bash
dotnet clean
dotnet build -c Debug
```

Результат:
```
bin/Debug/netstandard2.1/JaketRework.dll
```

### Версия
Версия осталась **2.1.0** (можно обновить при необходимости)

### Зависимости
Все зависимости остались без изменений:
- BepInEx 5.4.21+
- Unity 2022.3.29
- ULTRAKILL (latest)

## Примечания

- Namespace в коде остался `Jaket` для минимизации изменений
- Все внутренние классы и логика не изменились
- Изменилось только внешнее имя плагина и выходной файл
- Это позволяет избежать конфликтов с оригинальным Jaket

---

**Дата переименования:** 05.03.2026  
**Версия:** 2.1.0  
**Статус:** Готово к тестированию ✅
