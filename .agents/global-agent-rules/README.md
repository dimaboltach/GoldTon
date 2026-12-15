# Global Agent Rules · адаптация для «Намыть тонну» (GoldTon)

Рабочая копия набора `global-agent-rules`, адаптированная под проект «Намыть тонну» (`G:\GoldTon`). Оригиналы остались у автора на Рабочем столе; здесь — проектная версия. Факты проекта и переопределения — в корневом `AGENTS.md`.

## Состав

- `AGENTS.md` — универсальный контракт агента: роли человека и агента, Feature Readiness Gate, автономная доводка, архитектурные ограничения, Unity-правила, тестирование, определение готовности.
- `code-style.md` — C#-стиль; дополнен пространствами имён `GoldTon.*` и целыми `dg` в экономике.
- `unity-ui-toolkit-interface-pipeline.md` — пайплайн runtime-интерфейсов: финальный HTML → согласование → UXML/USS/C# в UI Toolkit → согласование. Адаптирован под HUD и меню «Намыть тонну» вместо Minecraftorio.
- `pipelines/unity-cli.md` — где лежит официальный Unity CLI, вход, создание проекта, тесты, сборка, ограничения.
- `pipelines/unity-testing-asmdefs.md` — четыре сборки проекта, что тестировать в EditMode/PlayMode, как запускать тесты.

Папок `pipelines/`, `templates/`, `skills/`, `scripts/` из исходного репозитория `F:\VIBECODE\_meta\global-agent-rules` в присланном архиве не было (и диска `F:` на машине нет). `pipelines/unity-cli.md` и `pipelines/unity-testing-asmdefs.md` написаны под наш проект по фактам этой машины. Отдельные шаблоны не нужны: проектный `AGENTS.md`, `gamedesign/DEVELOPMENT_PLAN.md` и asmdef уже лежат в проекте.

## Бутстрап (выполнен на этапе 0)

Проект `G:\GoldTon` создан (Unity 6000.7.0f1, URP) и подготовлен по этим правилам:

1. Прочитать корневой `AGENTS.md` и файлы в порядке чтения, который он задаёт.
2. Перед работой открыть `gamedesign/DEVELOPMENT_PLAN.md`, `gamedesign/GDD.md` и `architecture/README.md`.
3. Проверить `git status` и сохранить чужие изменения.

## Приоритет правил

1. Явное указание человека.
2. Корневой `AGENTS.md` и зафиксированные решения проекта (`gamedesign/GDD.md`, `architecture/`).
3. Этот `AGENTS.md`.
4. `code-style.md` и пайплайн UI.
5. Настройки инструментов по умолчанию.

Проектные факты живут в проекте; универсальные правила — здесь.
