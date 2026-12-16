# GoldTon · «Намыть тонну» — Project Agent Instructions

Project-level facts and overrides. Shared rules live in `.agents/global-agent-rules/`
and apply wherever this file is silent. When rules conflict, the closest
project-specific instruction wins; call out the override when it matters.

## Read Order

1. This file.
2. `.agents/global-agent-rules/AGENTS.md` — workflow, Feature Readiness Gate,
   autonomous delivery, architecture and verification policy.
3. `.agents/global-agent-rules/code-style.md` — C# style and GoldTon conventions.
4. `.agents/global-agent-rules/unity-ui-toolkit-interface-pipeline.md` — runtime
   UI pipeline: final HTML → human approval → UI Toolkit → human approval.
5. `.agents/global-agent-rules/pipelines/unity-cli.md` and
   `pipelines/unity-testing-asmdefs.md`.
6. `gamedesign/GDD.md` (v1.1), `gamedesign/DEVELOPMENT_PLAN.md`,
   `architecture/README.md`, `gamedesign/GoldTon_Assets.md` (v1.1).

## Project Facts (detected 15.12.2026)

- **Game:** «Намыть тонну» (GoldTon) — 3D от первого лица, уютная активная
  инкрементальная добыча золота на лесной реке. MVP «Верховье»: 0 → 1 кг за
  45–60 минут, финал «Ты прошёл демку!». GDD v1.1 — источник игровых правил,
  чисел, текстов и области MVP.
- **Root:** `G:\GoldTon` (Unity-проект в корне, git-репозиторий, git-lfs 3.6.1).
- **Engine:** Unity **6000.7.0f1** (Unity 6.7 LTS) в `E:\6000.7.0f1\Editor\Unity.exe`;
  **URP 17.7.0**, **Input System 6.7.0**, **UI Toolkit** (весь runtime UI),
  **Test Framework 1.9.0**, официальный **Unity CLI 1.0.1** + пакет
  `com.unity.pipeline` 1.1.0.
- **Не используем:** UGUI, TextMeshPro, Cinemachine, Newtonsoft JSON, HDRP, DOTS,
  Addressables. Камера — простой контроллер от первого лица; сохранение — JSON
  через `JsonUtility` + DTO. Новую зависимость добавлять только под конкретную
  задачу.
- **Лицензия и вход:** Unity Personal активна, Unity CLI выполнил вход
  (проверено `unity auth status`, `unity license`).
- **CLI не в PATH:** путь и команды — в
  `.agents/global-agent-rules/pipelines/unity-cli.md`. Unity CLI — основной
  транспорт; прямой `Unity.exe -batchmode` — только запасной путь.
- **Машина:** Windows, RTX 5070, 12 потоков, 32 ГБ ОЗУ; на `C:` мало места
  (~14 ГБ) — проект, кэши и сборки держать на `G:`/`E:`. Python 3.12:
  `C:\Users\Admin\.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe`
  (PIL, numpy, python-docx, pypdf). `ffmpeg` и Blender не установлены; WAV режем
  Python-скриптами.

## Current Stage

- **Этап 0 — бутстрап: выполнен** (проект, правила, документы v1.1, 4 сборки,
  пакеты, git). См. `gamedesign/DEVELOPMENT_PLAN.md`.
- **Этап 1 — серый прототип «Верховья»: завершён** (ручная проверка человеком
  пройдена; HUD этапа 1 заменён финальным HUD в UI Toolkit).
- **Этап 2 — ассеты и стилевой пилот: завершён.** Ассеты в
  `Assets/ThirdParty/` (`Docs/CREDITS.md`, `Docs/licenses/`); сцена
  `Act01_Verkhovye` — арт-версия (`Act01SceneBuilder.Build()`, сборка
  `Builds/Pilot/GoldTonPilot.exe`); финальный HTML HUD и меню —
  `Artifacts/ui-prototypes/final/` (19 состояний; **Approval 1 получен
  16.12.2026**). ПКМ лотка возвращает порцию в ячейку — нужно внести в GDD v1.2
  после подтверждения.
