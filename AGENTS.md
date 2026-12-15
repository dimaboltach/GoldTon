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
- **Этап 3 — MVP «Верховье»: идёт.** Сделаны: перенос финального HUD и меню в
  UI Toolkit (`HudView` + `MenuView`: `Tab`/`K`/`B`/`Esc`/финал, пауза мира,
  клавиатура и мышь) и срез **3.1** (`PlayerProgression` — 5 апгрейдов × 5,
  уровни 1–6, 15 навыков + 3 венца, бонусы; `GoalSystem` — 7 целей с
  ретро-зачётом; монеты — расходуемый баланс). EditMode 40/40, PlayMode 17/17,
  сборка `Builds/Pilot/GoldTonPilot.exe`, скриншоты `stage3-*.png`. Шрифт —
  встроенный UI Toolkit (Rubik FontAsset пока не решён).
  Учтён отзыв на HUD/меню и view-модели (16.12.2026): кнопка «Установить»
  внутри модалки, единая высота вкладок «Снаряжения», яркое выделение и inline
  «+» в навыках, венцы не переполняются; лоток заменён на деревянный лоток
  (сгенерированный меш + песок с крупинками), у лопаты рукав/кисть и
  процедурная анимация копания. EditMode 41/41, PlayMode 17/17.
  **Следующий шаг — Approval 2 (человек): HUD и меню в Unity vs HTML**, затем
  срез 3.2 (наполнение мира: 3-я залежь, кучи, богатый карман, рыбка,
  самородки из лотка, гейтинг инструментов) и 3.3 (сохранение); полные
  анимации от первого лица и вода — в 3.4.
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
