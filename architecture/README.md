# Архитектура GoldTon · «Намыть тонну»

Долговечные технические границы проекта. Игровая логика и числа — в
`gamedesign/GDD.md` (v1.1); этапы — в `gamedesign/DEVELOPMENT_PLAN.md`.

## Стек

- Unity 6000.7.0f1, URP 17.7.0, Input System 6.7.0, UI Toolkit (runtime),
  Test Framework 1.9.0, официальный Unity CLI + `com.unity.pipeline`.
- Без UGUI/TextMeshPro, Cinemachine, Newtonsoft JSON, HDRP, DOTS, Addressables.
- Сборки: `Game.Runtime`, `Game.Editor`, `Game.Tests.EditMode`,
  `Game.Tests.PlayMode` — ровно четыре; подробности в
  `.agents/global-agent-rules/pipelines/unity-testing-asmdefs.md`.

## Сцены и композиция

- `Assets/_Project/Scenes/Act01_Verkhovye.unity` — игровая сцена «Верховье»
  (пока это шаблонная сцена URP с камерой/светом; наполнение — этап 1).
- `GameSession` на корне сцены — композиционный корень: держит `[SerializeField]`
  ссылки на объекты сцены и презентеры, создаёт обычные C#-правила и связывает
  их. Никаких статических синглтонов, `ServiceLocator`, `EventBus`, DI и
  `FindObjectOfType` в горячем коде.
- MonoBehaviour — тонкий слой: ввод, `CharacterController`, коллайдеры,
  триггеры, звук, частицы, UI-привязки. Детерминированные правила — обычные
  C#-классы без зависимости от жизненного цикла Unity, тестируются в EditMode.
- События — C#-события как свершившиеся факты (`GoldCredited`, `GoalCompleted`,
  `LevelGained`, `UpgradePurchased`, `SkillChanged`, `CellChanged`,
  `SluiceChanged`, `FishEventChanged`). Подписка/отписка — в `OnEnable`/`OnDisable`
  владеющего объекта.

## Данные и экономика

- `ScriptableObject` — для общих авторских данных и каталогов: `BalanceConfig`
  (пороги, цены, длительности, выдача), `UpgradeCardDef`, `SkillNodeDef`,
  `GoalDef`, `DepositDef`, `EquipmentDef`. Локальные параметры компонентов
  остаются в компонентах/префабах, а не превращаются в глобальные конфиги.
- Экономика — только целые: золото и монеты в `dg` (`long`, 1 г = 10 dg =
  10 монет), бонусы в `bp`, опыт в `int`. Формулы: `creditedDg`, длительность
  `base / (1 + Σbp / 10000)`, `xpFromGold = totalGoldDg / 10`.
- `GameState` — снимок прогресса (валюта, уровни, апгрейды, навыки, цели,
  состояние мира). Сохранение (вне этапа 1) — версионированный JSON (`JsonUtility`
  + DTO), атомарная запись, `.bak`, миграции.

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
- На этапе 1 ассеты не используются: серый прототип на примитивах и стандартных
  URP-материалах.

## Журнал персистентности

_Пока пусто: сохранение появится на этапе 3 MVP; требования — GDD 14._
