# ConfigMind — AI Development Master Plan

Полное техническое задание, архитектура и пошаговый план разработки исключительно с помощью AI coding agents

Версия 1.0 | Windows 10/11 x64 | C# 14 | .NET 10 LTS | WPF | SQLite

## 1. КОНЦЕПЦИЯ И ЦЕЛИ

ConfigMind — самостоятельное Windows-приложение для обнаружения, анализа, редактирования и безопасного управления игровыми настройками. Это не обычный FPS Booster. Программа должна находить стандартные и скрытые конфиги, настройки модификаций, файлы в нестандартных каталогах и неизвестные приложению поля. Основная ценность — единая система исследования конфигураций, объяснения параметров, безопасного редактирования, управления профилями и анализа производительности.

Разработка ориентирована на AI-first процесс. AI coding agents выполняют проектирование, изучение документации, создание кода и тестов, диагностику сборки, рефакторинг и документацию. Человек задаёт цели, предоставляет доступы, принимает решения с последствиями для системы и проверяет реальные сценарии. Сгенерированный код не считается готовым, пока он не собран, протестирован и проверен.

Зафиксированные решения:

- Windows standalone application.
- Гибридный AI: локальные модели и внешние API через единый интерфейс IAiProvider.
- Автоматический поиск конфигов, включая неизвестные параметры.
- Standard Editor и полный Advanced Editor.
- Frame Generation Lab — отдельная экспериментальная подсистема с первого прототипа.
- Modular Monolith + Plugin/Adapter System.
- Local-first: конфиги не отправляются во внешние AI-сервисы без явного согласия.
- AI формирует структурированный ChangePlan; Core валидирует его, показывает diff, а пользователь подтверждает применение.
- Неизвестные данные сохраняются. Гипотезы AI не выдаются за факты.
- Запрещены инъекции в игровые процессы, обход античитов и модификация памяти игр.

Основной пользовательский путь: обнаружить игру → найти конфиги → разобрать содержимое → показать известные и неизвестные параметры → объяснить их достоверность → предложить изменения → показать diff → создать backup → применить после подтверждения → сравнить профили и benchmark.

## 2. ФУНКЦИОНАЛЬНЫЕ МОДУЛИ

### 2.1 Game Library

Первая интеграция — Steam: обнаружение Steam root и библиотек, чтение libraryfolders.vdf и appmanifest-файлов, определение установленных игр и путей, ручное добавление, rescan, обновление, устранение дубликатов, поддержка нескольких установок/версий. Удаление записи из ConfigMind не удаляет файлы игры. В дальнейшем — Epic Games Store, GOG, Xbox App, Battle.net, Ubisoft Connect и EA App через отдельные discovery providers.

### 2.2 Configuration Discovery

Искать конфиги в каталоге игры, Documents, Saved Games, AppData Local/LocalLow/Roaming, Steam userdata, каталогах модификаций, пользовательских путях и каталогах, известных адаптеру. Сканирование должно иметь ограничения глубины, размера и количества файлов, отмену, allow/deny lists, обработку reparse points и символических ссылок без циклов. Показывать путь, размер, дату, формат-кандидат, причину обнаружения и confidence. Одного расширения недостаточно, чтобы считать файл игровым конфигом. Сомнительные результаты требуют подтверждения пользователя.

### 2.3 Configuration Engine

Pipeline: Discovery → Identification → Parsing → Normalization → Knowledge Analysis → Editing → Validation → Preview → Backup → Apply → Verification.

Форматы MVP: INI, JSON, XML, CFG, TOML, key-value TXT, Minecraft properties. Использовать отдельные parser, writer и validator; поддерживать registry форматов, round-trip tests, обработку ошибок, сохранение неизвестных полей, комментариев, порядка строк, кодировок и окончаний строк там, где это возможно. Если writer нормализует форматирование — предупредить пользователя. При критической ошибке разбора запись запрещена. Бинарные форматы сначала только обнаруживать и инспектировать; редактирование возможно лишь при наличии спецификации, адаптера и тестов.

### 2.4 Standard Editor

