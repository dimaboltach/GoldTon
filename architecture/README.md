# Архитектура GoldTon · «Сердце горы»

Долговечные технические границы проекта. Состояние на 16.12.2026: пивот
«Сердце горы» (v2.0.0) — огромная воксельная гора с органической поверхностью,
пещерами, жилами, кристаллами, находками и Сердцем горы; река, лоток, желоб,
рыбка и насыпи прежней игры «Намыть тонну» сняты. Журнал решений и допущений —
`gamedesign/DEVELOPMENT_PLAN.md`. `gamedesign/GDD.md` (v1.1) описывает прежнюю
концепцию и для новой игры служит лишь ориентиром.

## Стек

- Unity 6000.7.0f1, URP 17.7.0, Input System 6.7.0, UI Toolkit (runtime),
  Test Framework 1.9.0, официальный Unity CLI + `com.unity.pipeline`.
- Без UGUI/TextMeshPro, Cinemachine, Newtonsoft JSON, HDRP, DOTS, Addressables.
- Сборки: `Game.Runtime`, `Game.Editor`, `Game.Tests.EditMode`,
  `Game.Tests.PlayMode` — ровно четыре; подробности в
  `.agents/global-agent-rules/pipelines/unity-testing-asmdefs.md`.

## Сцены и композиция

- `Assets/_Project/Scenes/Act01_Verkhovye.unity` — единственная игровая сцена
  (имя файла и путь сохранены от прежней игры; собирается из кода
  `Act01SceneBuilder.Build()`): поляна с травой и тропой, лагерь, лес, дальние
  холмы, воксельная гора (`MountainView`), 8 находок (`ArtifactView`),
  8 самородков (`NuggetView`), шаблон динамита, игрок с киркой и шахтёрским
  фонарём, `StageFx`, `StageAudio`, `HUD` (`UIDocument` с `HudView` и
  `MenuView`), `PostVolume`, `PilotPerfProbe`.
- `GameSession` на корне сцены — композиционный корень: держит
  `[SerializeField]`-ссылки и создаёт обычные C#-правила (`MountainGrid`,
  `GoldLedger`, `PlayerProgression`, `GoalSystem`, `ActiveSkills`, `SaveStore`).
  Никаких статических синглтонов, `ServiceLocator`, `EventBus`, DI и
  `FindObjectOfType` в горячем коде.
- MonoBehaviour — тонкий слой: ввод, `CharacterController`, коллайдеры, звук,
  частицы, UI-привязки, меши. Детерминированные правила — обычные C#-классы без
  зависимости от жизненного цикла Unity, тестируются в EditMode.
- События — C#-события как свершившиеся факты: `GoldChanged`, `ToolChanged`,
  `HudStateChanged`, `ProgressChanged`, `LevelGained`, `GoalCompleted`,
  `UpgradePurchased`, `SkillChanged`, `ToastRequested`, `EffectsChanged`,
  `ToolUnlockChanged`, `BlockDug`, `Collapsed`, `Exploded`, `ArtifactCollected`,
  `CrystalBroken`. Подписка/отписка — в `OnEnable`/`OnDisable` владеющего
  объекта. UI обновляется только по событиям.

## Гора и копание

- `MountainGrid` (`GoldTon.World`) — чистые данные и правила: 104×76×104 вокселя
  по 0,5 м (52×38×52 м, ≈156 тыс. твёрдых вокселей, ≈312 кг золота), `Origin (−26, 0, −18)`,
  центр `(0, 0, 8)`, высота ≈34 м; детерминированная генерация (seed 7401):
  value-noise, пласты от поверхности вниз (`RockMaterial`: `Soil, Sandstone,
  Clay, Shale, Granite, Basalt, GoldVein, Crystal, HeartGold`), золотые жилы,
  10 жеод кристаллов, пещеры с туннелями (r 3,2–3,8 м, полностью под
  поверхностью) и камера «Сердце горы» с ядром `HeartGold` на пьедестале из
  жилы. Твёрдость и золото вокселя — `RockCatalog` (`VoxelGoldDg` детерминирован).
  `MountainLayout` вычисляет позиции 8 находок и 8 самородков от пола пещер и
  склонов.
- `DigSphere(center, radius, power)` — ближайший твёрдый воксель всегда
  откалывается, радиус сферы `radius · clamp(power / hardness, 0,22, 1,3)`.
  После копания: `SettleSoftRock` (почва осыпается вниз по колонкам в
  пределах копания) и `CollapseUnsupported` (BFS от `y = 0`: оторванная от
  земли порода обваливается; `HeartGold` не обваливается; золото обвала
  зачисляется). Пещеры открываются, когда копание задевает пещерный воздух
  (`OpenedCaveMask`). `DigResult` несёт всё для `GameSession`: воксели, первое
  золото, жилы/кристаллы/сердце, обвал, рекорд глубины, грязный bbox.
  `EncodeMaterials`/`ApplySnapshot` — компактный RLE-снимок для сохранения.
- `SurfaceNetsMesher` — органическая поверхность: одна вершина на смешанный
  куб (surface nets, джиттер), плоские квады на смену знака, подмеши 1..9 по
  материалам; `Build(grid, sx, sy, sz)` для секции 8³ (с бортом в 1 воксель).
  `CreateDebrisRockMesh` — 20-гранные икосаэдровые обломки.
- Пересборка после копания (`SurfaceNetsMesher.SectionSpanForVoxels`) всегда захватывает
  секции по обе стороны границы вокселя, иначе устаревшие грани соседа дают дыры «сквозь гору».
- `MountainView` — ленивые секции 13×10×13 (непустых 447): `MeshRenderer`
  (9 материалов) + `MeshCollider`; `Initialize()`, `Dig()` (подсказка материала,
  `DigSphere`, перестройка затронутых секций, спавн физических обломков с
  затуханием и удалением через ~5 с, максимум 42), `RebuildWithGrid(grid)` после
  загрузки. Визуальные материалы — `Materials/Stage1/Rock{Soil,Sandstone,Clay,Shale,
  Granite,Basalt,GoldVein,Crystal,HeartGold}.mat`; все они **двусторонние**
  (`_Cull = 0`), чтобы камера никогда не видела «сквозь гору».

## Экономика, прогрессия, цели

- Только целые числа: золото и монеты в `dg` (`long`, 1 г = 10 dg = 10 монет),
  бонусы в `bp`, опыт в `int`. Формулы — `EconomyRules`.
