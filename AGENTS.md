# GoldTon · «Сердце горы» — Project Agent Instructions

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

- **Game:** «Сердце горы» (GoldTon, v2.0.0) — 3D от первого лица: копаем
  огромную воксельную гору с органической поверхностью (surface nets),
  пластами пород, золотыми жилами, кристаллами, пещерами, находками и Сердцем
  горы; порода осыпается и обваливается, летят физические обломки. Пивот
  16.12.2026: прежняя игра «Намыть тонну» (река, лоток, желоб, рыбка, насыпи-
  залежи) снята. `gamedesign/GDD.md` (v1.1) — ориентир прежней концепции;
  актуальные правила и допущения — `gamedesign/DEVELOPMENT_PLAN.md` (журнал от
  16.12.2026 «Пивот: „Сердце горы“») и `architecture/README.md`.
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

- **Этапы 0–3 и полная версия прежней игры «Намыть тонну» (река, лоток, желоб,
  рыбка, насыпи-залежи, «Золотая гора»)** — история в `gamedesign/DEVELOPMENT_PLAN.md`
  и коммитах `23a1a20`, `3713465`, `515734a`; код снят.
- **Пивот 16.12.2026 — «Сердце горы» (v2.0.0), реализован.** Гора
  `MountainGrid` 52×44×52 вокселей по 0,5 м (≈19,5 тыс. твёрдых, ≈160 кг
  золота; пласты почва → песчаник → глина → сланец → гранит → базальт, жилы,
  6 жеод кристаллов, пещеры «Верхняя пещера», «Нижний грот», «Старая
  выработка» с туннелями, камера «Сердце горы» с ядром `HeartGold` на
  пьедестале); `DigSphere` с твёрдостью и гарантированным сколом, осыпание
  почвы, обвал оторванной от земли породы; `SurfaceNetsMesher` (органическая
  поверхность, 9 материалов, 7×6×7 секций, обломки-икосаэдры); `MountainView`
  (ленивые меши/коллайдеры, перестройка, физические обломки). 7 инструментов
  (Руки, Кирка + тяжёлый ПКМ-замах, Лопата, Отбойный молоток, Динамит, Алмазный
  бур, Плазменный резак), венцы Q/F/R, 11 карточек ×5 = 55 покупок, 15 навыков,
  уровни 1–20 («Легенда горы»), 10 целей с ретро-зачётом (Первый удар → Сердце
  горы) и финальный экран «Сердце горы!», 8 находок, 8 самородков, шахтёрский
  фонарь. Сохранение **v4** (RLE-снимок горы, флаги, цели, прогрессия); сейвы
  v1–v3 отклоняются — новая игра. UI (HUD/меню) пропатчен под новую игру, новые
  иконки `icon-{pick,jack,dynamite,drill,cutter}.png`. **Проверка:** EditMode
  **15/15**, PlayMode **11/11** (сцена+HUD, кирка/рукопашный подбор/динамит
  через реальный ввод, полная цепочка 10 целей → финал, сохранение/загрузка,
  ходьба 4,16 м/с и прыжок 0,75 м), Release и Pilot пересобраны (productName
  «Сердце горы», v2.0.0); скриншоты `Artifacts/screenshots/heart-{start,pick,dug,chamber,cave,final}.png`;
  `-perfProbe` 1600×900: FPS ≈778, draw calls 6408, треугольников ≈290 тыс.
  Допущения и долги — в `gamedesign/DEVELOPMENT_PLAN.md` (журнал 16.12.2026,
  «Пивот: „Сердце горы“»).