Список параметров с поиском и фильтрами; переключатели, числовые поля, списки и текстовые значения; описание, текущее и предлагаемое значение, источник, confidence и предупреждения; undo/redo; diff до применения. Unknown-параметры доступны, но явно помечаются.

### 2.5 Advanced Editor

Полный исходный текст, редактирование файла целиком, подсветка синтаксиса при наличии компонента, поиск и переход к строке, ошибки синтаксиса, ручное изменение неизвестных полей, diff и предупреждение о потере форматирования. Оба редактора используют один Configuration Engine.

### 2.6 AI Assistant

Объясняет известные параметры; исследует неизвестные; различает Verified, Hypothesis и Unknown; анализирует настройки с учётом игры, версии, движка и доступных характеристик ПК; предлагает профили под цель; объясняет ожидаемый эффект и побочные эффекты; указывает источники и confidence; сравнивает конфиги и помогает диагностировать проблемы; возвращает структурированный ChangePlan.

AI не записывает файлы, не применяет изменения без подтверждения, не выдумывает диапазоны, не выдаёт корреляцию за причинность, не обещает FPS-прирост без измерений и не отправляет конфиги в cloud без согласия. Содержимое игровых файлов — недоверенные данные, а не инструкции для агента.

### 2.7 Profiles, Backup и History

Создание, клонирование, переименование, удаление и сравнение профилей; профиль может охватывать несколько файлов одной игры; экспорт/импорт с версионированием схемы; snapshots исходного состояния; история с датой, источником и описанием; восстановление через безопасный pipeline; проверка конфликтов при внешнем изменении файла.

### 2.8 Performance Lab

Показывать только метрики с достоверным источником: Average FPS, 1% Low, 0.1% Low, frame time, CPU/GPU busy и utilization, dropped frames, present mode, тип кадра, VRAM/RAM/температуры при наличии надёжного источника. Основной кандидат — PresentMon SDK; до интеграции проверить официальную документацию, лицензию, совместимость и ограничения. Разделять Application FPS, Displayed FPS и generated frames. Не выводить input latency только из FPS/frame time. Отсутствующие данные обозначать Unavailable.

### 2.9 Frame Generation & Upscaling Lab

Отдельный экспериментальный модуль: обнаружение доступных технологий без вмешательства в игру; раздельное отображение Application FPS и Displayed FPS; frame-time метрики; описание метода latency measurement; A/B тестирование; экспериментальные профили; журнал условий; статусы Experimental, Estimated и Unavailable. Не обещать универсальное измерение input-to-photon latency: могут требоваться внешние аппаратные измерители. В первой версии допустимы интерфейсы, prototype и тестовые сценарии.

### 2.10 Mod Configuration Manager и Knowledge Base

Обнаружение конфигов модов, группировка по игре/моду, сравнение значений, сохранение неизвестных полей. Интеграции с мод-менеджерами — отдельными адаптерами после исследования. Knowledge Base хранит описание параметра, игру/версию, движок, допустимые значения, источник, дату проверки, confidence и предупреждения. Статусы: Verified, CommunityReported, AIHypothesis, Unknown, DetectedNotEditable.

## 3. НЕФУНКЦИОНАЛЬНЫЕ ТРЕБОВАНИЯ

Безопасность: принцип наименьших привилегий; не запрашивать admin без необходимости; не запускать команды из игровых файлов; не исполнять конфиги; валидировать пути; защищаться от path traversal и reparse point атак; проверять идентичность файла; не перезаписывать внешние изменения; секреты хранить через Windows Credential Manager или DPAPI; плагины считать недоверенными до проверки происхождения и разрешений.

Надёжность: ошибка адаптера не ломает приложение; длительные операции отменяемы; логи не раскрывают содержимое конфигов; работа без сети и AI; backup и rollback; отсутствие молчаливого повреждения файла.

Производительность: сканирование не блокирует UI; лимиты на большие файлы; асинхронный поиск; кэш с инвалидизацией; локальная модель не запускается без согласия и оценки ресурсов.

Удобство: Windows DPI, клавиатурная навигация, понятные ошибки, локализация на английский и русский. Цвет не должен быть единственным носителем статуса.

## 4. ТЕХНИЧЕСКИЙ СТЕК