- **Этап 3 — MVP «Верховье»: реализован** (3.1–3.4; автономная доработка
  16.12.2026 с разрешения человека «делай все этапы»). Готово: финальный HUD и
  меню в UI Toolkit (`HudView` + `MenuView`), прогрессия (5 апгрейдов × 5,
  уровни 1–6, 15 навыков + 3 венца, активные Q/F/R, лихорадка), 7 целей с
  ретро-зачётом, мир ≈1,25–1,3 кг (3 залежи 10×5 + богатый карман на северном
  берегу, настил-рампа, 6+6 самородков), кучи (до 3), мини-самородки из лотка,
  золотая рыбка, гейтинг лопаты/желоба после цели 2, XP-награды,
  сохранение/загрузка (`SaveStore`, `save_v1.json` + `.bak`, атомарно,
  автосейв), настройки в `PlayerPrefs`, пауза при потере фокуса, финальный экран
  с подтверждением рестарта, вода (прокрутка ряби + пена), Bloom/Vignette.
  Проверка: EditMode **48/48**, PlayMode **22/22** (включая полную цепочку
  «новая игра → 7 целей → финал → Играть ещё» и сохранение/загрузку),
  Release-билд `Builds/Release/GoldTon.exe` (productName «Намыть тонну», v1.0.0),
  FPS≈1126, 1600×900 (`-perfProbe`). Шрифт — встроенный UI Toolkit (Rubik
  FontAsset не решён). Долги: draw calls ≈1722 (выше бюджета GDD 400),
  «Золотой глаз» — подсветка материалом (не сквозь стены), «Быстрая рука» —
  no-op, строки UI не вынесены в таблицу локализации. См.
  `gamedesign/DEVELOPMENT_PLAN.md` (журнал 16.12.2026).
- **Полная версия (идёт, 16.12.2026): шаг 1 — фундамент, шаг 2 — Акт 2 «Порог»**
  реализованы (`23a1a20` + коммит Акта 2): уровни 1–20 и 20 титулов, материалы
  залежей (глина/плотный гравий/галька) с размягчением, инструменты 4–5
  (Эжектор/Гидромонитор, слоты 4–5 после 1 кг), сохранение v2 с миграцией v1;
  река расширена до x −12…48, завал `Act2Gate` открывается на 1 кг, зона
  «Порог» (3 залежи: глина/плотный гравий/галька, 2 площадки, восточный настил,
  8 самородков), цели 8–9 (размягчение, 20 кг), финальный экран акта после
  20 кг, +200 XP и +1 бонусное очко за «Порог». Проверка: EditMode **52/52**,
  PlayMode **27/27**, Release/Pilot пересобраны (v1.1.0), скриншоты
  `Artifacts/screenshots/full2-*.png`. Допущения (пороги L2–L20, породы Акта 2
  60–115 г/порция, +200 XP/+1 очко за «Порог», один мир на акты 1–2) — в
  журнале `gamedesign/DEVELOPMENT_PLAN.md`.
- **Полная версия, шаг 3 — «Золотая гора» (16.12.2026, по отзыву «сыро, нужно
  рыть вглубь ради цели»):** залежи переписаны на слоистые 3D-насыпи с осыпанием
  (`DepositGrid`: слоты layer/row/column, `DepositDepthSpec`, `DeepestDepthTaken`,
  `DepositGridSnapshot`; `DepositMaterial.GoldVein`). Три кучи «Верховья» —
  5×5×3 ступени (50 ячеек, песок/гравий/галька). В «Пороге» вместо трёх плоских
  залежей — `Deposit_GoldMountain` (9×9, высоты 1..5, 165 ячеек, 2,5 м, пласты:
  песок → гравий → глина → плотный гравий → золотая жила-ядро, ≈43,2 кг).
  Целей 10: 8 «Твёрдый пласт» (размягчение), 9 «Дно горы» (жила = 2,5 м,
  прогресс «глубина X / 2,5 м»), 10 «20 кг» → финал; тосты рекордов глубины
  («Глубина 1,5 м · Глина»), +150 XP за дно, пыль по цвету породы, сохранение
  **v3** (снимки слотов, миграция v1/v2). `FirstPersonWalker.stepOffset = 0,55`
  (ступени 0,5 м берутся прыжком `Space`). Проверка: EditMode **53/53**,
  PlayMode **28/28**, Release/Pilot пересобраны, скриншоты
  `Artifacts/screenshots/full3-{start,mountain}.png`. Допущения и баланс — в
  журнале `gamedesign/DEVELOPMENT_PLAN.md`.
- **Этап 4 — плейтест, баланс и DoD: автоматическая часть выполнена**
  (полная цепочка в PlayMode, Release-билд с чистого профиля). Ручной плейтест
  5–8 игроков, тюнинг по замерам и ручной чек-лист (16:10/ultrawide, 1440p,
  alt-tab, 30-мин сессия) — за человеком.
- **Открытые вопросы к человеку:** Approval 2 (HUD/меню в Unity vs HTML);
  подтвердить правки GDD v1.2 (ПКМ лотка возвращает порцию в исходную ячейку;
  `Tab`/`K`/`B` не ставят мир на паузу — пауза только в `Esc`-меню и на финале;
  скорость персонажа 4,16/3,12 м/с и прыжок на `Space` вместо «без прыжка», по
  отзывам 16.12.2026); подтвердить допущения полной версии: кривая уровней
  L2–L20, баланс Золотой горы (30–48…470–585 г/порция, ≈43 кг на 20 кг цели),
  слои «от поверхности» и осыпание, ступени 0,5 м берутся прыжком, +150 XP за
  «Дно горы», +200 XP и +1 бонусное очко за «Порог», финальный экран после
  20 кг (до готовности Актов 3–4), акты 1–2 в одной сцене `Act01_Verkhovye`;
  решение по карточкам апгрейдов новых инструментов.
