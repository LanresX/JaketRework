# Привязка проекта к GitHub репозиторию

## Текущий статус
Проект готов к привязке к новому репозиторию: https://github.com/LanresX/JaketRework

## Шаги для привязки

### 1. Проверить текущий remote (если есть)
```bash
git remote -v
```

Если видите старый репозиторий (xzxADIxzx), нужно его удалить:
```bash
git remote remove origin
```

### 2. Добавить новый remote
```bash
git remote add origin https://github.com/LanresX/JaketRework.git
```

### 3. Проверить что remote добавлен
```bash
git remote -v
```

Должно показать:
```
origin  https://github.com/LanresX/JaketRework.git (fetch)
origin  https://github.com/LanresX/JaketRework.git (push)
```

### 4. Создать первый коммит (если ещё не создан)
```bash
git add .
git commit -m "Initial commit: JaketRework - Updated for latest ULTRAKILL version"
```

### 5. Отправить код на GitHub
```bash
git branch -M main
git push -u origin main
```

## Альтернативный способ (если репозиторий уже существует на GitHub)

Если вы уже создали репозиторий на GitHub и хотите загрузить туда код:

```bash
# Инициализировать git (если ещё не инициализирован)
git init

# Добавить все файлы
git add .

# Создать коммит
git commit -m "Initial commit: JaketRework - Updated for latest ULTRAKILL version"

# Добавить remote
git remote add origin https://github.com/LanresX/JaketRework.git

# Отправить на GitHub
git branch -M main
git push -u origin main
```

## Что делать если есть конфликты

Если GitHub репозиторий уже содержит файлы (например, README.md или LICENSE), нужно сначала получить их:

```bash
# Получить файлы с GitHub
git pull origin main --allow-unrelated-histories

# Решить конфликты (если есть)
# Отредактируйте файлы с конфликтами

# Добавить изменения
git add .

# Создать merge commit
git commit -m "Merge with GitHub repository"

# Отправить на GitHub
git push origin main
```

## Файлы которые нужно добавить в .gitignore

Создайте файл `.gitignore` если его нет:

```gitignore
# Build output
bin/
obj/
*.dll
*.pdb
*.exe

# User-specific files
*.user
*.suo
*.userosscache
*.sln.docstates

# Test results
[Tt]est[Rr]esult*/
[Bb]uild[Ll]og.*

# Visual Studio cache/options
.vs/
.vscode/

# ReSharper
_ReSharper*/
*.[Rr]e[Ss]harper
*.DotSettings.user

# JetBrains Rider
.idea/
*.sln.iml

# Temporary files
*.tmp
*.temp
*.log

# OS files
.DS_Store
Thumbs.db

# Summary files (optional - можно удалить если не нужны)
task-*.md
*-summary.md
*-report.md
```

## После успешной привязки

1. Обновите описание репозитория на GitHub:
   - Название: JaketRework
   - Описание: Multiplayer mod for ULTRAKILL - Updated for latest version
   - Topics: ultrakill, multiplayer, mod, bepinex, unity

2. Добавьте README.md (уже есть в проекте)

3. Добавьте LICENSE (если нужно)

4. Создайте Release:
   - Tag: v2.1.0
   - Title: JaketRework v2.1.0 - Initial Release
   - Description: Updated Jaket mod for latest ULTRAKILL version

## Полезные команды Git

```bash
# Проверить статус
git status

# Посмотреть изменения
git diff

# Добавить конкретные файлы
git add <file>

# Создать коммит
git commit -m "Описание изменений"

# Отправить на GitHub
git push

# Получить изменения с GitHub
git pull

# Посмотреть историю
git log

# Создать новую ветку
git checkout -b feature-name

# Переключиться на ветку
git checkout main
```

## Структура коммитов (рекомендации)

Используйте понятные сообщения коммитов:

```bash
# Хорошие примеры:
git commit -m "Add welcome message on level load"
git commit -m "Fix compilation errors for Unity 2022.3.29"
git commit -m "Update README with LanresX information"
git commit -m "Rename mod from Jaket to JaketRework"

# Плохие примеры:
git commit -m "fix"
git commit -m "update"
git commit -m "changes"
```

## Проверка перед push

Перед отправкой на GitHub убедитесь:

- [ ] Проект компилируется без ошибок
- [ ] Все важные файлы добавлены
- [ ] .gitignore настроен правильно
- [ ] Нет чувствительных данных (пароли, ключи API)
- [ ] README.md актуален
- [ ] Версия в manifest.json правильная

---

**Репозиторий:** https://github.com/LanresX/JaketRework  
**Автор обновления:** LanresX  
**Оригинальный автор:** xzxADIxzx