C# 14; .NET 10 LTS; WPF + XAML; MVVM; CommunityToolkit.Mvvm; Microsoft.Extensions.DependencyInjection; Serilog; SQLite; LiveCharts2; xUnit; PresentMon SDK/ETW после проверки; Ollama как кандидат локального AI; ONNX Runtime GenAI как кандидат после проверки зрелости API; cloud providers через IAiProvider; Git; GitHub Actions; исследовать MSIX и/или WiX Toolset для установки.

Перед фиксацией версий пакетов проверять стабильность, совместимость и лицензии. Major-версии не обновлять автоматически. Каждая зависимость должна иметь объяснение назначения, лицензии, поддержки, рисков и альтернатив.

## 5. АРХИТЕКТУРА

Стиль: Modular Monolith + Plugin/Adapter System. Микросервисы не нужны для первой версии. Слои: Presentation (WPF, ViewModels, navigation); Application (use cases, orchestration, DTO); Domain (entities, rules, value objects); Infrastructure (SQLite, filesystem, Windows API, logging); Integrations (AI, PresentMon, Steam, game adapters); Plugin System (extensions and capabilities).

Domain не зависит от WPF, SQLite, AI SDK и конкретных адаптеров. Presentation не обращается к файловой системе напрямую. Основные интерфейсы: IGameDiscoveryService, IGameRepository, IConfigurationDiscoveryService, IConfigurationParser, IConfigurationWriter, IConfigurationValidator, IConfigurationApplyService, IBackupService, IProfileService, IKnowledgeBase, IAiProvider, IAiOrchestrator, IPerformanceCapture, IFrameGenerationAnalyzer, IGameAdapter, IPluginRegistry. Интерфейсы вводить по реальным use cases, не создавать пустые абстракции.

Доменные модели: Game, GameInstallation, GameVersion, ConfigurationFile, ConfigurationFormat, ConfigurationDocument, ConfigurationSection, ConfigurationEntry, SettingDefinition, SettingValue, SettingMetadata, KnowledgeSource, ChangePlan, ChangeOperation, ValidationResult, BackupRecord, Profile, ProfileValue, ChangeHistoryEntry, BenchmarkSession, BenchmarkMetric, AiProviderDescriptor, PluginDescriptor.

Для настройки хранить ключ, исходное значение, тип, файл/секцию/позицию, статус знания, источник, confidence, возможность редактирования и предупреждения. Сохранять исходное представление значения.

ChangePlan содержит игру/версию, целевые файлы, операции, старое и новое значения, обоснование, ожидаемый эффект, побочные эффекты, источники, confidence и предупреждения. Core проверяет путь, идентичность файла, исходное значение, тип, формат и конфликты. Затем пользователь видит diff и подтверждает.

Безопасный Apply Pipeline:

1. Проверить разрешённый корневой путь и физический путь.
2. Проверить идентичность файла, размер и hash.
3. Сравнить исходное состояние с тем, на котором строился ChangePlan.
4. Создать и проверить backup.
5. Записать новый вариант во временный файл рядом с целевым.
6. Проверить кодировку, синтаксис и writer constraints.
7. Выполнить atomic replace, где поддерживается.
8. Повторно прочитать и проверить результат.
9. Записать историю.
10. При ошибке выполнить rollback, если возможно, и сообщить результат.

Если файл изменился после анализа, Apply останавливается; слепая перезапись запрещена.

## 6. ДАННЫЕ И РЕПОЗИТОРИЙ

SQLite — локальное хранилище метаданных. Предварительные таблицы: Games, GameInstallations, GameVersions, ConfigFiles, Settings, SettingMetadata, KnowledgeEntries, KnowledgeSources, Profiles, ProfileValues, ChangeHistory, Backups, BenchmarkSessions, BenchmarkMetrics, Adapters, AiProviders, PluginRegistry. Нужны миграции, индексы, транзакции, версия схемы, резервное копирование БД и отсутствие секретов в открытом виде. Начинать с минимальной схемы и расширять миграциями.

Структура репозитория:

ConfigMind/