- `BalanceConfig` (ScriptableObject) — пороги уровней 1–20 (100 … 70 000 XP),
  цены 14 карточек апгрейдов в монетах (рост ×2,0 за уровень, «Рюкзак» ×1,5;
  75 покупок = 33 816 монет ≈ 33,8 кг золота при ≈312 кг в горе), награды за
  цели. `ToolCatalog`/`ToolId` — 7 слотов (`Hands, Pick,
  Shovel, Jackhammer, Dynamite, Drill, Cutter`), базовые скорость/радиус/мощь,
  штраф тяжёлого инструмента, таблица эффективности по породам (10000 bp = 100 %:
  кирка-универсал, лопата-рыхлое, отбойник-гранит/базальт, бур-жилы/кристаллы,
  резак-Сердце), порог `MinPowerToBreak` 0,40 (слабым инструментом твёрдую
  породу не разбить), `BestToolFor` для подсказок, `UpgradeCardIndex` —
  соответствие слот ↔ карточка улучшения. Инструменты после кирки открываются
  покупкой карточки (уровень 1): `GameSession.IsToolUnlocked` смотрит уровень
  карточки, `OnUpgradePurchased` шлёт тост и `ToolUnlockChanged`.
- `PlayerProgression` — уровни 1–20 (19 очков), 14 карточек (13 × 5 + «Рюкзак»
  × 10 = 75 покупок; 7 инструментов, «Снаряжение»: Фонарь, Крепкая обувь,
  Рюкзак, Прыжок, Бег; «Удача»; у карточек есть строка роли `Role`), 15 навыков
  (пассивные — 5 рангов с ценой 1,1,2,2,3 очка, `PassiveRankCosts` /
  `GetNextSkillCost`) и 3 венца Q/F/R + венец ветки, бонусные очки за вехи
  (цели 2, 6, 9, 10).
- **Рюкзак, дробилка и двор (`YardView`, шаг «а» цикла добычи):** копание кладёт
  руду в рюкзак (`GameSession.BackpackCount/BackpackGoldDg`, вместимость
  `PlayerProgression.BackpackCapacity` = 80 + 40 за уровень карточки «Рюкзак», до 480)
  вместо мгновенного зачисления золота; при полном рюкзаке инструменты не бьют, а
  большой урон (динамит) обрезается по свободному месту.
  На дворе у лагеря — дробилка (E в радиусе 3,4 м: `TryStartCrushing`, барабан
  крутится, корпус дрожит, длительность 1,2–6 с, по окончании золото
  зачисляется, фура `DispatchTruck` уезжает с золотом и возвращается пустой).
  Незавершённая переработка не сохраняется (руда остаётся в рюкзаке).
- **Движение (`FirstPersonWalker`):** на земле прямое управление, в воздухе
  сохраняется горизонтальная скорость (`_horizontalVelocity`, ограниченное
  управление 7 м/с²); приседание `Ctrl`/`C` (капсула 1,97→1,15 м, камера
  1,65→0,98 м, ×0,55 скорости, проверка потолка `HasHeadroom`).
- **Деньги в UI:** `HudFormatting.FormatGoldCompact` — «24 г», «13,6 г», «1,2 кг»;
  в HUD кошелёк подписан «золото». Окна «Снаряжение»/«Навыки» — модальные: клик
  по фону вне окна и крестик «✕» закрывают их (`RegisterBackdropClose`).
- **Первый взгляд:** `FirstPersonViewTools` — 7 моделей инструментов под общим
  пивотом (активна только выбранная) с собственными анимациями взмаха; кирка —
  low-poly модель Quaternius `PickaxeWood.obj` (CC0, атлас, материал
  `PickaxeWoodMat`), лопата — `Shovel.obj` (Quaternius, CC0); отбойник, динамит,
  бур, резак и руки — примитивы. Модели ставятся `InstantiateLocalModel`.
  `FirstPersonBody` — тело шахтёра (~23 примитива) на корне игрока: все его
  рендереры используют шейдер `GoldTon/ShadowOnly` (`Shaders/ShadowOnly.shader`,
  только ShadowCaster-проход), поэтому игрок **никогда не видит своё тело**, но
  оно существует и отбрасывает реальную движущуюся тень (конечности качаются при
  ходьбе). Фонарь на камере не светит на тело и view-модели (`cullingMask`).
  Капсула `CharacterController` выше глаз на 0,32 м, каменные материалы
  двусторонние (`_Cull = 0`) — камера не может увидеть «сквозь гору».
- `GoalSystem` — 10 целей строго по порядку с ретро-зачётом (Первый удар,
  Первое золото, Золотая жила, Тайны внутри, Первая находка, Глубже, Килограмм,
  Кристаллы, Коллекционер, Сердце горы). После последней — финальный экран.
- `ActiveSkills` — таймеры венцов Q «Забойный азарт», F «Золотой глаз»,
  R «Второе дыхание»; эффективные бонусы считает `GameSession`.

## Runtime UI

- Только UI Toolkit: `UIDocument` + `PanelSettings`, структура UXML, стили USS,
  привязки C#. UGUI/TMP не используются.
- `HudView` — цель N/10, «ДОБЫТО · г · глубина», монеты, уровень/XP, 7 слотов
  инструментов, подсказки, тосты, эффекты. `MenuView` — `Esc`-меню, вкладки
  «Снаряжение»/«Навыки»/«Удача», финальный экран, настройки в `PlayerPrefs`
  (`gt_*`), пауза при потере фокуса. QA-флаги: `-finalScreen`, `-noHud`,
  `-perfProbe`, `-qaPose x y z yaw pitch`.
- UI не строится и не опрашивается в `Update`; обновления — по событиям.

## Ассеты и лицензии

- `Assets/ThirdParty/<PackName>/` — только бесплатные для коммерции ассеты
  (CC0/CC BY/OFL) по `gamedesign/GoldTon_Assets.md`; лицензии —
  `Docs/licenses/`, журнал — `Docs/CREDITS.md`.
- Сцена использует ассеты `Assets/ThirdParty/` (Kenney Nature Kit, Quaternius,
  OGA/Kenney Audio, Kenney Particles). Сгенерированные в проекте ассеты:
  материалы `Assets/_Project/Materials/Stage1/`, иконки HUD
  `Assets/_Project/UI/Icons/` (включая новые `icon-{pick,jack,dynamite,drill,
  cutter}.png`). Шрифт UI Toolkit — встроенный.

## Журнал персистентности

