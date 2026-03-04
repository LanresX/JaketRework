# Requirements Document

## Introduction

Этот документ описывает требования для обновления мода Jaket (мультиплеер для ULTRAKILL) на последнюю версию игры. Мод использует BepInEx и зависит от игровых библиотек, которые могут измениться между версиями. Необходимо обеспечить совместимость с новой версией игры, обновив зависимости и исправив возможные проблемы совместимости API.

## Glossary

- **Jaket**: Мультиплеерный мод для игры ULTRAKILL
- **ULTRAKILL**: Игра, для которой разрабатывается мод
- **BepInEx**: Фреймворк для модификации Unity игр
- **Managed Assembly**: Скомпилированные .NET библиотеки игры
- **Unity Version**: Версия движка Unity, на котором работает игра
- **Assembly-CSharp**: Основная игровая библиотека с игровой логикой
- **Mod System**: Система мода, включающая все компоненты Jaket
- **Game Dependencies**: Зависимости от игровых библиотек в папке Managed
- **BepInEx Core**: Основные библиотеки BepInEx в папке core

## Requirements

### Requirement 1

**User Story:** Как разработчик мода, я хочу обновить ссылки на зависимости игры, чтобы мод компилировался с новой версией ULTRAKILL

#### Acceptance Criteria

1. WHEN the project is configured THEN the Mod System SHALL reference the correct path to game dependencies at `C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\ULTRAKILL_Data\Managed`
2. WHEN the project is configured THEN the Mod System SHALL reference the correct path to BepInEx dependencies at `C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL\BepInEx\core`
3. WHEN the project references Unity modules THEN the Mod System SHALL use the Unity version matching the current ULTRAKILL installation
4. WHEN the project references game assemblies THEN the Mod System SHALL include all required managed assemblies from the Managed folder
5. WHEN the Path.props file is updated THEN the Mod System SHALL use the correct GamePath for the Steam installation

### Requirement 2

**User Story:** Как разработчик мода, я хочу проверить совместимость существующего кода с новой версией игры, чтобы выявить breaking changes в API

#### Acceptance Criteria

1. WHEN the project is compiled THEN the Mod System SHALL report any missing types or methods from game assemblies
2. WHEN the project is compiled THEN the Mod System SHALL report any type signature mismatches
3. WHEN compilation errors are found THEN the Mod System SHALL provide clear diagnostic information about incompatibilities
4. WHEN the code uses deprecated APIs THEN the Mod System SHALL identify these usages for potential updates

### Requirement 3

**User Story:** Как разработчик мода, я хочу исправить проблемы совместимости в коде, чтобы мод работал с новой версией игры

#### Acceptance Criteria

1. WHEN API breaking changes are detected THEN the Mod System SHALL be updated to use the new API signatures
2. WHEN game types are renamed or moved THEN the Mod System SHALL update all references to these types
3. WHEN game methods change signatures THEN the Mod System SHALL update all method calls to match new signatures
4. WHEN new required dependencies are identified THEN the Mod System SHALL add them to the project references
5. WHEN obsolete code patterns are found THEN the Mod System SHALL refactor them to use current best practices

### Requirement 4

**User Story:** Как разработчик мода, я хочу протестировать обновленный мод, чтобы убедиться что основная функциональность работает

#### Acceptance Criteria

1. WHEN the mod is compiled THEN the Mod System SHALL produce a valid Jaket.dll without errors
2. WHEN the mod is loaded by BepInEx THEN the Mod System SHALL initialize without exceptions
3. WHEN the game starts with the mod THEN the Mod System SHALL not cause crashes or critical errors
4. WHEN multiplayer features are accessed THEN the Mod System SHALL maintain core functionality

### Requirement 5

**User Story:** Как пользователь мода, я хочу иметь документацию по установке обновленной версии, чтобы правильно установить мод

#### Acceptance Criteria

1. WHEN installation instructions are provided THEN the Mod System SHALL document the correct BepInEx version requirement
2. WHEN installation instructions are provided THEN the Mod System SHALL document the correct ULTRAKILL version compatibility
3. WHEN build instructions are provided THEN the Mod System SHALL document the updated Path.props configuration
4. WHEN version information is updated THEN the Mod System SHALL reflect the new version in manifest.json and project files