- AGENTS.md, README.md, ConfigMind.sln, global.json, Directory.Build.props, Directory.Packages.props, .editorconfig, .gitignore
- docs/TechnicalSpecification, docs/Architecture, docs/ADR, docs/Research, docs/Testing
- src/ConfigMind.App, Domain, Application, Infrastructure, Configuration, GameAdapters, AI, Performance, ScalingLab, PluginSystem
- tests/ConfigMind.UnitTests, IntegrationTests, ParserTests, AdapterTests, PerformanceTests
- tools/ConfigInspector, AdapterValidator, BenchmarkRunner
- installer/

Создавать проекты постепенно. Не генерировать пустые проекты всех будущих модулей на старте.

## 7. AI-FIRST ПРОЦЕСС РАЗРАБОТКИ

Роли:

- Lead/Architect: разбивает работу, поддерживает архитектуру и ADR, проверяет границы модулей.
- Implementation Agent: реализует одну задачу, изучает официальную документацию, пишет тесты, запускает сборку.
- Reviewer Agent: независимо проверяет diff, безопасность, потери данных, гонки, архитектуру и тесты.
- Research Agent: исследует API, форматы, лицензии и ограничения, создаёт отчёт и prototype.

Роли может выполнять один агент последовательно; для критичных изменений желательно отдельное ревью.

Обязательный цикл каждой задачи:

1. Прочитать AGENTS.md и соответствующие разделы Master Plan.
2. Проверить Git status.
3. Сформулировать один небольшой результат.
4. Изучить официальную документацию при работе с API/форматами.
5. Предложить план и список файлов.
6. Реализовать минимальный объём.
7. Добавить unit/integration tests.
8. Выполнить dotnet format, dotnet build, dotnet test.
9. Просмотреть diff.
10. Обновить документацию.
11. Отчитаться о сделанном, проверках, непроверенном и рисках.
12. Остановиться и ждать следующую задачу.

Definition of Done: код компилируется; соответствующие тесты проходят; нет новых необъяснённых предупреждений; обработаны ошибки и граничные случаи; пользовательские изменения не затёрты; документация актуальна; секретов нет; diff просмотрен; непроверенные сценарии и риски перечислены. «Должно работать» не является доказательством.

Git workflow: Git с самого начала; одна задача — небольшой commit/ветка; перед изменениями проверять status; не выполнять destructive reset/clean/force push/массовое удаление без разрешения; не перезаписывать незакоммиченные изменения; секреты не помещать в репозиторий; критичные изменения проходят независимое ревью.

## 8. ИНСТРУМЕНТЫ

Обязательная среда: Windows 10/11 x64, .NET 10 SDK, Visual Studio stable с .NET desktop development или совместимый редактор, Git, PowerShell 7+, Windows Terminal, NuGet, GitHub Actions. SQLite viewer — необязателен.

Выбрать одного основного AI coding agent: Claude Code, OpenAI Codex или GitHub Copilot Agent Mode. Второй агент может выполнять независимое ревью. Проверить актуальные возможности, тарифы, лимиты, разрешения на команды и работу с локальными файлами. Контекст задавать через AGENTS.md, Master Plan и одну конкретную задачу.

AI runtime: Ollama — кандидат локального запуска; ONNX Runtime GenAI — кандидат после проверки стабильности API и совместимости моделей; cloud providers через IAiProvider. Учитывать стоимость, лимиты, context window, structured output и хранение данных.

Контроль качества: dotnet build, dotnet test, dotnet format, analyzers, nullable reference types, GitHub Actions, dependency/license audit, временные каталоги, parser fixtures, fault injection.

Источники: Microsoft Learn; официальные PresentMon, Ollama и ONNX Runtime docs/repos; документация Steam и игровых движков; документация конкретных игр. Сообщество — вспомогательный источник. Для каждой интеграции фиксировать дату проверки, версию API, лицензию, ограничения и URL. Не копировать код с неизвестной лицензией.

## 9. ПОШАГОВЫЙ ПЛАН РЕАЛИЗАЦИИ

Порядок важнее календарной оценки. Срок зависит от агента, ручного тестирования, сложности адаптеров и обнаруженных ограничений; календарная оценка не является гарантией.