- **Система:** сохранение одиночного слота (`SaveStore`/`SaveData` v4).
- **Сюжет и финал (`VillageView`, `MenuView`, v2.6):** `MenuScreen.Intro` (6 озвученных карточек, `introSeen`), `MenuScreen.God` (одно восстановление горы в середине игры после Сердца: `CompleteGodRestore` → свежий `MountainGrid`, `RebuildWithGrid`, самородки, возврат в лагерь, `godRestored`), цель 11/11 `GoalTrucks` (60 кг отгруженного = `GameSession.ShippedGoldDg`, 20 кг на фуру), катсцена финала `StartFinaleCutscene` → `YardView.PlayFinaleConvoy()` + `VillageView.PlayWaterArrival()` + `ShowGod(true)` + доворот камеры `FirstPersonWalker.LookTowards` → `FinaleReady` → `MenuScreen.Final` (эпилог); «Играть ещё» → `ContinueAfterFinale()` (второе восстановление горы, вода остаётся). `StageAudio` играет цикл дробления, звуки отгрузки/фур и озвучку (`PlayVoice`). QA-флаги: `-qaCrowns`, `-qaWater`, `-qaGodFigure`, `-qaGod`, `-qaConvoy`, `-skipIntro`.
- **v2.7 (экономика и подача):** `GoldLedger` разделяет золото (`TotalGoldDg`, `AddGoldSold`, показ в кг через `HudFormatting.FormatGoldKg`) и деньги (`Coins`, `AddMoney`, `TrySpendCoins`); `EconomyRules.GoldToMoney` (10 dg = 1 монета); цены `PlayerProgression` в монетах. `VillageView` — кино-павильон (`Stage` скрыт, `CinematicCamera`, `BeginIntroShot`/`BeginFinaleShot`/`EndCinematic`/`PreviewFinaleShot`); `GameSession` ведёт интро-фильм (`IntroFilmActive`, `FinishIntroFilm`), финальную катсцену из двух фаз (`FinaleVillageSwitchSeconds = 3,8 с`, всего 9 с), шаги подсказок (`TutorialStep`, `DismissTutorialTip`); `HudView` рисует `coach-tip` со стрелкой и прячет `hud-root` во время фильмов; `MenuView` — экраны `Quests` (J) и `Almanac` (H, 5 разделов); `YardView` ведёт фуру по Catmull-Rom петле вперёд (`LeavePath`/`ReturnPath`). Сейв v7 (`tutorialStep`), миграции v4/v5/v6.
- **v2.8 (ассеты, фильмы, кооп):** `Act01SceneBuilder` использует Kenney Car Kit `/Factory Kit` (`KenneyVehiclesFolder`, материалы `KenneyCarMat`/`KenneyFactoryMat`) для фуры и дробилки; `MountainView` спавнит обломки как визуальные объекты без коллайдеров (слой 2, кинематическое падение/отскок/затухание); `Editor/FilmRenderer` рендерит кадры фильмов, `UI/FilmPlayer` играет `StreamingAssets/Films/{IntroFilm,FinaleFilm}.mp4` (VideoPlayer→RenderTexture→OnGUI, фолбэк — `VillageView`); `Runtime/Network/NetworkSession.cs` — TCP-кооп (хост/клиент, WORLD/STATE/DIGREQ/DIG/BUY/INVEST/RESET, удалённые аватары), `GameSession` — методы `ExportCoopState/NetApplyState/NetApplyWorld/NetFinishClientJoin/ApplyNetworkDig/TryBuyUpgradeNet/TryInvestSkillNet/TryResetSkillsNet`; `MenuView` — экран `Network` (N), `HudView` — подсказка «N Сеть».
- **v2.9 (живые фильмы, растительность, кирка, кооп):** `FilmPlayer`/`FilmRenderer` и `StreamingAssets/Films` удалены; `VillageView.UpdateCinematicCamera` — 3-плановые кинопролёты (`IntroDurationSeconds = 8,5 с`, `FinaleDurationSeconds = 9,5 с`, `ShowGod` в финале); `GameSession.IsCinemaOverlayVisible/CinemaEyebrow/CinemaCaption`; `HudView.RefreshCinemaOverlay` и слой `cinema-overlay` в `Hud.uxml` (letterbox + подписи). `Act01SceneBuilder`: `BuildPickViewModel` (камера-basis, рога по X, масштаб 0,66), лес 105 деревьев + аллеи + роща за холмом + `PlaceSouthScatter`. `NetworkSession`: `Changed` подписан в `GameSession` (`OnNetworkChanged` → `CoopStateChanged`), `PLAYERS|n` и `_clientKnownPlayers` для `PlayerCount` на клиенте, `NetFinishClientJoin` смещает спавн клиента; флаги `-coopHost` / `-coopJoin <ip>` в `GameSession.Start`.
- **v2.10 (фон, ввод, кулдаун):** `Runtime/World/BackdropView.cs` — процедурный дальний фон (`Configure(Material[])`, подмеши: трава/тёмная трава/скала/тёмная скала/снег/ствол/листва тёмная-светлая-осенняя/вода/водопад/пена/облако/берег): рельеф 106×108, 12 массивов, скала-водопад с `WaterfallFlow`-анимацией, река/озеро, ~1100 деревьев, облака; `Act01SceneBuilder.BackdropMaterials` и fog 88–340; `BuildPickViewModel` — рога головы в плоскости «вперёд/вверх». `PlayerTools`: `_scrollAction` (`<Mouse>/scroll`) + `CycleTool`, `_waitForSecondaryRelease` и запрет замаха/кольца во время `_heavyCooldown`; `MenuView` — памятка «1–7 или колесо мыши».
- **v2.11 (дорога, деревья, луг, погода):** `RoadMap` (статическая карта дороги-продолжения: `Samples`, `HalfWidthAt`, `Distance`, `Nearest`, `SetHeights`, `BuildConvoyPath`); `BackdropView` выравнивает коридор (`TerrainHeightBase`/`TerrainHeight`/`BuildRoadHeights`), строит `BackdropRoad`, аллею (`AddRoadsideTrees`) и `SetCloudTint`; `YardView` ведёт конвой по `_convoyPath`. `ForestView` (`TreeSpec`, `TreeSpecies`, `Configure(Material[], TreeSpec[])`) — комбинированные меши `NearForest_0..3`; `MeadowView` (`Configure(Material[])`, меши `MeadowGround`/`MeadowGrass`, скрытие по `GameSession.IsFilmPlaying`); `WeatherView` (`WeatherKind`, `Configure(Light, BackdropView, Material)`, `CycleWeather()`, `TimeHours/TimeLabel/WeatherLabel/IsNight`, `-qaTime`, `-qaWeather`), `GameSession.Weather`, `PlayerTools` — клавиша `T`; `HudView.RefreshSkyChip`, `sky-chip` в `Hud.uxml`/`Hud.uss`.
- **v2.12 (звук дождя, асфальт, гора, жители, время/погода, пар):** `StageAudio.CreateRainClip/UpdateWeatherAudio`; `Asphalt`/`RoadPaint` (`YardRoad`, `BackdropView.BuildRoad` с юбками/разметкой); `MountainGrid.Generate` (новая форма + `ShoulderHeight`/`SurfaceNoise`), `SurfaceNetsMesher.FaceMaterial` + 10-й подмеш `RockGrass` (`SectionMeshData.Submeshes.Length = RockCatalog.Count`), `MountainView` (10 материалов); `BuildVillager` пивоты (`LegLPivot/LegRPivot/ArmLPivot/ArmRPivot`), `VillageView.Update` (ходьба по кольцам, камера на `Time.unscaledDeltaTime`, крупный план по `faceDir`); `WeatherView` (`DayLengthSeconds = 1440`, `TimeLabel` `ЧЧ:00`, редкая погода, интенсивности для звука); `BackdropView.SetupMist/UpdateMist`; `MenuView` без «★ ».
- **v2.12.1 (кольцевая дорога):** `BackdropView.YardLoopControl`/`SampleLoop`/`BuildYardLoop` (кольцевая асфальтовая лента вокруг холма, входит в меш `BackdropRoad`), усиленный apron `TerrainHeightBase`; `RoadMap.HalfWidthAt` 4,2→3,3; `YardView.LeavePath/ReturnPath` по кольцу; удалён `YardRoad`-бокс в `Act01SceneBuilder`, уменьшены `HillockA/B` и `HillockTrees`, фонари вынесены к x = −12/+12,4; `MeadowView.IsExcluded` x ±12,8 / z ≤ −24,15.
- **v2.12.2:** `Act01SceneBuilder.IsOnOrNearRoadNetwork` + ранний выход в `AddDetailedTree`; `BackdropView.IsTreeSpot` (прямоугольник кольца), `AddRoadsideTrees` с i=16, расширенный apron `TerrainHeightBase` (|x| ≤ 16, z до −61/плавно −73).
- **v2.12.3:** `YardView.EnsureRoadPaths/ApplyArrivalTint/UpdateTruck` (полный маршрут фуры до горизонта и обратно, тайминги 15,5/2,4/16,5 с, `_pendingDispatch`), `GameSession` — `-qaTruck`.
- **v2.13:** `BackdropView.BuildBackdropGrass` (меш `BackdropGrass`), `WaterLevel = 0,18`, `Ground`/`PlayGround` в `Act01SceneBuilder.BuildTerrain`, `BackdropView.IsTreeSpot` (долина/вода), spacing-списки в `BackdropView` и `AddDetailedTree`; икосаэдровые клубки в `ForestView`/`BackdropView`; `PlayerTools.TickDigging` → `FirstPersonViewTools.ChargeProgress` для ЛКМ; `MerchantNpcView`, `BuildMerchant/BuildMerchantBody`, `GameSession.ConfigureMerchant/TalkToMerchant/ShopRequested/MerchantPosition`, `PlayerTools.TickMerchant/ApplyMerchantHint`, `MenuView.OnShopRequested`; плавный переход `SurfaceNetsMesher.FaceMaterial`; тише дождь в `StageAudio`.
- **v2.13.1:** `Neck` в `BuildMerchantBody`/`BuildVillager`; `merchant-bubble` в `Hud.uxml`/`Hud.uss`, `HudView.RefreshMerchantBubble`, `GameSession.MerchantPhraseText` (фраза в пузыре вместо тоста), `TalkToMerchant` без `ToastRequested`, `_shopOpenDelay = 2,0`.
- **v2.13.2:** `GameSession.TalkToMerchant` — мгновенный `ShopRequested`; `BackdropView` — материалы цветов 16–19 (`MaterialCount = 20`), `AddBackdropFlower`, кусты в `BuildBackdropGrass`.
- **v2.14:** `PlayerProgression` — `HandsAutoPickupBaseMeters/StepMeters`, `HandsAutoPickupRadiusMeters`, `HandsAutoPickupLevel`, `NuggetCrystalGoldBp += hands*1000`, `DescribeUpgradeEffect(6)`; `PlayerTools.TickMagnet`/`MagnetReachable`; `NetworkSession.AddPart` — `DestroyImmediate(collider)`.
- **v2.15:** `MenuView.OnInventoryPerformed` — `Tab` вне лавки вызывает `GameSession.NotifyShopOnlyHint()` (тост, кулдаун 2,5 с), `Inventory` открывается только по `ShopRequested` от торговца (`E`); окно «МАГАЗИН ТОРГОВЦА»; `HudView` — `E Магазин`; `StageAudio._rainClip`/`RainClip`, `ConfigureExtraClips(crush, truck, rainClip = null)`, громкость ×1.78 для записи; `Act01SceneBuilder.RainClipPath = Assets/ThirdParty/OGA/Ylmir/rain_loop.ogg` (Ylmir, CC0, 45 с, `3.ogg`).
- **v2.16:** `Act01SceneBuilder.BuildPlayer` — слой viewmodel 31 + `ViewModelCamera` (URP Overlay, `clearDepth`, `cameraStack` через `ConfigureUrpOverlayCamera`), `FinishModel` — тени Off; `BuildTorchTemplate`/`BuildLadderTemplate` + `GameSession.ConfigurePlaceables`; `SnowMaterials` → `WeatherView.Configure(..., snowMaterials)`; `WeatherView.SnowCover`/`SnowFillSeconds`/`SnowMeltSeconds`/`SetWeather`/`OnDestroy`; `StageAudio` — шаги только при `IsGrounded && !IsClimbing`, `FootstepCount`; `PlayerProgression.UpgradeCount = 14` (12 «Прыжок», 13 «Бег»), `JumpHeightBp`/`RunSpeedBp`/`JumpHeightMultiplier`/`RunSpeedMultiplier`; `FirstPersonWalker.JumpHeightMultiplier`/`IsClimbing`/`TryStartClimb`/`UpdateClimbing`/`FindLadderAbove`/`HasStepOffSpace`; `TorchLight`; `LadderView`; `GameSession.TryPlaceTorch`/`IsTooCloseToTorch`/`TryPlaceLadder`/`ReturnToStartPosition`/`StartPosition`/`Torches`/`Ladders`/`TorchCount`/`LadderCount`, `MinTorchSpacingMeters = 2.5`, `LadderHeightMeters = 4.0`, `LadderWidthMeters = 0.62`; `SaveData.placedTorches`/`placedLadders` (6 float на объект, Version 7); `MenuView` — пауза 9 рядов, «Вернуться на старт» (ряд 6); `HudView` — `G Факел`, `L Лестница`; `Hud.uss` — `card-icon--jump/run`.
- **v2.17:** `NetworkSession` — `DIGREQ` → `Strike(..., sender)`, `DIG|ownerId|…`, `SendCrushContribution`/`CRUSH`; `GameSession` — `ApplyNetworkDig(..., ownerId)`, `AddOreToLocalBackpack`, `ProcessDigResult(..., diggerId)`, `NetHostHandleCrush`, `NetApplyState` (локальный рюкзак не трогается; `skillsStart = 20 + UpgradeCount`, `flagsStart = skillsStart + SkillCount`), `TryStartCrushing`/`CompleteCrushing` (клиент шлёт CRUSH); `WeatherView` — `MountainSnowMaterials`, `IsShelteredByMountain`, `IsMountainSheltered`, `LightningCount`; `StageAudio` — `_hailClip/_birdsClip/_windClip/_thunderClips`, `ConfigureWeatherClips`, `EnsureWeatherLoop`, `UpdateWeatherLoop`, `RainLoopVolume/HailLoopVolume/BirdsLoopVolume/WindLoopVolume/ThunderPlayedCount`; `PlayerTools.UpdateAimHighlight/ClearAimHighlight`, подсказка «1 — взять руки (1)…»; `NuggetView/ArtifactView.IsHighlighted`; `Act01SceneBuilder` — `SnowMaterials`/`MountainSnowMaterials`, `HailClipPath/BirdsClipPath/WindClipPath/ThunderClipFolder`, `LoadClipOrWarn`.
- **v2.18:** `NetworkSession.BuildAvatar` — торговец-стиль (детализированная голова/чалма/туника/фартук, пивоты, кирка), `AddPart(..., Quaternion? localRotation)`, `SendPickupRequest`/`OnLocalPickupApplied`/`SendToolFirstUse`, обработчики `PICKUP`/`FIRSTUSE`; `GameSession` — `NetHostHandlePickup`/`ApplyNetworkPickup`/`NetHostHandleToolFirstUse`, клиентские `TryCollectNugget/TryCollectArtifact` через хост, `NetApplyState` → `ToolUnlockChanged`, `CreditGoldInternal`/`GrantXp` → `NotifyLocalStateChanged`; `SaveStore.DirectoryOverride`, `PlayModeTestUtils` — отдельный каталог сейва тестов.
- **v2.19:** `NetworkSession` — `TORCHREQ/LADDERREQ/TORCH/LADDER/WEATHER/WEATHERCYCLE`, `TryParsePlaceable/FormatPlaceable`, `SendPlaceablesToPeer`, `BuildWeatherLine`, `SendWeatherToPeers/ToPeer`, `NotifyHostWeatherChanged`, `SendTorchRequest/SendLadderRequest`, `OnLocalTorchPlaced/OnLocalLadderPlaced`, `SendWeatherCycleRequest`; `GameSession` — `ApplyNetworkTorch/ApplyNetworkLadder`, `ResetPlaceablesForJoin`, `RequestCycleWeather`, `NetHostHandleWeatherCycle`; `WeatherView` — `NetworkFollowHost`, `SetNetworkFollower`, `ApplyNetworkWeather` (kind/time/snow cover), snap on first host packet.
- **v2.20:** `PlayerTools.FindPlaceableAim`/`RayToSegmentDistance`, `HudDraft.SetRemoveRow` (Warning-подсказка «E — Удалить факел/лестницу»); `GameSession.TryRemoveTorch/TryRemoveLadder`, `NetHostHandleTorchRemove/NetHostHandleLadderRemove`, `ApplyNetworkTorchRemoved/ApplyNetworkLadderRemoved`; `NetworkSession` — `DELTORCH/DELLADDER/TORCHGONE/LADDERGONE`, `SendTorchRemoveRequest/SendLadderRemoveRequest`, `OnLocalTorchRemoved/OnLocalLadderRemoved`, `FormatVec3/TryParseVec3`.
- **v2.21:** `GameSession.ValidateTorchSupport` (опора факела, `_torchSupportTimer` 0,25 с; вызов из `ProcessDigResult` и `Update`), `SpawnDynamiteCharge` + `SpawnRemoteDynamiteCharge`; `DynamiteVisual`; `NetworkSession` — `DYNAMITEREQ/DYNAMITE` (`OnLocalDynamitePlaced`, `SendDynamitePlaced`), `RemoteAvatar.ToolModels`, `BuildRemoteToolModels`/`NewToolRoot`, активация модели по `avatar.Tool` в `UpdateAvatars`.
- **v2.22:** `SurfaceNetsMesher` — снежный оверлей `SectionMeshData.SnowVertices/SnowTriangles` + `IsOpenToSky`; `MountainView` — `ConfigureSnowMaterial`, `_snowMaterial`, `TotalSnowTriangles`, `GetSectionSnowTriangleCount`, дочерний меш `Snow`; `WeatherView` — только `_mountainSnowMaterial` (альфа по `SnowCover`), удалены `MountainSnowMaterials/IsShelteredByMountain/IsMountainSheltered`; `StageAudio` — `BlizzardClip/BlizzardLoopVolume`, `_blizzardSource`, `ConfigureWeatherClips(..., blizzardClip = null)`, `Act01SceneBuilder.BlizzardClipPath = Assets/_Project/Audio/blizzard_loop.wav`; `GameSession` — `TorchLimitPerPlayer = 10`, `LadderLimitPerPlayer = 5`, `_torchOwners/_ladderOwners`, `LocalOwnerId`, `TorchRemaining/LadderRemaining`, `CountOwnedTorches/Ladders`, `GetTorchOwner/GetLadderOwner`, `NetHostHandleTorchRequest/NetHostHandleLadderRequest`, `ApplyNetworkTorch/Ladder(..., ownerId)`, `OnLocalTorchPlaced/LadderPlaced(..., ownerId)`, `CRUSHFX`/`TRUCK` (`SendCrushVisualRequest`, `OnLocalCrushStarted`, `ApplyNetworkCrushFx`, `OnLocalTruckDispatched`, `ApplyNetworkTruckDispatch`, `DispatchTruckGlobally`), `AddOreToLocalBackpack` clamp + `FlushBackpackOverflowToast`; `NetworkSession` — `TORCH|ownerId|…`/`LADDER|ownerId|…`, `CRUSHFXREQ/CRUSHFX/TRUCK`; `PlayerProgression` — `BackpackMaxLevel = 10`, `GetUpgradeMaxLevel`, `BackpackPriceGrowth = 1.5`, `TotalUpgradePurchases = 75`; `MenuView` — полосы уровней на всю ширину (`Hud.uss .pips/.pip`); `HudView.RefreshPlaceableChip` + `gear-chip` (`torch-count`/`ladder-count`).
- **v2.23:** `SaveStore(directory, slot)` — слоты `save_v1`/`save_coop`, `CurrentVersion = 8`, миграции v7→v8 (`MigrateUpgradeLevelsV7toV8`, `MigrateToolUsedV7toV8`, `CountMilestones`); `SaveData.dynamiteCharges`; `GameSession` — `StartCoopHost/JoinCoop/LeaveCoop`, `LoadProfileFromActiveStore/NotifyAllStateChanged`, `ActiveSavePath/IsCoopHostProfile/IsCoopClientJoined`, `ScheduleSinglePlayerReload`, `TryBuyDynamiteChargeNet/TryBuyDynamiteChargeLocal/NetHostHandleBuyDynamite`, `ConsumeDynamiteCharge/NetHostHandleDynamiteUsed`, `ComputeDynamiteRotation`, `SpawnDynamiteCharge(position, normal)`, `TryStartPouring/CalculateCrusherSeconds/BeginCrushingBatch`, `RefreshArtifactBoost/CollectedArtifactMask/ApplyNetworkPickupMasks`, `QaTriggerGodVisit/ApplyNetworkGodVisit/ApplyNetworkMountainRestore/NetHostHandleContinueAfterFinale`, `SendChatMessage/NotifyChatMessage/NotifyCoopFeed`, `IsChatInputActive/NotifyChatInputActive`; `NetworkSession` — `Nickname` (`gt_nickname`), `GetPlayers/GetRemoteAvatars`, `CoopPlayerInfo/RemoteAvatarInfo`, `NICK/PNAME/FEED/CHAT`, `BUYDYNAMITE/USEDYNAMITE`, `GODVISIT/MOUNTAINRESTORE/CONTINUERESTORE`, `SendChatMessage/BroadcastFeed`, `OnLocalGodVisit/OnLocalMountainRestored/SendContinueRestoreRequest`, `DYNAMITE`/`DYNAMITEREQ` с нормалью, 6 моделей инструментов; `WeatherView.IsShelteredByMountain/IsSheltered/Is*ParticlesActive`; `HudView` — nameplates, `chat-panel`/`coop-feed`/`chat-input`/`chat-prompt`, 6 слотов, `RefreshCoopUi/RefreshNameplates/OnChatKeyDown`, `_chatAction`; `MenuView` — без паузы на фокус (`runInBackground`/`IgnoreFocus`), ник и список игроков в сети, кнопка `buy-dynamite-btn`, тексты справочника; `ToolId.ToolCount = 6` без Shovel; `PlayerProgression` — `CrusherUpgradeIndex = 8`, `BackpackUpgradeIndex = 9`, `PointsPerLevel = 6`, `BackpackCapacityPerLevel = 30`, `CrusherLevel/CrusherSpeedMultiplier`, `SetArtifactMask`, нерфы; `ArtifactCatalog`, `ArtifactStandView`; `MountainLayout.CaveFloorPosition` (воксельный пол); `Act01SceneBuilder` — `BuildArtifactModel/BuildArtifactStand`, без `BuildShovelViewModel`, `UpgradeBasePrices` v2.23.
- **v2.24:** `CharacterLook` (struct: `SkinTone/EyeColor/HairStyle/HairColor/Headwear/UniformColor`, `Default`, `Sanitized`, `ToWire`, `TryParseFields/TryParseString`, `LoadPrefs/SavePrefs`, `PrefsKey = "gt_character_look"`), `CharacterLookCatalog` (палитры и русские подписи, `GetUniformAccent`); `NetworkSession` — `Look` (с сохранением в `PlayerPrefs`, `BroadcastFromHost("PLOOK|0|…")` для хоста, `SendToHost("LOOK|…")` для клиента), `_playerLooks`, `Peer.Look`, `LOOK`/`PLOOK` в `HandleLine`, `ApplyLook`, `SetMaterialColor`, `MakeAvatarMaterial(..., emissive)`, `AddPivot`, `BuildHairStyles` (`HairStyle_0..5`), `BuildHeadwearModels` (`Headwear_0..5`), переписанный `BuildAvatar` (юнит-пивоты, куртка/ремень/рукава/карманы/ботинки, `HeadRoot`, `IrisL/R`); `GameSession.LocalLook/SetLocalLook`; `MenuView` — `_networkTab`, вкладки «Сеть»/«Персонаж» (`network-tab-network`/`network-tab-character`), `BuildCharacterTab`, `AddLookRow` (`look-{skin|eye|hairstyle|haircolor|headwear|uniform}-N`), `ApplyCharacterLook`; `CharacterPreviewView` (`char-preview`, 2D-превью из UI-элементов); `Hud.uss` — `.char-*`, `.look-*`, `.net-tabs`; тесты `CharacterLookTests` (EditMode), UI-тест персонажа и loopback `LOOK`/`PLOOK` (PlayMode).
- **v2.25:** `CharacterLook.BackpackColor` (7-польный `ToWire`/`TryParseFields`), `CharacterLookCatalog.BackpackColorLabels/BackpackColors`, `GetBackpackAccent/GetBackpackStrap`; `NetworkSession` — `ToolMount` в пространстве аватара, `UpdateAvatars` с `EvaluateToolPose`/`AimArmAt`/`PoseRot`, `IsTwoHandedTool`, `GetToolGripLocal`, `BuildBackpack`, `BuildRemoteToolModels` (новые точки хвата), `ApplyLook` перекрашивает рюкзак; `CharacterPreviewView` — лямки/пряжки/клапан рюкзака; `MenuView` — строка «Цвет рюкзака» (`look-backpack-0..7`), версия «Сердце горы · v2.25»; `HudView.RefreshContextHint` — `GoalCollector` без подсказки, при скрытии `context-hint` очищается; тесты: `CharacterLookTests` (414 720 комбинаций), UI-тест рюкзака, loopback-проверки хвата/двуручности/рюкзака, проверка скрытой подсказки цели 9.
- **v2.26:** `Act01SceneBuilder.StylePavilionPosition/BuildStylePavilion` (отдельный павильон в лагере), `GameSession._hasStylePavilion/_stylePavilionPosition`, `HasStylePavilion/StylePavilionPosition/ConfigureStylePavilion/OpenStylePavilion`, `StyleRequested`; `PlayerTools.StylePavilionInteractRange`, `_nearStylePavilion`, `TickStylePavilion/ApplyStylePavilionHint` (`E — сменить внешность`); `MenuScreen.Character`, `MenuView.OnStyleRequested/BuildCharacterScreen/BuildCharacterLayout` (заголовок «ПАВИЛЬОН СТИЛЯ», `.win-character`), удалены вкладки/`_networkTab` из `BuildNetworkScreen`; `YardView.StopCrush` + вызов из `GameSession.CompleteCrushing`; тест `CharacterCustomization_StylePavilion_OpensScreenAndAppliesLook` переписан под павильон и проверяет отсутствие кастомизации в окне сети.
- **v2.27:** `Act01SceneBuilder` — `BuildStylistBody` (`StyleNpc` под `StylePavilion`, `MerchantNpcView` с `armR`), 8 новых материалов `StyleCoat/StyleCoatTrim/StyleVest/StyleTrousers/StyleBeret/StyleSkin/StyleHair/StyleTape` в `EnsureMaterials`, `BuildStylePavilion(parent, materials, session)`; `GameSession` — `_styleNpc/_styleNpcPosition`, `HasStyleNpc`, `StyleNpcPosition`, `StyleNpcPhraseText`, `StyleNpcPhrases`, `TalkToStyleNpc`, `ConfigureStylePavilion(pavilionPosition, styleNpc, npcPosition)`, `TutorialChanged` в `Start`; `PlayerTools.TickStylePavilion` → `TalkToStyleNpc` (без hint-карточки); `Hud.uxml`/`Hud.uss`/`HudView` — `style-bubble`/`style-bubble-text`/`style-bubble-prompt`, `RefreshStyleBubble`; тест `CharacterCustomization_StylePavilion_OpensScreenAndAppliesLook` расширен проверками стилиста, материалов, пузыря, фразы и взмаха.
- **v2.28:** `WeatherView.ShelterRaycastDistance = 220f`, подавление всех осадков при `IsSheltered`; `StageAudio.ShelterVolumeFactor/OpenCutoffHz/ShelterCutoffHz/ShelterBlendSpeed`, `SetLoopLowPass`, `EnsureThunderSource`, `WeatherMuffle/WeatherLowPassCutoffHz/LastThunderVolume`; `Act01SceneBuilder.StylePavilionPosition (-25, 0, -22)`, `TentPosition (-30, 0, -26.5)`, `ArtifactStandPosition (-16.5, 0, -16.6)`, `LegacyMountainCenterZ = 8`, `PlayGround/North/West/East`, `CampDirt`, `TentPad`, новые кольца декора/леса, версия 2.28.0; `BackdropView` PlayRect x ±49/z −39…77, `DistanceToYardLoop`, `YardLoopHalfWidth = 3.05f`; `MeadowView` 96.4×114.4 м, обход породы через `MtGrid.GetSurfaceY`, 7200 кустов/940 цветов; `FirstPersonViewTools.SleeveMaterial/CuffMaterial/AppliedUniformColor` (runtime-копии, покраска из `LocalLook.UniformColor`); `ToolCatalog.DynamitePriceStepCoins = 15`, `DynamitePrice(bought)`; `GameSession.DynamiteBought/DynamitePriceCoins`, `AddOreToLocalBackpack(result, center)` с выпадением остатка, `_droppedOres/DroppedOres/DroppedOreCount/SpawnDroppedOreView/TryCollectDroppedOre/ClearDroppedOres/EncodeDroppedOres/RestoreDroppedOres/SpawnDroppedOreAt`, `PositionPickupsForGrid`, `MountainSeed`, `RollNewSeed`, `ParseQaSeedArg`, `NetApplyWorld(base64, seed)`; `DroppedOreView` (новый файл, `Spawn/TryTake/SetHighlighted`); `MountainGrid` 160×180×160, `UndergroundVoxels = 40`, `Origin (-40, -20, -18)`, `MountainCenter (0, 0, 22)`, `BaseRadius = 35`, `MaxHeight = 68`, `HeartCenter (0, 6.2, 22)`, `HeartRadius = 1.3`, `ChamberFloorY = 2.0`, зал Сердца r = 4.8, `HallRadius/HallFloorY/HallDomeBaseY/HallCeilingY`, `GeodeCountMin/Max = 16/20`, `GeodeCount`, `RollNewSeed`, `SeededRange`, `VoxelBaseY`, `IsBedrock`, `InsideHall/InsideOuterHall/StampVeinPocket/StampGeode/StampPillar/CarveHallRegion`, `Caves` из 5 (индекс 5 «Кристальный зал»), сжатый снимок `GTR1` (Deflate+RLE), `InitialGoldDg` ~49.6 млн dg; `MountainLayout` — 1 находка + 1 самородок в зале, `CaveFloorPosition` для индекса 5; `SaveData.Version = 9`, `SaveStore.CurrentVersion = 9` (миграция v8→v9), поля `mountainSeed/dynamiteBought/DroppedOreSaveData[] droppedOre`; `NetworkSession` `WORLD|peerId|base64|seed`, без `WEATHERCYCLE`; `PlayerTools` без T, `AimInfo.DroppedOre`, динамитная подсказка с ценой; `HudView` без «T Погода»; `MenuView` цена динамита из сессии и справочник без T; тесты EditMode 31/31, PlayMode 50/50.