- Карточка желоба показывает прогресс из загруженного: `Готово X г из Y г ·
  загрузок промыто: A/B` (`SluiceCycle.LoadedGoldDg/WashedGoldDg/
  WashedLoadsInTrough`). Прыжок и +30 % скорости: `FirstPersonWalker`
  (`_jumpAction` Space, `BalanceConfig.JumpHeightMeters = 0,75`), подсказка
  `SPACE Прыжок` в HUD. EditMode 49/49, PlayMode 25/25.
- Закрывая этап, обновить `gamedesign/DEVELOPMENT_PLAN.md` и этот раздел.

## Architecture Boundaries

- **Ровно четыре сборки:** `Game.Runtime` (rootNamespace `GoldTon`),
  `Game.Editor` (`GoldTon.Editor`, только Editor), `Game.Tests.EditMode`,
  `Game.Tests.PlayMode`. Новые сборки на фичу не добавлять.
- **Структура:** `Assets/_Project/{Art,Audio,Data,Prefabs,Scenes,Scripts,Settings,UI,Tests}`;
  `Assets/ThirdParty/<PackName>/` — только лицензионно чистые ассеты с
  сохранёнными лицензиями (`Docs/licenses/`, `Docs/CREDITS.md`). Документы — в
  `gamedesign/`, `architecture/`, `Docs/`; артефакты — в `Artifacts/`, сборки — в
  `Builds/`. Временные папки вне проекта и `G:\Temp` для артефактов не
  использовать.
- **Композиция:** `GameSession` на корне сцены — композиционный корень с явными
  ссылками; он создаёт обычные C#-правила и передаёт их презентерам.
  MonoBehaviour — тонкий слой (ввод, физика, коллайдеры, звук, частицы,
  представление). Никаких статических синглтонов, `ServiceLocator`, `EventBus`,
  DI-контейнеров, `FindObjectOfType` в горячем коде и пулов «на всякий случай».
- **События:** C#-события как свершившиеся факты (`GoldCredited`,
  `GoalCompleted`, `LevelGained`, `UpgradePurchased`, `SkillChanged`,
  `CellChanged`, `SluiceChanged`, `FishEventChanged`); подписка и отписка — в
  `OnEnable`/`OnDisable` (или `OnDestroy`) владеющего объекта.
- **Экономика:** только целые числа. Золото — `long` в десятых долях грамма
  (`dg`), 1 г = 10 dg = 10 монет; бонусы — базисные пункты (`bp`, 1 % = 100 bp);
  пороги, цены и длительности — в `BalanceConfig` (ScriptableObject). Никаких
  `float`/`double` в расчётах золота, монет и опыта.
- **Runtime UI:** только UI Toolkit (`UIDocument` + UXML/USS/C#), два
  обязательных согласования (HTML, затем Unity). Мокап GDD 4.3 и ASCII-схема —
  layout-контракт на 95 %. Никакой сборки/опроса UI в `Update`.
- **Сохранение** вне области этапа 1. Когда появится — версионированный JSON +
  `.bak` + атомарная запись; перед реализацией зафиксировать потребность в
  персистентности в плане.
- **Игровые правила, числа, тексты, управление, название и арт-направление** не
  выдумывать молча: источник — GDD v1.1; делегированные решения фиксировать как
  допущения.

## Commands

```powershell
$cli = 'C:\Users\Admin\AppData\Local\Packages\UnityTechnologies.UnityHub_2vrhnee42bhxm\LocalCache\Local\Unity\bin\unity.exe'
& $cli auth status
& $cli run  'G:\GoldTon' --log-file 'G:\GoldTon\Artifacts\logs\unity-run.log' --no-banner
& $cli test 'G:\GoldTon' --mode EditMode --output 'G:\GoldTon\Artifacts\test-results\editmode.xml'
& $cli test 'G:\GoldTon' --mode PlayMode --output 'G:\GoldTon\Artifacts\test-results\playmode.xml'
& $cli build 'G:\GoldTon' --target StandaloneWindows64 --output 'G:\GoldTon\Builds\Prototype\GoldTon.exe'
```

## Reporting

- Итог задачи — по шаблону общего `AGENTS.md`: `Done / Verification /
  Project Setup / Manual Check / Risks / Follow-ups`; кратко, с фактами,
  путями и результатами проверок.
- Закрытый этап отмечать в `gamedesign/DEVELOPMENT_PLAN.md` (чек-лист +
  короткая запись передачи), обновлять раздел «Current Stage» здесь.