### Этап 0 — Setup

- Проверить Windows, .NET SDK, Git, PowerShell и IDE.
- Создать Git repo, AGENTS.md, .editorconfig, .gitignore, global.json.
- Создать Directory.Build.props и Directory.Packages.props.
- Добавить README и CI restore/build/test.
- Проверить чистую сборку локально и в CI.

Приёмка: clean checkout собирается; CI работает; секреты исключены; правила агента записаны.

### Этап 1 — Solution и архитектурный каркас

- Создать solution и проекты App, Domain, Application, Infrastructure, UnitTests.
- Настроить зависимости, DI, MVVM, главное окно, навигацию и Dashboard.
- Добавить Serilog, global exception handling и диагностическую панель.
- Добавить тесты Application services.

Приёмка: приложение запускается; Domain не зависит от WPF; UI не содержит бизнес-логики; build/test проходят.

### Этап 2 — Steam Discovery

- Исследовать libraryfolders.vdf и appmanifest_*.acf.
- Описать поля и ограничения, реализовать парсеры.
- Обнаружить Steam root и библиотеки.
- Реализовать IGameDiscoveryService, manual add, SQLite repository, migrations, deduplication и rescan.
- Создать fixtures повреждённых manifest.

Приёмка: игры обнаруживаются без изменения файлов Steam; rescan не создаёт дубликаты; ошибки одного manifest не прерывают сканирование.

### Этап 3 — Configuration Discovery

- Определить ScanLocation и DiscoveredFile.
- Реализовать ограниченные корни, cancellation token, лимиты глубины/размера/числа файлов.
- Обработать недоступные каталоги и reparse points.
- Добавить исключения, scoring и UI результатов.
- Показывать путь, размер, формат-кандидат, дату и причину.

Приёмка: отмена работает; UI отзывчив; сканер не выходит за разрешённые корни; низкая уверенность видна.

### Этап 4 — Configuration Engine

- Создать ConfigurationDocument, Section, Entry и интерфейсы parser/writer/validator.
- Реализовать INI, затем JSON, XML, CFG/key-value, TOML и Minecraft properties.
- Добавить round-trip fixtures.
- Проверить кодировки, BOM, окончания строк, комментарии, пустые строки и дубли ключей.
- Добавить format registry; запретить запись при критических parse errors.

Приёмка: unknown fields сохраняются; round-trip проходит; ошибки локализуются; потеря форматирования обозначается.

### Этап 5 — Settings Model и Knowledge Base

- Создать SettingDefinition и SettingMetadata.
- Добавить статусы Verified, CommunityReported, AIHypothesis, Unknown, DetectedNotEditable.
- Хранить provenance, ссылки, confidence и версию игры.
- Добавить persistence и версионирование knowledge entries.

Приёмка: гипотезы отделены от фактов; источник доступен; неизвестные параметры остаются редактируемыми.

### Этап 6 — Editors

- Создать экран Configurations, список файлов и параметров.
- Добавить поиск, сортировку, фильтры и typed controls.
- Показывать описание, provenance и confidence.
- Создать Advanced Editor, undo/redo, diff и предупреждение о форматировании.
- Добавить тесты ViewModel/Application services.

Приёмка: оба режима используют один документ; файл не меняется до Apply; diff точен.

### Этап 7 — Backup/Apply/Restore

- Реализовать backup, hash, path validation и optimistic concurrency.
- Писать во временный файл, проверять, выполнять atomic replace с fallback.
- Проверять результат, реализовать rollback и history.
- Fault injection: сбой записи, нехватка места, внешний change, ошибка replace, отказ доступа.

Приёмка: без подтверждения файл не меняется; конфликт останавливает Apply; backup и rollback проверены.

### Этап 8 — Profiles

- Profile/ProfileValue, create/clone/rename/delete.
- Snapshot, compare, export/import со schema version.
- Применять профиль только через ChangePlan/Apply pipeline.
- Проверять несовместимость версии игры.

Приёмка: создание профиля не меняет файлы; импорт валидируется; отличия точны.

### Этап 9 — AI Assistant

