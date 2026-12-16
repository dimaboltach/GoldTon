# Архитектура GoldTon · «Намыть тонну»

Долговечные технические границы проекта. Игровая логика и числа — в
`gamedesign/GDD.md` (v1.1); этапы — в `gamedesign/DEVELOPMENT_PLAN.md`.
Состояние на 16.12.2026: этап 3 (MVP «Верховье», срезы 3.1–3.4) реализован.

## Стек

- Unity 6000.7.0f1, URP 17.7.0, Input System 6.7.0, UI Toolkit (runtime),
  Test Framework 1.9.0, официальный Unity CLI + `com.unity.pipeline`.
- Без UGUI/TextMeshPro, Cinemachine, Newtonsoft JSON, HDRP, DOTS, Addressables.
- Сборки: `Game.Runtime`, `Game.Editor`, `Game.Tests.EditMode`,
  `Game.Tests.PlayMode` — ровно четыре; подробности в
  `.agents/global-agent-rules/pipelines/unity-testing-asmdefs.md`.

## Сцены и композиция

- `Assets/_Project/Scenes/Act01_Verkhovye.unity` — единственная игровая сцена
  «Верховье» (собирается из кода `Act01SceneBuilder.Build()`, меню
  `GoldTon/Act 01/Rebuild Scene (Style Pilot)`): 3 залежи 10×5 + богатый карман
  3×1 на северном берегу (настил-рампа `NorthRamp`, проходимый `NorthBankTop`),
  12 самородков, 3 площадки желобов, лагерь, лес, река с `WaterFlow`,
  постобработка `StagePostProfile.asset` (Bloom/Vignette), `Dynamic`
  (шаблоны кучи и мини-самородка, `GoldenFish`), `StageAudio`, `StageFx`,
  `HUD` (`UIDocument` с `HudView` и `MenuView`), `PostVolume`.
- `GameSession` на корне сцены — композиционный корень: держит `[SerializeField]`
  ссылки на объекты сцены и презентеры, создаёт обычные C#-правила и связывает
  их. Никаких статических синглтонов, `ServiceLocator`, `EventBus`, DI и
  `FindObjectOfType` в горячем коде.
- MonoBehaviour — тонкий слой: ввод, `CharacterController`, коллайдеры,
  триггеры, звук, частицы, UI-привязки, view-модели. Детерминированные правила —
  обычные C#-классы без зависимости от жизненного цикла Unity, тестируются в
  EditMode: `EconomyRules`, `GoldLedger`, `DepositGrid`, `SluiceCycle`,
  `PlayerProgression`, `GoalSystem`, `ActiveSkills`, `FishEvent`, `HeapStore`,
  `SaveStore`/`SaveData`.
- События — C#-события как свершившиеся факты: `GoldCredited`, `GoldChanged`,
  `ToolChanged`, `HudStateChanged`, `SluiceChanged`, `CellChanged`,
  `ProgressChanged`, `LevelGained`, `GoalCompleted`, `UpgradePurchased`,
  `SkillChanged`, `ToastRequested`, `EffectsChanged`, `ToolUnlockChanged`,
  `FishAppeared`/`FishEscaped`/`FishCaught`. Подписка/отписка — в
  `OnEnable`/`OnDisable` владеющего объекта. UI обновляется только по событиям
  (исключение — таймеры эффектов: `GameSession` поднимает `EffectsChanged` раз в
  отображаемую секунду).

## Данные и экономика

- `ScriptableObject` — для общих авторских данных и каталогов: `BalanceConfig`
  (пороги, цены, длительности, выдача), `UpgradeCardDef`, `SkillNodeDef`,
  `GoalDef`, `DepositDef`, `EquipmentDef`. Локальные параметры компонентов
  остаются в компонентах/префабах, а не превращаются в глобальные конфиги.
- Экономика — только целые: золото и монеты в `dg` (`long`, 1 г = 10 dg =
  10 монет), бонусы в `bp`, опыт в `int`. Формулы: `creditedDg`, длительность
  `base / (1 + Σbp / 10000)`, `xpFromGold = totalGoldDg / 10`.
- `SaveData` v2 (`GoldTon.Save`) — снимок прогресса (экономика, XP/уровни/очки
  1–20, апгрейды, ранги навыков, цели и счётчики, ячейки 7 залежей с флагами
  `softened` для глины/плотного гравия, самородки, кучи, желоб с
  загрузками/концентратом, рыбка, позиция/поворот игрока, время игры).
  `SaveStore` — `Application.persistentDataPath/save_v1.json` +
  `save_v1.bak.json`, временный файл + `File.Replace` (атомарно), откат на
  `.bak`, при повреждении обоих — `Failed` (новая игра + тост); v1 читается и
  мигрирует в v2 (без `softened` ячейки остаются твёрдыми), версии вне 1…2
  отклоняются. Загрузка — в `GameSession.Awake`, автосейв — по событиям,
  каждые 30 с, при потере фокуса и выходе. Настройки (громкости,
  чувствительность, инверсия Y, полный экран) — в `PlayerPrefs` (`gt_*`).
  Незавершённая порция лотка возвращается в источник в снимке сохранения;
  лихорадка/кулдауны не сохраняются.
