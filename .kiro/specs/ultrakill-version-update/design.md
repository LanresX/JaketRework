# Design Document

## Overview

Этот документ описывает дизайн процесса обновления мода Jaket для работы с последней версией ULTRAKILL. Мод представляет собой BepInEx плагин, который добавляет мультиплеер функциональность в игру. Обновление включает в себя:

1. Обновление конфигурации путей к зависимостям
2. Проверку версии Unity и игровых библиотек
3. Выявление и исправление несовместимостей API
4. Валидацию работоспособности мода
5. Обновление документации и метаданных

Основная сложность заключается в том, что игровые API могут измениться между версиями, и необходимо обеспечить обратную совместимость или адаптировать код к новым изменениям.

## Architecture

### Компоненты системы

1. **Build Configuration Layer**
   - Path.props - конфигурация путей к зависимостям
   - Jaket.csproj - файл проекта с ссылками на библиотеки
   - Управление версиями Unity и BepInEx

2. **Dependency Resolution Layer**
   - Ссылки на Managed assemblies (Assembly-CSharp, Unity модули)
   - Ссылки на BepInEx Core
   - Ссылки на Steamworks и другие внешние библиотеки

3. **Compatibility Validation Layer**
   - Компиляция проекта
   - Анализ ошибок и предупреждений
   - Выявление breaking changes

4. **Code Adaptation Layer**
   - Исправление несовместимостей типов
   - Обновление сигнатур методов
   - Рефакторинг устаревшего кода

5. **Testing & Validation Layer**
   - Проверка загрузки мода
   - Валидация основной функциональности
   - Тестирование в игре

### Workflow

```
[Обновление Path.props] 
    ↓
[Обновление версии Unity в .csproj]
    ↓
[Попытка компиляции]
    ↓
[Анализ ошибок] → [Есть ошибки?] → Да → [Исправление кода] → [Попытка компиляции]
    ↓ Нет
[Тестирование загрузки]
    ↓
[Валидация функциональности]
    ↓
[Обновление документации]
```

## Components and Interfaces

### 1. Path Configuration Component

**Ответственность:** Управление путями к зависимостям игры

**Интерфейс:**
```xml
<PropertyGroup>
  <GamePath>C:/Program Files (x86)/Steam/steamapps/common/ULTRAKILL</GamePath>
  <ManagedPath>$(GamePath)/ULTRAKILL_Data/Managed</ManagedPath>
  <BepInExCorePath>$(GamePath)/BepInEx/core</BepInExCorePath>
</PropertyGroup>
```

**Входные данные:**
- Путь к установке Steam
- Путь к игре ULTRAKILL

**Выходные данные:**
- Настроенные пути для MSBuild

### 2. Project Configuration Component

**Ответственность:** Управление ссылками на зависимости и версиями

**Интерфейс:**
```xml
<ItemGroup>
  <PackageReference Include="UnityEngine.Modules" Version="[версия]" />
  <Reference Include="$(ManagedPath)/Assembly-CSharp.dll" />
  <!-- другие ссылки -->
</ItemGroup>
```

**Входные данные:**
- Версия Unity из игры
- Список требуемых managed assemblies

**Выходные данные:**
- Настроенный .csproj файл

### 3. Compilation Validator

**Ответственность:** Проверка компиляции и выявление ошибок

**Процесс:**
1. Запуск `dotnet build`
2. Сбор ошибок компиляции
3. Категоризация ошибок:
   - Отсутствующие типы
   - Несовместимые сигнатуры методов
   - Устаревшие API
   - Другие ошибки

**Выходные данные:**
- Список ошибок с категориями
- Рекомендации по исправлению

### 4. Code Adapter

**Ответственность:** Исправление несовместимостей в коде

**Стратегии адаптации:**

1. **Type Resolution**
   - Поиск переименованных типов
   - Обновление using директив
   - Обновление полных имен типов

2. **Method Signature Updates**
   - Обновление параметров методов
   - Обновление возвращаемых типов
   - Добавление/удаление параметров

3. **API Migration**
   - Замена устаревших API на новые
   - Рефакторинг паттернов использования
   - Обновление обработки событий

### 5. Runtime Validator

**Ответственность:** Проверка работоспособности мода в игре

**Проверки:**
1. Загрузка BepInEx
2. Инициализация плагина
3. Загрузка ассетов
4. Инициализация сетевых компонентов
5. Базовая функциональность UI

## Data Models