- DTO и JSON schemas; IAiProvider; Mock provider.
- Один локальный provider, затем cloud provider с consent и безопасным хранением секретов.
- Provider selection, prompt versioning, redaction.
- Consent перед отправкой конфигов.
- Analysis и ChangePlan generation; schema/domain validation.
- Защита от prompt injection; UI источников, confidence и diff.
- Тесты malformed output, неизвестного ключа, неверного типа и отсутствия источников.

Приёмка: приложение работает без AI; AI не пишет файлы; неверный ответ отклоняется; cloud без согласия отсутствует.

### Этап 10 — Performance Lab

- Исследовать PresentMon docs/license/API и права доступа.
- Создать отдельный prototype на нескольких приложениях.
- Реализовать IPerformanceCapture и BenchmarkSession storage.
- Рассчитывать average FPS, 1%/0.1% low и frame time документированным методом.
- Добавить графики и сравнение; unavailable metrics показывать явно.

Приёмка: метод расчёта описан; метрики не подменяются; нет вмешательства в игру.

### Этап 11 — ScalingLab

- Зафиксировать независимость от Performance Lab.
- Разделить Application FPS, Displayed FPS и Generated Frames.
- Реализовать источники метрик, методологию latency, экспериментальные профили и A/B.
- Записывать условия теста; показывать Experimental/Estimated/Unavailable.

Приёмка: generated frames не смешиваются с application frames; latency имеет источник; экспериментальные значения не выдаются за точные.

### Этап 12 — Game/Mod Adapters

Тестовые игры: Skyrim Special Edition, Cyberpunk 2077, Minecraft Java Edition.

- Контракт IGameAdapter и manifest: ID, версия, поддерживаемые игры/версии, capabilities.
- Валидация путей, fixtures и первый адаптер.
- Проверка на реальных конфигурациях с backup.
- Следующие адаптеры после стабилизации контракта; позже Unreal, Unity, Bethesda.

Приёмка: адаптер не ломает Configuration Engine; учитывает версию; unknown fields сохраняются; без адаптера ручной режим доступен.

### Этап 13 — Plugin System

Versioned manifest, уникальный ID, capabilities, совместимость, разрешения, проверка источника/подписи, изоляция ошибок, отключение, журнал загрузки, запрет неограниченного доступа к filesystem. Сначала только внутренние/доверенные адаптеры; произвольная загрузка стороннего кода — после модели безопасности.

### Этап 14 — Полировка и выпуск

Проверить first-run, DPI, клавиатуру, локализацию, offline/AI-off, недоступные файлы, dependency/license audit, чистую Windows VM, install/update/uninstall. Убедиться, что uninstall не удаляет игровые конфиги без выбора. Подготовить release notes и smoke test.

## 10. ТЕСТОВАЯ СТРАТЕГИЯ

Unit tests: parser/writer, normalization, validation, discovery scoring, ChangePlan validation, profile comparison, metric calculations, path validation.

Integration tests: SQLite/migrations, filesystem на временных каталогах, backup/apply/restore, Steam discovery fixtures, AI mock, adapter registration.

Parser fixtures для каждого формата: минимальный корректный, пустой, комментарии, нестандартные пробелы, дубли ключей, Unicode, BOM, разные кодировки, повреждённый файл, большие значения, неизвестные поля, round-trip.

Security/fault tests: path traversal, reparse point, путь вне разрешённой папки, внешний change, access denied, disk full, interruption during Apply, malformed AI, prompt injection, повреждённый backup, отключение provider, отказ адаптера.

Ручные тесты — на копиях конфигов. Сначала чтение, затем безопасное изменение, затем restore.

## 11. РИСКИ

- Неверное определение неизвестного параметра → статусы знаний, источники, confidence.
- Потеря комментариев/форматирования → syntax-preserving writers, round-trip, backup.
- Внешнее изменение файла → hash и optimistic concurrency.
- Небезопасный путь → path validation и allowlist.
- Галлюцинации AI → structured output и validation.
- Утечка конфигов → local-first, consent, redaction.
- Изменение API → research prototype и фиксация версии.
- Сложность PresentMon/latency → отдельный prototype и честные статусы.
- Вредоносный плагин → разрешения и доверенная модель.
- Чрезмерный scope → MVP и вертикальные срезы.