- **«Сердце горы» v2.1 — правки по отзыву (16.12.2026):** починено «вижу сквозь гору»
  (`SectionSpanForVoxels` — пересборка соседних секций на границах), эксперимент с
  фототекстурами откатан по просьбе человека (лоу-поли без текстур, палитра чуть
  уточнена, поляна расширена до x ±28 / z −24…36); роли инструментов
  (`ToolCatalog.EffectivenessBp`, порог `MinPowerToBreak` 0,40: кирка-универсал,
  лопата-рыхлое, отбойник-твёрдое, бур-жилы/кристаллы, резак-Сердце; подсказки
  «плохо берёт / не берёт — нужен …»); инструменты после кирки открываются
  покупкой карточки (`UpgradeCardIndex`), цели дают XP/очки; экономика замедлена:
  в горе ≈35 кг золота, 55 покупок ≈20 кг (базовые цены 160…2400 dg, рост ×2,0),
  пороги L2–L20 100…70 000 XP; 7 отдельных view-моделей инструментов
  (`FirstPersonViewTools.ToolModels`, примитивы: кирка, лопата, отбойник, динамит,
  бур, резак, руки); персонаж-шахтёр `FirstPersonBody` (примитивы, каска, рюкзак,
  реальная тень от солнца, машет руками/ногами, скрывается при взгляде вниз
  > 55°); фонарь не светит на своё тело. **Проверка:** EditMode **19/19**,
  PlayMode **13/13**; Release/Pilot v2.1.0; скриншоты
  `Artifacts/screenshots/v2-{start,pick,shovel,jackhammer,drill,cutter,dynamite,shadow,tunnel}.png`;
  `-perfProbe`: FPS ≈740, draw calls 6761. Детали и допущения — в журнале
  `gamedesign/DEVELOPMENT_PLAN.md`.
- **«Сердце горы» v2.2 (16.12.2026):** гора увеличена в 8 раз — 104×76×104
  вокселей (52×38×52 м, ≈156 тыс. твёрдых, ≈312 кг золота, 447 секций, 10 жеод,
  пещеры r 3,2–3,8 полностью под поверхностью, 45 тыс. квадов); мир ×1,8 (поляна
  ±40 / −38…54, лагерь/деревья/декор масштабированы), `MountainLayout` считает
  находки/самородки от пола пещер. «Прозрачная гора» закрыта полностью:
  пересборка соседних секций, капсула `EyeHeight + 0,32` (глаз не на кромке),
  каменные материалы двусторонние (`_Cull = 0`). Тело игрока только тенью:
  шейдер `GoldTon/ShadowOnly` + материал `ShadowBody` (не видно от первого лица
  никогда, но тень двигается). Модели из интернета (CC0, Quaternius/Poly Pizza):
  кирка `PickaxeWood.obj` (+ атлас, материал `PickaxeWoodMat`) и лопата
  `Shovel.obj` в первом лице (`InstantiateLocalModel`). Цены ×1,5 (55 покупок =
  299 925 dg ≈ 30 кг при ≈312 кг в горе). **Проверка:** EditMode **21/21**,
  PlayMode **13/13**; Release/Pilot v2.2.0; скриншоты
  `Artifacts/screenshots/v3-{big-start,shadow-only,pick-real-model,shovel-real-model}.png`;
  `-perfProbe`: FPS ≈293 (было ≈740 — оптимизировать draw calls). Детали — в
  `gamedesign/DEVELOPMENT_PLAN.md`.
- **«Сердце горы» v2.3 (16.12.2026):** прыжок с инерцией в воздухе
  (`_horizontalVelocity`, `AirControlAcceleration = 7 м/с²`), приседание `Ctrl`/`C`
  (капсула 1,97→1,15 м, камера 1,65→0,98 м, ×0,55 скорости, проверка потолка,
  подсказка `CTRL Присесть`); навыки — 5 рангов с ценой 1,1,2,2,3 очка и новыми
  бонусами, баннер-объяснение венцов Q/F/R; компактные суммы
  `HudFormatting.FormatGoldCompact` («24 г», «1,2 кг», подпись «золото»);
  окна «Снаряжение»/«Навыки» закрываются кликом вне окна + крестик «✕»; карточки
  с иконками слотов HUD, короткими именами и переработанной кнопкой/типографикой;
  кристаллы только глубже 3,5 м (`Crystals_AreDeepInside_NotOnTheSurface`).
  **Проверка:** EditMode **24/24**, PlayMode **15/15**; Release/Pilot v2.3.0;
  скриншоты `Artifacts/screenshots/v4-{inventory,skills}.png`. Впереди (по
  отзыву, требует решения): рюкзак+дробилка+будки+тележки+лестницы, сюжет про
  Африку/воду и финальные кат-сцены, переработка целей, мультиплеер, стенд
  артефактов, замена остальных моделей инструментов.