### Unity Version Info
```csharp
public class UnityVersionInfo
{
    public string Version { get; set; }        // e.g., "2022.3.29"
    public string MajorMinor { get; set; }     // e.g., "2022.3"
    public bool IsCompatible { get; set; }
}
```

### Compilation Error
```csharp
public class CompilationError
{
    public string FilePath { get; set; }
    public int LineNumber { get; set; }
    public string ErrorCode { get; set; }
    public string Message { get; set; }
    public ErrorCategory Category { get; set; }
}

public enum ErrorCategory
{
    MissingType,
    MethodSignature,
    DeprecatedAPI,
    Other
}
```

### Dependency Reference
```csharp
public class DependencyReference
{
    public string Name { get; set; }
    public string Path { get; set; }
    public bool Exists { get; set; }
    public string Version { get; set; }
}
```

## Correctness Properties

*A property is a characteristic or behavior that should hold true across all valid executions of a system-essentially, a formal statement about what the system should do. Properties serve as the bridge between human-readable specifications and machine-verifiable correctness guarantees.*


Property 1: Unity version consistency
*For any* ULTRAKILL installation, the Unity version referenced in the .csproj file should match the Unity version used by the game
**Validates: Requirements 1.3**

Property 2: Required assemblies completeness
*For any* set of required managed assemblies, all of them should be present in the project references
**Validates: Requirements 1.4**

Property 3: Missing type detection
*For any* compilation attempt, if types are missing from game assemblies, the compiler should report CS0246 or similar type-not-found errors
**Validates: Requirements 2.1**

Property 4: Signature mismatch detection
*For any* compilation attempt, if method signatures don't match, the compiler should report CS1503 or similar argument mismatch errors
**Validates: Requirements 2.2**

Property 5: Deprecated API detection
*For any* code using obsolete APIs, the compiler should report CS0618 warnings for obsolete members
**Validates: Requirements 2.4**

Property 6: Successful compilation produces output
*For any* valid source code state, successful compilation should produce a Jaket.dll file in the output directory
**Validates: Requirements 4.1**

Property 7: Version consistency across files
*For any* version number, it should be identical in manifest.json, Jaket.csproj, and Version.cs
**Validates: Requirements 5.4**

## Error Handling

### Compilation Errors

1. **Missing Dependencies**
   - Ошибка: Не найдены файлы .dll в Managed или BepInEx/core
   - Обработка: Проверить пути в Path.props, убедиться что игра установлена
   - Сообщение: "Cannot find game dependencies at [path]. Please verify your ULTRAKILL installation."

2. **Type Not Found (CS0246)**
   - Ошибка: Тип из игровой библиотеки не найден
   - Обработка: Проверить, был ли тип переименован или перемещен в новой версии
   - Действие: Найти новое расположение типа и обновить using/namespace

3. **Method Signature Mismatch (CS1503, CS1501)**
   - Ошибка: Сигнатура метода изменилась
   - Обработка: Проверить новую сигнатуру метода в документации или через декомпиляцию
   - Действие: Обновить вызовы метода с правильными параметрами

4. **Obsolete API (CS0618)**
   - Ошибка: Используется устаревший API
   - Обработка: Найти рекомендуемую замену в сообщении компилятора
   - Действие: Заменить устаревший API на новый

5. **Unity Version Mismatch**
   - Ошибка: Версия UnityEngine.Modules не соответствует версии игры
   - Обработка: Определить версию Unity из игры
   - Действие: Обновить PackageReference в .csproj

### Runtime Errors

1. **BepInEx Load Failure**
   - Ошибка: Мод не загружается в BepInEx
   - Обработка: Проверить LogOutput.log в BepInEx
   - Возможные причины: Неправильная версия BepInEx, отсутствующие зависимости

2. **Plugin Initialization Exception**
   - Ошибка: Исключение при инициализации плагина
   - Обработка: Проверить stack trace в логах
   - Действие: Исправить код, вызывающий исключение

3. **Asset Loading Failure**
   - Ошибка: Не удается загрузить assets.bundle
   - Обработка: Проверить наличие файла assets.bundle
   - Действие: Убедиться что ассеты скопированы в папку плагина

## Testing Strategy

### Unit Testing

Для этого проекта unit тесты будут ограничены, так как большая часть функциональности зависит от игровых библиотек и runtime окружения. Однако мы можем протестировать:

1. **Configuration Validation Tests**
   - Проверка что Path.props содержит корректные пути
   - Проверка что все требуемые файлы существуют по указанным путям
   - Проверка что .csproj содержит все необходимые ссылки