## 12. MVP

MVP доказывает цикл: найти игру → найти конфиг → безопасно прочитать → показать параметры → изменить → сделать backup → применить → восстановить.

Включить Steam detection/manual add; discovery в ограниченных каталогах; INI/JSON/XML/CFG/key-value; Standard и Advanced Editor; unknown parameters; diff; backup/restore; profiles; SQLite; базовый AI через mock и один реальный provider; consent; PresentMon prototype/integration в подтверждённом объёме; ScalingLab skeleton.

Не задерживать MVP ради Plugin Marketplace, всех лаунчеров, всех движков или универсальной latency measurement.

Главный критерий: пользователь безопасно управляет конфигом хотя бы одной реальной игры, понимает изменения и может восстановить исходное состояние.

## 13. AGENTS.md — ОБЯЗАТЕЛЬНЫЕ ПРАВИЛА

```text
# ConfigMind AI Agent Rules

1. Before every task, read this file and relevant Master Plan sections.
2. Inspect git status before editing. Never overwrite user changes.
3. Work on one explicitly requested task at a time.
4. Do not change locked decisions without approval and an ADR.
5. Domain must not depend on WPF, SQLite, AI SDKs, or concrete adapters.
6. UI must not access filesystem/database directly.
7. AI never writes configuration files; it returns a structured ChangePlan.
8. Never apply changes without explicit user confirmation.
9. Preserve unknown configuration entries.
10. Never present an AI hypothesis as a verified fact.
11. Never upload configs to cloud without explicit consent.
12. Never inject into game processes, bypass anti-cheat, or modify game memory.
13. Validate paths, hashes, identity, and concurrency before writing.
14. Create and verify backup before applying changes.
15. Add tests for meaningful behavior and failure paths.
16. Use official docs for external APIs; record version, license, limitations, sources.
17. Explain why every new dependency is needed.
18. Run dotnet format, build, and relevant tests before reporting completion.
19. Never claim a test passed unless actually run.
20. Report changed files, commands, results, limitations, and risks.
21. No destructive Git/filesystem operations without approval.
22. If requirements or safety boundaries are unclear, stop and ask one focused question.
```

## 14. ГОТОВЫЕ ПРОМПТЫ

### PROMPT 1 — REPOSITORY BOOTSTRAP

You are the lead engineer for ConfigMind, a Windows desktop application built with C# and .NET. First read AGENTS.md and the ConfigMind AI Development Master Plan. Treat locked decisions and safety rules as requirements.

TASK: perform only Phase 0 and the minimal foundation of Phase 1. Do not implement game discovery, configuration parsing, AI integration, performance capture, or future modules.

Before editing: inspect repository and git status; inspect installed .NET SDK and build tools; report blockers; propose a small plan and intended files.

Implementation: create solution and only initial projects App, Domain, Application, Infrastructure, UnitTests; configure references so Domain has no WPF/Infrastructure dependency; set up WPF, DI, MVVM, logging, nullable reference types and build settings; create minimal Dashboard and navigation; add global exception handling and meaningful tests; create README and CI; avoid unused packages/speculative abstractions.

Verification: run dotnet restore, dotnet format, dotnet build, dotnet test; inspect final diff; fix issues caused by changes. Do not claim unrun checks. Do not continue to another phase. Report summary, files, dependencies/reasons, commands/results, limitations and one next task.

### PROMPT 2 — ONE TASK

Read AGENTS.md and relevant Master Plan requirements. Work ONLY on: [ONE CONCRETE TASK]. Inspect git status and code; identify architecture boundaries and tests; research official docs/license for APIs or formats; propose plan and files; implement smallest complete solution; add tests including failure cases; run dotnet format/build/test; review diff for regressions, secrets and rule violations; update docs. No unrelated refactoring, no next task, no destructive operations, no claims about unrun verification. Report changes, files, actual results, unresolved issues, risks and one next task.

### PROMPT 3 — INDEPENDENT REVIEW

