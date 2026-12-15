# Unity CLI · пайплайн GoldTon

Официальный Unity CLI — основной транспорт автоматизации проекта. Написан по
фактам машины на 15.12.2026 (этап 0). Если путь или версия изменились, сначала
проверь `unity --version`, `unity editors -i`, `unity auth status`.

## Расположение

- CLI не в `PATH`; лежит внутри MSIX-пакета Unity Hub:

```powershell
$cli = 'C:\Users\Admin\AppData\Local\Packages\UnityTechnologies.UnityHub_2vrhnee42bhxm\LocalCache\Local\Unity\bin\unity.exe'
& $cli --version          # 1.0.1
& $cli auth status        # выполнен вход (BOLTACH)
& $cli license            # Unity Personal: Assigned; Asset Store: Assigned
```

- Редактор: `E:\6000.7.0f1\Editor\Unity.exe` (Unity 6000.7.0f1, Unity 6.7 LTS);
  модули Windows Standalone и WebGL.
- Проект: `G:\GoldTon` (URP, `com.unity.pipeline` 1.1.0 в `Packages/manifest.json`).

## Preflight

```powershell
& $cli editors -i
& $cli auth status
& $cli license
& $cli projects --all
& $cli pipeline editors
```

Если `auth status` говорит, что вход просрочен, — попросить человека один раз
войти в Unity Hub (агент не вводит чужие учётные данные). Остальные шаги
выполняются без GUI.

## Основные команды

```powershell
# Создать проект (уже выполнено на этапе 0; URP-шаблон urp-blank, без Unity Cloud)
& $cli projects create GoldTon --output-dir 'G:\' --editor-version 6000.7.0f1 --no-cloud --non-interactive

# Запустить редактор в batch-режиме (импорт, компиляция; CLI сам управляет -batchmode/-quit,
# поэтому -quit после "--" передавать нельзя — будет ошибка «conflicts with a reserved Unity flag»)
& $cli run 'G:\GoldTon' --log-file 'G:\GoldTon\Artifacts\logs\unity-run.log' --no-banner

# Тесты (NUnit XML; PlayMode/EditMode)
& $cli test 'G:\GoldTon' --mode EditMode --output 'G:\GoldTon\Artifacts\test-results\editmode.xml'
& $cli test 'G:\GoldTon' --mode PlayMode --output 'G:\GoldTon\Artifacts\test-results\playmode.xml'

# Сборка Windows x64 (логи по умолчанию в Logs/build-*.log)
& $cli build 'G:\GoldTon' --target StandaloneWindows64 --output 'G:\GoldTon\Builds\Prototype\GoldTon.exe'
```

- `unity run --command <name>` запускает зарегистрированную команду Editor
  Pipeline пакета без GUI; список команд — `unity command --project-path G:\GoldTon`
  при открытом редакторе или `unity commands` для самого CLI.
- `unity status` показывает подключённые редакторы; `unity open`/`unity close` —
  GUI-редактор, для агента это крайний случай.
- Если CLI-команда недоступна или сломалась, запасной путь — прямой вызов
  `E:\6000.7.0f1\Editor\Unity.exe -batchmode -quit -projectPath G:\GoldTon -logFile ...`;
  в отчёте указать, почему использован запасной путь.

## Правила работы агента

- Логи, результаты тестов и скриншоты складывать в `Artifacts/logs/`,
  `Artifacts/test-results/`, `Artifacts/screenshots/`; сборки — в `Builds/`.
- Не редактировать `Library/`, `Temp/`, `Logs/`, `obj/`, `*.csproj`/`*.slnx` —
  это генерируемые файлы.
- Не завершать несколько редакторов на одном проекте одновременно (Unity
  блокирует проект); дождаться окончания предыдущего запуска.
- После изменения `Packages/manifest.json` дать редактору один batch-запуск на
  resolve/import и проверить лог на ошибки компиляции.
- Секреты и токены не печатать в отчёт.

## Ограничения

- CLI установлен внутри пакета Hub; после обновления Hub путь может измениться.
- `com.unity.cinemachine` и `com.unity.collab-proxy` добавлены созданием проекта,
  но в проекте не используются и удалены из manifest на этапе 0.
- Сеть до `packages.unity.com` нужна для первого resolve пакетов реестра;
  `com.unity.pipeline` тянется из реестра Unity при первом открытии.