- **v2.29:** `MountainView` — `ChunkSections = 4`, `ChunksX/Y/Z`, `ActiveChunkCount`, `ChunkRebuildCount`, `GetSectionMesh` (коллизионный меш секции), рендер-чанки под `Mountain/Chunks` с компактными сабмешами и объединённым снегом; `PlayerProgression` — `DefaultUpgradeMaxLevel = 12`, `BackpackMaxLevel = 12`, `TotalUpgradePurchases = 168`, `DefaultBasePrices = {24, 420, 120, 900, 1800, 14, 33, 24, 60, 18, 27, 30, 33, 45}`, `DefaultPriceGrowth = 1.35f`, `BackpackPriceGrowth = 1.3f`; `BalanceConfig`/`Act01SceneBuilder` синхронизируют `_upgradeMaxLevel = 12` и новые цены; `GameSession` — `FrontEndMenuActive`, `HasExistingSave`, `ShouldShowMainMenu(args)`, `StartFromMainMenu()`, `OreHandedOff`, `PourPieces/PourGoldDg`, `TryStartPouring()` сразу обнуляет рюкзак, `TryStartCrushing()`/`BeginCrushingBatch(pieces, goldDg)`, `CompleteCrushing` больше не вычитает руду из рюкзака, `-qaBackpack N`, `-qaMenuTab music|controls|network`; `YardView` — `PlayPour/StopPour/IsPouring/PourEmittedCount/ActivePourChunkCount/PourTargetPosition`, пул `PourOre_*` (слой Ignore Raycast, без коллайдеров), `Configure(..., pourGoldMaterial, pourHighlightMaterial)`; `FirstPersonViewTools` — `IsPourPoseActive/PourPose`, подмена модели на руки и анимация зачерпывания в `Update`; `StageAudio.UpdateWeatherAudio` — птицы = 0 при `weather.IsNight`; `WeatherView.SetTimeOfDay(hours)`; `Hud.uxml`/`Hud.uss`/`HudView` — `backpack-panel` (`backpack-badge/icon/title/hint/text/track/fill/state/gold`) над слотами, `ore-popup` внутри панели, `RefreshHudVisibility` скрывает HUD при `FrontEndMenuActive`, `OnOreHandedOff`, `BuildKeyHints` без «Сеть/Прыжок/Присесть/Меню»; `MenuView` — `MenuScreen.MainMenu`, `MenuTabNames = {Музыка, Управление, Сеть}`, `BuildMainMenuScreen/BuildMainMenuBrand/BuildMainMenuSide/BuildMusicTabContent/BuildControlsTabContent/AddControlHint/SwitchMenuTab/PlayFromMainMenu/ParseQaMenuTab`, `OpenScreen(Pause/Network)` использует то же меню, `Pause`/`MainMenu`/`Network` в `PausesWorld`; `Act01SceneBuilder` — `ArtifactStandCollider`, `Pavilion*Collider` (пол, столбы, шторы, манекен, ящик, стилист), обновлённый `BuildCamp` (костёр в каменном кольце, бочка/ящик/пенёк/лоток/поленница/книга у костра, вторая палатка и вещи у палаток, тропы, `BuildCampLantern`), склад у дробилки в `BuildYard` (`YardCrateA/B/Top`, `YardBarrelA/B`, `YardLogStack`, `YardOrePile`, `YardShovel`), `UpgradePriceGrowth = 1.35f`, `UpgradeMaxLevel = 12`, `bundleVersion = 2.29.0`; тесты EditMode 31/31, PlayMode 55/55.
- **v2.30:** `HudFormatting.DgPerKilogram = 10L` (целые кг, округление half-up, минимум 1 кг для положительных), `FormatGoldKg/FormatGoldKgNumber/FormatGoldCompact`; `GoalSystem` — цель 7 «Тонна» (1 000 кг), тексты 30 кг / 1 000 кг / 60 000 кг (фура 200 000 dg = 20 000 кг); `GameSession` — `CrusherPourMaxRange = 4.2f`, `TryStartPouring()`/`UpdatePouring`/`TransferNextPourChunk`/`EndPouring`, `PourTransferredPieces/PourTransferredGoldDg/PourChunksTotal/PourChunksEmitted`, прогрессивное списание руды из рюкзака при броске кусков и возврат остатка при уходе > 4,2 м, `OreHandedOff` вызывается по завершении передачи, `IsValidPlayerPosition` y ≥ −39,5; `YardView` — `EmitPourChunk()` вместо внутренней эмиссии по таймеру, `PlayPour/StopPour`; `PlayerTools` — снята блокировка движения `ActionSpeedMultiplier = 0` во время передачи, `TickDigging` позволяет замах кирки ПКМ без цели по горе (промах = `TriggerSwing` + кулдаун без копания), `PerformPickStrike` не вызывает `Strike` при `!aim.HitsMountain`; `MountainGrid` — `UndergroundVoxels = 80`, `NY = 220`, `Origin.y = −40`, `MinMountainSurfaceY = 0.75f`, `IsMountainFootprint(x,z)`, `DigSphere` возвращает пустой результат на плоских колоннах вне подошвы; `WeatherView.TimeLabel` — `ЧЧ:ММ` с минутами; `TorchLight` — `_smoke/_embers`, свойства `Light/Smoke/Embers`, `Configure(light, baseIntensity, smoke, embers)`, запуск дыма и звука в `OnEnable`; `BackdropView` — `WaterLevel = −1.0f`, `ValleyFloor = −3.0f`, `WaterLevelY/ValleyFloorY/RiverWaterWidth = 22f`, рельеф снаружи от −0,04 м с подъёмом за 20 м и пропуском ячеек внутри игрового прямоугольника, `BuildAnimatedWater` (`WaterSurface`), `SetupWaterRipples` (`WaterRipples`, `RippleCount = 24`, тонкие гребни), `UpdateWater`, `WaterAnimated/WaterTime/WaterRippleCount`, `IsWaterAt(x,z,margin)`, `BuildWaterColliders` (`LakeWaterCollider`, `PoolWaterCollider`, `RiverWaterColliders` — 17 коробок, верх на уровне воды), `LakeCenterXZ/LakeRadiusXValue/LakeRadiusZValue/PoolRadiusValue/PoolCenterXZ`; `MeadowView` — `BackdropView _water`, исключение травы/цветов на воде через `IsWaterAt(x,z,0.9f)`; `Act01SceneBuilder` — палитра `Wood`, `BuildTorchTemplate` (Stick/StickBandLow/StickBandTop/Head/HeadCore/FlameTip/TorchSmoke/EmberAudio/Light, `torch_embers_loop.wav`), `StumpPan` на измеренной верхушке пенька, без `CampSign`/`CampLanternPath`, `BuildRoadLantern` (`RoadLanternL/R_0..5`: Footing/Post/Collar/CageBottom/Lamp/PostTopRail/RoofCap), `BuildPerimeterFence` (x ±48,35, z −38,35…76,35, ворота ±12,6 м, 2 сабмеша), `Ground` y −6,5 без коллайдера, `bundleVersion = 2.30.0`; `MenuView` — `MenuVersion = "v2.30"`, удалены `main-menu-lead/chips/foot/note` и `BuildMenuChip`, добавлены `main-menu-almanac-button`, `OpenAlmanacFromMenu`, `_almanacReturnScreen` (возврат из альманаха в исходное меню), `GetMenuActionCount()` 4/5; `Hud.uxml`/`Hud.uss`/`HudView` — удалён `total-block` и код `_total*`, `GoalFirstGold` без контекстной подсказки, `BuildKeyHints` без «Магазин»/«Справочник», `RefreshPlaceableChip` формат «N / M», `gear-chip` (top 192 px) с `gear-row`/`gear-icon--torch`/`gear-icon--ladder`, `backpack-panel` 509 px (`margin-left: −254.5px`), `ore-popup` left 74,5 px; новые ассеты `UI/Icons/gear-torch.png`, `gear-ladder.png`, `Audio/torch_embers_loop.wav`; тесты EditMode 32/32, PlayMode 58/58.
- **Что хранится:** экономика (`totalGoldDg`, `coins`), прогрессия (`xp`,
  `level`, `earnedPoints`, `spentPoints`, `goldXpApplied`, 11 уровней
  апгрейдов, 15 рангов навыков), цели (индекс, 10 флагов, счётчики), гора
  (`mountainData` — RLE-байты материалов, маска пещер, разбитые блоки/жилы/
  кристаллы, рекорд глубины и материал, флаг Сердца), находки и самородки
  (флаги), `toolUsed`, `visitedStrataMask`, `crystalsFound`, позиция/поворот
  игрока, время игры.
- **Когда пишется:** цель, покупка, навык/сброс, сбор находки/самородка,
  каждые 30 с, потеря фокуса, выход, «Выйти», явный `SaveNow`.
- **Что не сохраняется:** активные венцы и кулдауны (сбрасываются), выбранный
  инструмент (старт с рук), настройки (отдельно в `PlayerPrefs`).
- **Восстановление:** `GameSession.Awake` → `SaveStore.Load()` → `ApplySaveData`
  (сетка горы восстанавливается из снимка, `MountainView.RebuildWithGrid`),
  позиция проверяется на границы и пересечение с геометрией, иначе респавн у
  лагеря; при повреждённом сохранении — `.bak`, иначе новая игра с тостом.
- **Версия/миграции:** `version = 4`, `MinimumMigratableVersion = 4`;
  сохранения прежней игры (v1–v3) и будущие версии отклоняются — новая игра.
  Файл остаётся `Application.persistentDataPath/save_v1.json` + `.bak`.