- Материалы залежей (`DepositMaterial`: песок, гравий, глина, плотный гравий,
  галька) и размягчение — в `DepositGrid` (чистые правила, EditMode-тесты);
  `DepositView` показывает размягчённые ячейки ниже. Инструменты 4–5 (`ToolId.
  Ejector`, `ToolId.Hydromonitor`) открываются после 1 кг; их длительности и
  радиусы — в `BalanceConfig`, ввод/подсказки — в `PlayerTools`, правила
  (`SoftenCell`, `SoftenCellsInRadius`, `TakeEjectorPortionFromCell`) — в
  `GameSession`. Завал между «Верховьем» и «Порогом» — объект сцены `Act2Gate`
  (включается/выключается `GameSession` по цели 7).
- Активные венцы и «лихорадка» — `ActiveSkills` (таймеры, КД с момента
  активации, бонусы к скоростям/движению); эффективные скорости/выдача считаются
  в `GameSession` (`PanWashSeconds`, `ShovelDigSeconds`, `SluiceWashSeconds`,
  `CreditPanGold`, `TryAddSluiceLoad`, `TryCollectNugget`) с учётом
  `ActiveSkills.ToolSpeedBonusBp` и `IsFeverActive`.

## Runtime UI

- Только UI Toolkit: `UIDocument` + `PanelSettings`, структура UXML, стили USS,
  привязки C#. UGUI/TMP не используются.
- Пайплайн с двумя согласованиями: финальный HTML/CSS/JS в
  `Artifacts/ui-prototypes/` → Approval 1 → перенос в UXML/USS/C# → Approval 2.
- Мокап GDD 4.3 — layout-контракт на 95 %. UI не строится и не опрашивается в
  `Update`; обновления — по событиям/изменению состояния. Input isolation: в
  меню активна UI-карта и свободный курсор, в мире курсор захвачен.

## Ассеты и лицензии

- `Assets/ThirdParty/<PackName>/` — только бесплатные для коммерции ассеты
  (CC0/CC BY/OFL) по `gamedesign/GoldTon_Assets.md`; исходники загрузок —
  `Artifacts/downloads/` (вне git), лицензии — `Docs/licenses/`, журнал —
  `Docs/CREDITS.md`.
- Сцена использует ассеты `Assets/ThirdParty/` (Kenney Nature Kit, Quaternius,
  OGA, ambientCG, Kenney Audio/Particles, game-icons.net, Rubik — в HTML).
  Сгенерированные в проекте ассеты: `Assets/_Project/Art/Generated/`
  (`GoldPan.asset`, `GoldPanSand.asset`, `HeapDome.asset`, `WaterRipples.png`),
  материалы `Assets/_Project/Materials/Stage1/`. Иконки HUD — копии
  `Assets/_Project/UI/Icons/`.
- Шрифт UI Toolkit — встроенный (Rubik FontAsset скриптом не сохраняется;
  остаётся долгом).

## Журнал персистентности

- **Система:** сохранение одиночного слота (`SaveStore`/`SaveData` v2, миграция с v1).
- **Что хранится:** экономика (`totalGoldDg`, `coins`), прогрессия (`xp`,
  `level`, `earnedPoints`, `spentPoints`, `goldXpApplied`, уровни 5 апгрейдов,
  ранги 15 навыков), цели (индекс, 9 флагов, счётчики, `goalSoftenRegistered`,
  `fishCaught`), мир (порции и флаги размягчения ячеек 7 залежей, собранные
  самородки, динамические мини-самородки, кучи
  с порциями, желоб: площадка, загрузки с остатком времени, концентрат,
  `washedLoadsCount`), флаги первых использований/бонуса закрытия/кармана,
  стадия и таймер рыбки, позиция/поворот игрока и камеры, время игры.
- **Когда пишется:** цель, покупка, навык/сброс, установка/удаление желоба,
  сбор концентрата, поимка рыбки, вскрытие кармана, каждые 30 с, потеря фокуса,
  выход, «Выйти», периодический и явный `SaveNow`.
- **Что не сохраняется:** лихорадка, активные венцы и кулдауны (сбрасываются),
  незавершённая порция лотка (возвращается в источник в снимке), настройки
  (отдельно в `PlayerPrefs`), выбранный инструмент (старт с рук).
- **Восстановление:** `GameSession.Awake` → `SaveStore.Load()` → `ApplySaveData`
  (правила восстанавливаются без событий, затем `Start` рассылает события HUD);
  позиция игрока проверяется на границы и пересечение с геометрией, иначе
  респавн у лагеря; при повреждённом сохранении — `.bak`, иначе новая игра с
  тостом.
- **Версия/миграции:** `version = 2` (v1 → v2: флаги размягчения ячеек,
  `goalSoftenRegistered`, `porogBonusGranted`; без них — значения по умолчанию);
  версии вне 1…2 отклоняются (откат на `.bak` или новая игра); миграции для
  будущих версий — по мере изменения схемы.