- **«Сердце горы» v2.4 (16.12.2026, шаг «а» цикла добычи):** рюкзак с рудой
  (копим куски руды, золото — только после переработки; 250 + 150 за уровень
  12-й карточки «Рюкзак», 60 покупок = 305 505 dg; HUD `РЮКЗАК N / M`; при
  полном рюкзаке копать нельзя), дробилка под навесом и фура на дворе у лагеря
  (`YardView`: барабан крутится и корпус дрожит при переработке, по `E` у
  дробилки; по окончании +золото, тост «Переработано», фура с золотом уезжает и
  возвращается пустой), сохранение **v5** (миграция v4→v5, рюкзак в сейве).
  **Проверка:** EditMode **24/24**, PlayMode **15/15**; Release/Pilot v2.4.0;
  скриншоты `Artifacts/screenshots/v5-{yard,backpack-hud}.png`. Дальше: сюжет
  (Африка/вода, сатира, чёрный персонаж), финал с 3 фурами и деревней, Бог —
  одно восстановление горы в середине игры и после эпилога, цели, мультиплеер.
- **«Сердце горы» v2.5–2.6 (16.12.2026):** правки по отзыву + сюжет/финал.
  v2.5: присед реально опускает камеру (`FirstPersonWalker.UpdateShake` применяет
  базу каждый кадр, `CameraLocalHeight` в тестах); «Руки» первыми в «Снаряжении»,
  7 чипов в строке; одинаковая геометрия карточек всех вкладок, «Не хватает N г»
  под ценой, эффекты навыков переносятся, три карточки венцов Q/F/R с описанием
  (`-qaCrowns`); ПКМ-замах кирки 1,2 с (кольцо, отвод модели, ×0,6 ходьба;
  ранний отпуск — отмена, полный — тяжёлый удар ×1,55 радиус/×1,45 сила);
  плашка «+N руды · +X г» под рюкзаком; рюкзак 80 + 40/уровень (до 280);
  дробление 2–6,5 с с прогресс-баром на дробилке, пылью/искрами, усиленной
  тряской, звуками (цикл, монеты, фура), коллайдеры стоек навеса и фур,
  детализированные дробилка/фуры; твёрдость пластов растёт с глубиной до ×1,9
  (стартовая кирка не берёт глубокий гранит/базальт — «улучшите кирку или
  возьмите отбойник»); все 8 находок и 8 самородков — только в пещерах/зале
  Сердца. Исправлено: `_yard`/`_village` в `GameSession` стали `[SerializeField]`
  (без этого анимации двора в билде не запускались).
  v2.6: сюжетные карточки на новом старте (6 шт., озвучены) с объяснением
  азарта/глаза/дыхания; чёрный герой (тёмная кожа рук и головы); деревня у
  подножия (5 хижин, колодец, 4 жителя); **Бог один раз восстанавливает гору в
  середине игры** после вскрытия Сердца (экран «Бог проснулся», свежий
  `MountainGrid`, самородки, возврат в лагерь) и **второй раз после эпилога** по
  «Играть ещё»; финал — цель 11/11 «Три фуры» (60 кг отгруженного золота):
  катсцена с тремя фурами и поднимающейся водой в колодце, эпилог с Богом,
  статистика; сейв **v6** (shippedGoldDg, godRestored, finaleSeen, introSeen,
  миграция v4/v5→v6); `GoalSystem.GoalCount = 11`; голос — Microsoft Irina
  (Windows SPS), 8 WAV в `Assets/_Project/Audio/Voice/`. **Проверка:** EditMode
  **25/25**, PlayMode **18/18**; Release/Pilot **v2.6.0**; скриншоты
  `Artifacts/screenshots/v6-*.png`. Дальше: цели/инструменты, лестницы/тележки,
  стенд артефактов, мультиплеер.
- **Открытые вопросы к человеку:** принять пивот и допущения (размеры горы и
  баланс ≈160 кг, 10 целей, 11 карточек, формулировки «Фонарь»/«Крепкая
  обувь», езда по пещерам, звуки прежние); что дальше — визуальный/звуковой
  полиш, оптимизация draw calls, новые находки/комнаты, локализация. Прежние
  вопросы (GDD v1.2 по реке, Approval 2) потеряли актуальность.
- Закрывая этап, обновлять `gamedesign/DEVELOPMENT_PLAN.md` и этот раздел.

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
- **События:** C#-события как свершившиеся факты (`GoldChanged`, `ToolChanged`,
  `HudStateChanged`, `GoalCompleted`, `LevelGained`, `UpgradePurchased`,
  `SkillChanged`, `BlockDug`, `Collapsed`, `Exploded`, `ArtifactCollected`,
  `CrystalBroken`); подписка и отписка — в `OnEnable`/`OnDisable` (или
  `OnDestroy`) владеющего объекта.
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