2. **Version Consistency Tests**
   - Проверка что версия в manifest.json совпадает с Version.cs
   - Проверка что версия в .csproj совпадает с другими файлами

### Property-Based Testing

Property-based тесты не применимы к этому проекту, так как мы работаем с конкретной конфигурацией и конкретными версиями библиотек, а не с генерируемыми данными.

### Integration Testing

1. **Compilation Test**
   - Запустить `dotnet build` и проверить exit code
   - Проверить что Jaket.dll создан
   - Проверить что нет ошибок компиляции

2. **Runtime Loading Test**
   - Скопировать мод в папку BepInEx/plugins
   - Запустить игру
   - Проверить логи BepInEx на наличие сообщений об успешной загрузке
   - Проверить что нет исключений при инициализации

3. **Basic Functionality Test**
   - Запустить игру с модом
   - Открыть главное меню
   - Проверить что UI элементы мода присутствуют
   - Попытаться создать лобби
   - Проверить что нет критических ошибок

### Manual Testing Checklist

После успешной компиляции и загрузки, необходимо вручную протестировать:

- [ ] Создание лобби
- [ ] Присоединение к лобби
- [ ] Синхронизация игроков
- [ ] Чат
- [ ] Эмоции
- [ ] Синхронизация врагов
- [ ] Синхронизация оружия
- [ ] Cyber Grind режим
- [ ] Различные игровые режимы

## Implementation Notes

### Определение версии Unity

Версию Unity можно определить несколькими способами:

1. **Из файла globalgamemanagers**
   - Путь: `ULTRAKILL_Data/globalgamemanagers`
   - Содержит строку с версией Unity

2. **Из UnityPlayer.dll**
   - Путь: `UnityPlayer.dll`
   - Версия в метаданных файла

3. **Из логов игры**
   - Запустить игру и проверить Player.log
   - Первые строки содержат версию Unity

### Обновление зависимостей

Порядок обновления:

1. Обновить Path.props с правильным путем к игре
2. Определить версию Unity из игры
3. Обновить PackageReference для UnityEngine.Modules
4. Попытаться скомпилировать
5. Исправить ошибки компиляции
6. Повторить шаги 4-5 до успешной компиляции
7. Протестировать в игре

### Общие проблемы и решения

1. **Изменения в Steam API**
   - Facepunch.Steamworks может требовать обновления
   - Проверить совместимость версии

2. **Изменения в Unity UI**
   - Unity.TextMeshPro и UnityEngine.UI могут иметь breaking changes
   - Проверить документацию Unity для миграции

3. **Изменения в игровой логике**
   - Assembly-CSharp содержит всю игровую логику
   - Наиболее вероятный источник breaking changes
   - Требует тщательного анализа и тестирования

## Dependencies

### External Dependencies

- .NET SDK 8.0 или выше
- BepInEx 5.4.21
- Unity 2022.3.x (точная версия зависит от игры)
- Steamworks API (Facepunch.Steamworks)

### Game Dependencies

- Assembly-CSharp.dll - основная игровая логика
- Facepunch.Steamworks.Win64.dll - Steam интеграция
- plog.dll - логирование
- Unity.Addressables.dll - система ассетов
- Unity.ResourceManager.dll - управление ресурсами
- Unity.TextMeshPro.dll - текстовый рендеринг
- UnityEngine.UI.dll - UI система
- UnityUIExtensions.dll - расширения UI

### Build Dependencies

- MSBuild или dotnet CLI
- Git (для клонирования репозитория)

## Deployment

После успешной компиляции и тестирования:

1. Собрать все необходимые файлы:
   - Jaket.dll
   - assets.bundle
   - icon.png
   - *.properties файлы
   - manifest.json

2. Создать архив для Thunderstore:
   - Структура: все файлы в корне архива
   - Формат: .zip

3. Обновить версию в:
   - manifest.json
   - Jaket.csproj
   - Version.cs

4. Создать release на GitHub с changelog

5. Опубликовать на Thunderstore

## Future Considerations

1. **Автоматизация проверки версий**
   - Скрипт для автоматического определения версии Unity
   - Автоматическое обновление .csproj

2. **CI/CD Pipeline**
   - Автоматическая компиляция при коммитах
   - Автоматическое тестирование
   - Автоматическая публикация релизов

3. **Compatibility Layer**
   - Абстракция для работы с разными версиями игры
   - Динамическое определение доступных API

4. **Regression Testing**
   - Набор автоматических тестов для проверки основной функциональности
   - Предотвращение регрессий при обновлениях