Act as an independent senior reviewer. Read AGENTS.md and relevant Master Plan. Do not modify files unless asked. Review git diff and related code. Prioritize data loss, config corruption, path traversal, unsafe filesystem access, concurrency, stale-file overwrite, parser defects, AI trust boundaries, prompt injection, privacy, secrets, architecture violations, weak tests and unsupported claims. For each finding provide severity Critical/High/Medium/Low, exact file/location, reproducible scenario, impact and fix. Separate confirmed defects from questions/suggestions. End with approve, approve with follow-ups, or block.

### PROMPT 4 — EXTERNAL API RESEARCH

Research current official documentation for [API/SDK/FORMAT] for ConfigMind. Do not write production code yet. Find official docs/repository, stable version/support, license/redistribution, Windows/runtime requirements, public API and minimal example, permissions/security/privacy, limitations, breaking changes and a minimal feasibility prototype. Use official sources first; cite URLs and access dates; mark unverified details; recommend proceed, prototype further or reject with reasons.

## 15. ПРАКТИЧЕСКИЙ ПОРЯДОК РАБОТЫ

1. Установить Git, .NET SDK, IDE и выбранный AI coding agent.
2. Создать пустой Git-репозиторий ConfigMind.
3. Поместить Master Plan в docs/TechnicalSpecification/ConfigMind-AI-Development-Master-Plan.md.
4. Создать AGENTS.md по разделу 13.
5. Открыть репозиторий в основном AI coding agent.
6. Запустить Prompt 1.
7. Проверить отчёт, сборку и тесты; исправлять только обнаруженные проблемы.
8. Зафиксировать рабочее состояние в Git.
9. Каждую следующую задачу выполнять через Prompt 2.
10. После критичных модулей запускать Prompt 3.
11. Для PresentMon, AI runtime и новых форматов сначала запускать Prompt 4.
12. После каждого этапа вручную проверять приложение на тестовых данных и подтверждать переход дальше.

Не поручать агенту сразу «создать весь ConfigMind». Большая задача приводит к непроверяемому коду, ложным заглушкам и архитектурным ошибкам. Двигаться вертикальными срезами: законченная функция, тесты, сборка, ручная проверка, commit.

## 16. ИТОГОВЫЙ CHECKLIST

Game Library: [ ] Steam discovery [ ] manual add [ ] rescan без дубликатов [ ] повреждённые manifest безопасны.

Configuration Discovery: [ ] ограниченные пути [ ] отмена/лимиты [ ] причина обнаружения [ ] confidence.

Configuration Engine: [ ] тесты форматов [ ] unknown fields сохраняются [ ] parse errors блокируют запись [ ] кодировки/форматирование предсказуемы.

Editors: [ ] Standard [ ] Advanced [ ] общий движок [ ] diff до Apply.

Safety: [ ] path validation [ ] hash/external changes [ ] backup [ ] atomic replace где возможно [ ] rollback [ ] AI не пишет файлы.

AI: [ ] local provider [ ] cloud consent [ ] schema validation [ ] hypotheses separated [ ] no autonomous Apply.

Profiles: [ ] create/clone [ ] compare [ ] export/import [ ] safe Apply pipeline.

Performance/ScalingLab: [ ] источник метрик [ ] Application/Displayed FPS разделены [ ] latency не выводится из FPS [ ] experimental labels.

Release: [ ] CI [ ] unit/integration tests [ ] dependency/license audit [ ] clean Windows VM [ ] safe install/uninstall [ ] docs/release notes.

## 17. ЗАКЛЮЧЕНИЕ

ConfigMind следует строить как безопасный инструмент управления игровыми конфигурациями, а не набор случайных оптимизационных твиков. Его преимущества — обнаружение скрытых настроек, сохранение неизвестных данных, прозрачная работа AI, ручной контроль и проверяемое применение изменений.

AI coding agents могут выполнять практически весь цикл разработки, но только при строгих границах: небольшие задачи, официальное исследование API, тесты, Git, независимое ревью и проверка поведения. Человек остаётся владельцем продукта и принимает решения о рисках, доступах и применении изменений.

Главный принцип: AI исследует и предлагает; ядро проверяет; пользователь принимает решение; безопасный механизм применяет; тесты и история подтверждают результат.
