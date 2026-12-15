# Тестирование и сборки GoldTon

## Сборки (asmdef)

В проекте ровно четыре сборки; новые сборки на фичу не добавлять без измеренной
причины (время компиляции или граница зависимостей).

| Сборка | Где | Назначение |
| --- | --- | --- |
| `Game.Runtime` | `Assets/_Project/Scripts/Runtime/` | Вся игровая логика и runtime-представление |
| `Game.Editor` | `Assets/_Project/Scripts/Editor/` | Editor-инструменты и batch-методы сборки; только платформа Editor |
| `Game.Tests.EditMode` | `Assets/_Project/Tests/EditMode/` | Детерминированная логика без сцены |
| `Game.Tests.PlayMode` | `Assets/_Project/Tests/PlayMode/` | Интеграции Unity: сцена, префабы, ввод, физика, UI-потоки |

- Пространства имён — `GoldTon.*` по стабильной границе фичи (`GoldTon.Economy`,
  `GoldTon.Deposits`, `GoldTon.Washing`, `GoldTon.Save`, `GoldTon.UI`).
- `Game.Runtime` подключает только то, что реально использует (`Unity.InputSystem`
  после появления ввода). URP-типы в runtime-код не тянуть без нужды.
- Тестовые сборки ссылаются на `Game.Runtime`, `UnityEngine.TestRunner`,
  `UnityEditor.TestRunner`, `nunit.framework.dll`; `defineConstraints: ["UNITY_INCLUDE_TESTS"]`,
  `autoReferenced: false`.

## Что тестировать

**EditMode** — детерминированные правила:
- экономика в целых `dg`: `creditedDg`, скорость, `xpFromGold`, цены, ранги,
  пороги, 23 очка, ретро-зачёт целей;
- сериализация/десериализация сохранения, миграции, повреждённый JSON/`.bak`;
- сетка залежей, выбор ячейки, расход порций; состояние желоба и концентрата.

**PlayMode** — только критические интеграции:
- сцена «Верховье» стартует без ошибок Console, `GameSession` связан со всеми
  объектами;
- новая игра → все 7 целей → финал;
- сохранение/загрузка после целей и покупок, повторный запуск;
- поставить/убрать желоб, рыбка, богатый карман, венец, «Начать заново»;
- UI-потоки UI Toolkit: открытие/закрытие `Tab`/`K`/`B`/`Esc`, пауза, отсутствие
  протечки кликов в gameplay.

Не писать PlayMode-тесты на тривиальные геттеры и каждый компонент. Скриншот не
доказывает интерактивное поведение; ощущения, тайминги и баланс проверяет
человек в билде.

## Запуск

```powershell
$cli = 'C:\Users\Admin\AppData\Local\Packages\UnityTechnologies.UnityHub_2vrhnee42bhxm\LocalCache\Local\Unity\bin\unity.exe'
& $cli test 'G:\GoldTon' --mode EditMode --output 'G:\GoldTon\Artifacts\test-results\editmode.xml'
& $cli test 'G:\GoldTon' --mode PlayMode --output 'G:\GoldTon\Artifacts\test-results\playmode.xml'
```

- Отчёт о тестах — NUnit XML в `Artifacts/test-results/`; в финальном отчёте
  указывать число пройденных/упавших/пропущенных.
- Если проверка не может быть выполнена, пометить её `degraded`, назвать точную
  причину и оставшуюся ручную проверку.
- Не использовать реальное время и случайность в тестах логики; время передавать
  параметром, случайность — через seed/явные значения.

## Сборка

```powershell
& $cli build 'G:\GoldTon' --target StandaloneWindows64 --output 'G:\GoldTon\Builds\Prototype\GoldTon.exe'
```

После сборки — запустить билд, снять скриншоты в `Artifacts/screenshots/` и
проверить лог игрока на ошибки; визуальное качество и «на руку» проверяет
человек.
