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
- **«Сердце горы» v2.7 (16.12.2026, отзыв №2):** озвучка удалена полностью; история —
  короткий фильм на кинокамере (сухая деревня, жители с глазами, одна подпись, HUD скрыт) +
  4 маленькие coach-mark подсказки со стрелками к HUD-элементам (кирка, рюкзак, клавиши,
  деньги; шаг в сейве); деревня — только кино-павильон (`Stage` скрыт в геймплее,
  `CinematicCamera`), финальный фильм 9 с: три фуры → деревня с водой, прыгающими жителями
  и Богом; тень приседает вместе с камерой (`FirstPersonBody` по `CrouchAmount`); после
  тяжёлого удара кирки кулдаун 3,0 с (−0,25 с за уровень кирки, −0,1 с за ранг «Крепкого
  замаха», минимум 1,2 с); новая иконка кирки (PIL) и развёрнутая view-модель кирки (голова
  впереди); меню «ЗАДАНИЯ» (J, все 11 целей: ✓/сейчас/закрыто) и «СПРАВОЧНИК» (H, 5
  разделов: инструменты, венцы, снаряжение, породы, памятка); золото в кг, деньги отдельно
  (1 кг = 1 000 монет, цены карточек в монетах {24,21,84,120,210,360,14,33,24,33,45,18},
  полный набор 30 566 монет), сейв v7 (миграция v4/v5/v6: старые dg-монеты /10); мир:
  +48 деревьев, широкая дорога с петлёй, фонарные столбики, холм с деревьями, фура едет
  вперёд по петле и прячется за холмом, детализированная модель фуры. **Проверка:** EditMode
  **25/25**, PlayMode **19/19**; Release/Pilot **v2.7.0**; скриншоты `v7-*.png`.
- **«Сердце горы» v2.8 (17.12.2026):** ассеты Kenney (CC0) для фуры (`truck-flat`) и
  дробилки (`machine-fortified` + `hopper-high-square` + вращающиеся `cog-a/b/c`, `warning-orange`)
  из зеркала shorepine/kenney в `Assets/ThirdParty/KenneyVehiclesFactory` (атлас colormap, V
  перевёрнут); частицы руды — чистый визуал без коллайдеров/физики, живут 2,2–3,5 с и исчезают;
  хват кирки пересчитан в пространстве камеры (рукоять из нижнего правого угла, голова
  впереди-слева, как в Minecraft); **настоящие фильмы**: `FilmRenderer` рендерит 3-шотовые
  IntroFilm 8,5 с и FinaleFilm 10,5 с (570 кадров), `films_post.py` (PIL+ffmpeg libopenh264)
  кладёт субтитры/letterbox и кодирует `Assets/StreamingAssets/Films/*.mp4`, `FilmPlayer`
  (VideoPlayer→RenderTexture→OnGUI) играет их в начале игры и во 2-й фазе финала (в batch —
  живой фолбэк); **кооп по сети** (`NetworkSession`, TCP 7777, окно N «СЕТЬ · КООП»): хост
  авторитетен (WORLD-снимок, DIGREQ→DIG, STATE 5 Гц: золото/деньги/рюкзак/карточки/навыки/цели),
  клиент шлёт запросы покупок, видит удалённых шахтёров (`RemotePlayer_<id>`), не сохраняет сейв.
  **Проверка:** EditMode 25/25, PlayMode 21/21 (loopback-кооп тест); Release/Pilot v2.8.0;
  скриншоты `v8-*.png`.
- **«Сердце горы» v2.9 (17.12.2026, доработка по отзыву):** кирка в руке смотрит строго
  вперёд (рукоять в плоскости камеры, рога по горизонтали, масштаб 0,66); **MP4-фильмы, FilmPlayer и
  FilmRenderer удалены** — вместо них живой многоплановый кинопролёт `VillageView.UpdateCinematicCamera`
  (интро 8,5 с: панорама деревни → колодец и жители → лицо; финал-фаза 2 9,5 с: колодец наполняется →
  полный колодец и прыгающие жители → Бог над крышами), а letterbox-плашки/подписи рисует `HudView`
  (`cinema-overlay`, `CinemaEyebrow`, `CinemaCaption`), кнопка «Пропустить (ESC)» — в `MenuView`.
  Растительность: ~190 деревьев (105 лес вокруг горы 12 видов + двусторонние аллеи вдоль южной дороги +
  высокая роща за холмом + поляны), 1250+360 пучков травы, 210+36 кустов, 280+80 растений, 310+100 цветов,
  камешки и грибы (`PlaceSouthScatter`). Подсказка о венце — короткая и переносится в тосте (340 px,
  `white-space: normal`), с точным требованием ветки. Кооп: флаги `-coopHost` / `-coopJoin <ip>`, живое
  обновление окна сети (`NetworkSession.Changed` → `CoopStateChanged`), `PLAYERS|n` для числа игроков на
  клиенте, смещение спавна клиента от хоста; вживую проверено на двух окнах.
  **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.9.0; скриншоты `v9-*.png`.
- **«Сердце горы» v2.10 (17.12.2026, доработка по отзыву):** кирка в руке повёрнута на 90° вокруг
  рукояти — остриё смотрит вперёд (`BuildPickViewModel`, `horns = (0, 0.785, −0.62)`); колесо мыши
  (`<Mouse>/scroll` в `PlayerTools`) переключает открытые инструменты по кругу (памятка в «Справочнике»
  обновлена); во время кулдауна тяжёлого удара ПКМ полностью игнорируется (нет замаха/кольца/наклона,
  зажатая кнопка не «дозаряжается» — нужно отпустить и нажать заново, `_waitForSecondaryRelease`).
  Живой дальний фон: `Runtime/World/BackdropView.cs` (+ материалы `Backdrop*` в `Act01SceneBuilder`,
  компонент `Backdrop` в сцене, старые `FarHill_*` удалены, туман 88–340) процедурно строит кольцо
  холмов, 12 снежных массивов, скалу с анимированным водопадом, реку и озеро, ~1100 деревьев трёх
  пород (ели/лиственные/осенние) и 16 дрейфующих облаков — всё за стенами площадки, без коллайдеров,
  low-poly. **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.10.0; скриншоты `v10-*.png`.
- **«Сердце горы» v2.11 (17.12.2026, доработка по отзыву):** `RoadMap` — дорога продолжается за холмом:
  грунтовое полотно, выровненный коридор рельефа, придорожные столбики, аллея деревьев, финальный конвой
  едет по ней (`YardView.PlayFinaleConvoy` → `RoadMap.BuildConvoyPath`). `ForestView` — детальные лоу-поли
  деревья игровой зоны (двухступенчатый ствол с корнями, сучья, 6–12 клубков листвы / 5 ярусных юбок ели,
  ~300–480 тр., 6 пород) вместо старых моделей. `MeadowView` — мозаика травяных пятен + ~5200 пучков травы
  + ~720 цветов, скрывается во время фильмов. `WeatherView` — цикл суток 8 мин (солнце/луна, небо, ambient,
  туман, облака), 6 погод (Ясно/Облачно/Дождь/Гроза/Снег/Град) с частицами и молниями, `T` — ручное
  переключение, `-qaTime` / `-qaWeather`, чип времени и погоды в HUD (`sky-chip`), «T Погода» в подсказках.
  **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.11.0; скриншоты `v11-*.png`.
- **«Сердце горы» v2.12 (17.12.2026, доработка по отзыву):** `StageAudio` — процедурный петлевой звук
  дождя (`CreateRainClip`, громкость/тон от `WeatherView.RainIntensity/StormIntensity/HailIntensity/SnowIntensity`);
  асфальт (`Asphalt`/`RoadPaint`): `YardRoad` + разметка, `BackdropView.BuildRoad` с юбками, краевыми
  линиями, осевым пунктиром, коридор рельефа ниже полотна на 0,30. Гора: новая форма в `MountainGrid`
  (звёздчатая подошва, террасы, 4 плеча `ShoulderHeight`) + двухзонная оболочка в `SurfaceNetsMesher.FaceMaterial`
  (дёрн `RockGrass` — 10-й подмеш до ~14 м, выше серый гранит/сланец; 2 слоя, глубина ≤1,15 м; руда не
  перекрашивается); `MountainView` на 10 материалов, тесты поправлены. Жители ходят: пивоты в `BuildVillager`,
  два кольца вокруг колодца в `VillageView.Update`, кинокамера на `Time.unscaledDeltaTime`, крупный план
  следит за идущим жителем спереди. Время: сутки 24 мин, чип `ЧЧ:00` раз в час; погода реже (3–7 мин,
  Ясно 46 % / Облачно 30 % / Дождь 13 % / Гроза 5 % / Снег 4 % / Град 2 %). Из имён венцов убран «★ ».
  Пар водопада: динамический `WaterfallMist` (10 клубков поднимаются и сжимаются в ноль).
  **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.12.0; скриншоты `v12-*.png`.
- **«Сердце горы» v2.12.1 (17.12.2026):** кольцевая асфальтовая дорога вокруг холма-острова
  (`BackdropView.BuildYardLoop`, `YardLoopControl`: западная полоса → разворот за холмом → восточная полоса;
  `RoadMap.HalfWidthAt` 4,2→3,3 м); холм уменьшен (`HillockA/B`, деревья ниже); `YardView.LeavePath/ReturnPath`
  идут по центру кольца, `_convoyPath = RoadMap.BuildConvoyPath(LeavePath, -1)`. Трава убрана с асфальта:
  apron фона до −0,25 м (|x| ≤ 15, z −37…−54), `MeadowView` исключает x ±12,8 / z ≤ −24,15, scatter — x ±13,5.
  **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.12.1; скриншоты `v12-loop-road-*.png`.
- **«Сердце горы» v2.12.2 (17.12.2026):** с асфальта кольца/серпантина убраны деревья: `Act01SceneBuilder.IsOnOrNearRoadNetwork` (x ±16, z −65…−23.5 или `RoadMap.Distance < 8.5`) фильтрует `AddDetailedTree` (старые `RoadTree_*`/роща за холмом росли на южной дуге кольца); `BackdropView.IsTreeSpot` исключает тот же прямоугольник, `AddRoadsideTrees` с 16-го сэмпла; «чаша двора» в `TerrainHeightBase` расширена до |x| ≤ 16 / z −37…−61 (плавно к −73), −0,25 м. Тесты EditMode 25/25, PlayMode 21/21; Release/Pilot v2.12.2; скриншоты `v12-2-*.png`.
- **«Сердце горы» v2.12.3 (17.12.2026):** одиночная фура уезжает по кольцу на серпантин до дальнего конца
  (`YardView.EnsureRoadPaths`: `_leaveRoadPath = RoadMap.BuildConvoyPath(LeavePath)`, `_returnRoadPath` = обратный
  серпантин + `ReturnPath`), тайминги 15,5 / 2,4 / 16,5 с; приезжает «другая» фура с холодным оттенком
  (`ApplyArrivalTint`), `_pendingDispatch` при занятой фуре; QA-флаг `-qaTruck`. EditMode 25/25, PlayMode 21/21;
  Release/Pilot v2.12.3; скриншоты `v12-3-*.png`.
- **«Сердце горы» v2.13 (18.12.2026):** `BackdropView.BuildBackdropGrass` (~10500 пучков до 160 м, меш
  `BackdropGrass`); `Ground` опущен до верха −0,8 + `PlayGround` (верх 0) внутри стен; `WaterLevel = 0,18`; деревья
  не ставятся при `ValleyFactor > 0,002` / ниже `WaterLevel + 0,9`; чаша двора −0,06, юбка кольца 0,18. Деревья:
  spacing в `Act01SceneBuilder.AddDetailedTree` (только внутри стен, `max(3,2; 0,34·(h1+h2))`) и в `BackdropView`
  (`spots`, `max(3,6; 0,30·(h1+h2))`); листовые клубки — икосаэдры (20 граней) в `ForestView`/`BackdropView`, овальные
  тополя, округлые верхушки елей, холм-остров — 3 дерева без наложений. ЛКМ-замах: `PlayerTools.TickDigging` →
  `viewTools.ChargeProgress = cycleProgress*0,92`. Торговец: `BuildMerchant/BuildMerchantBody` (киоск у костра
  (-9,6;0;−19,4)), `MerchantNpcView`, `GameSession.ConfigureMerchant/TalkToMerchant/ShopRequested` (фразы + задержка
  1,7 с), `PlayerTools.TickMerchant` (E, радиус 5,2 м), `MenuView.OnShopRequested` → экран `Inventory`. Гора:
  плавный переход в `SurfaceNetsMesher.FaceMaterial` (широкая смешанная полоса). Дождь: громкость 0,24, мягче синтез.
  **Проверка:** EditMode 25/25, PlayMode 21/21; Release/Pilot v2.13.0; скриншоты `v13-*.png`.
- **«Сердце горы» v2.13.1 (18.12.2026):** шея `Neck` (0,16³, кожа, y=1,43) добавлена в `BuildMerchantBody` и
  `BuildVillager`; речевой пузырь `merchant-bubble` (`Hud.uxml`/`Hud.uss`, `HudView.RefreshMerchantBubble` каждые
  16 мс, `RuntimePanelUtils.CameraTransformWorldToPanel`, translate −50%/−100%) показывает «E — открыть магазин» при
  подходе (<9,5 м) и фразу торговца (`GameSession.MerchantPhraseText`, 4,6 с) вместо тоста; `PlayerTools.ApplyMerchantHint`
  удалён; `_shopOpenDelay = 2,0 с`. EditMode 25/25, PlayMode 21/21; Release/Pilot v2.13.1; скриншоты `v13-1-*.png`.
- **«Сердце горы» v2.13.2 (18.12.2026):** `TalkToMerchant` открывает магазин сразу (`ShopRequested?.Invoke()`,
  `_shopOpenDelay = 0`, фраза в пузыре 6 с); `BackdropView.BuildBackdropGrass` добавляет дикие цветы (17 % на пучок,
  материалы `MatFlowerYellow/White/Purple/Red`, `MaterialCount = 20`, `BackdropMaterials` + ColorYellow/EyeWhite/
  ColorPurple/ColorRed) и 420 кустов (`MatFoliageDark/Light/Fall`, 2–3 икосаэдровых клубка). EditMode 25/25,
  PlayMode 21/21; Release/Pilot v2.13.2; скриншоты `v13-2-*.png`.
- **«Сердце горы» v2.14 (19.12.2026):** карта «Руки» → **«Ловкие руки»** (id `hands`, 14 монет, 5 ур.):
  ур. 1 включает автоподбор (магнит) самородков и находок в радиусе 2,2 м (+0,4 м/ур. → 3,8 м), +10 % к золоту
  самородков и кристаллов за ур. (`HandsAutoPickupBaseMeters/StepMeters`, `HandsAutoPickupRadiusMeters`,
  `NuggetCrystalGoldBp += hands*1000`; `PickupRadiusBp/SpeedBp` только от навыков); `PlayerTools.TickMagnet` +
  `MagnetReachable` (луч от груди, только открытый воздух) → `TryCollectNugget/TryCollectArtifact`; тексты
  `DescribeUpgradeEffect(6, …)` и «Справочник» обновлены; `NetworkSession.AddPart` — `DestroyImmediate(collider)`
  (фикс флейка кооп-теста). EditMode 25/25, PlayMode 21/21; Release/Pilot v2.14.0; архив
  `Builds/GoldTon-v2.14.0-win64.zip`.
- **«Сердце горы» v2.15 (19.12.2026):** улучшения продаются **только в лавке торговца** (`E` у торговца →
  `ShopRequested` → `Inventory`); `Tab` вне лавки больше не открывает магазин, а показывает тост
  «Улучшения продаются только в лавке торговца в лагере — подойди и нажми E» (`GameSession.NotifyShopOnlyHint`,
  `_shopHintCooldown` 2,5 с); в лавке `Tab` закрывает окно. Окно — «МАГАЗИН ТОРГОВЦА», футер `ESC Закрыть`; HUD-подсказка
  `E Магазин` (вместо `TAB Снаряжение`), коуч-марк, сообщения `PlayerTools`, тост `GameSession` и «Справочник» обновлены.
  **Дождь:** `Assets/ThirdParty/OGA/Ylmir/rain_loop.ogg` — `3.ogg` из CC0-пака Ylmir «Rain (loopable)» (45,00 с,
  44,1 кГц, стерео Vorbis); `StageAudio._rainClip`/`RainClip`, `ConfigureExtraClips(crush, truck, rainClip = null)`,
  `Act01SceneBuilder.RainClipPath`, громкость ×1.78 при назначенном клипе; `CreateRainClip` — только запасной вариант.
  EditMode 25/25, PlayMode 23/23 (`Upgrades_AreSoldOnlyAtTheMerchant_NotByTab`, `RainLoop_UsesLongRecordedClip`);
  Release/Pilot v2.15.0; архив `Builds/GoldTon-v2.15.0-win64.zip`.
- **«Сердце горы» v2.16 (20.12.2026):** viewmodel-слой 31 + URP overlay-камера `ViewModelCamera` (`clearDepth`, в `cameraStack`
  main-камеры через `ConfigureUrpOverlayCamera`; main исключает слой 31) — оружие/руки не режутся стенами; `FinishModel` отключает
  тени view-model (фикс огромной тени руки). **Снег:** `WeatherView.SnowCover` (12 с набор, 24 с таяние; дождь/гроза/град ×2,2),
  `SnowMaterials` (40 материалов) → плавный лерп `_BaseColor` к белому, `OnDestroy` восстанавливает, `SetWeather` для QA.
  **Шаги:** `StageAudio` молчит при `!IsGrounded || IsClimbing`, `FootstepCount`. **Карточки 12 «Прыжок» (27 монет, +8 % высоты/ур.)
  и 13 «Бег» (30 монет, +5 % скорости/ур.)**: `UpgradeCount = 14`, 70 покупок, полный набор 32 333 монеты (`JumpHeightBp`,
  `RunSpeedBp`, `WalkSpeedBp`, `FirstPersonWalker.JumpHeightMultiplier`, `GameSession.ApplyBonuses`); `BalanceConfig.cs/.asset`,
  «Справочник», `Hud.uss` (`card-icon--jump/run`). **Пауза:** `MenuRowCount = 9`, кнопка «Вернуться на старт» (ряд 6) →
  `GameSession.ReturnToStartPosition()` (телепорт на `_respawnPosition`, ресурсы/прогресс сохраняются, `SaveNow(false)`, тост);
  restart ряд 7, exit ряд 8. **Факелы `G`:** `BuildTorchTemplate`, `TorchLight` (мерцание), `TryPlaceTorch` — промежуток ≥ 2,5 м
  (`MinTorchSpacingMeters`, `IsTooCloseToTorch`), лимит 80, кулдаун 0,25 с, `placedTorches` в сейве. **Лестницы `L`:**
  `BuildLadderTemplate` (4,0×0,62 м), `LadderView`, `TryPlaceLadder` (стена/склон, основание у ног, можно с лестницы, лимит 64),
  лазание в `FirstPersonWalker` (`IsClimbing`, W/S 2,35 м/с, Space — спрыгнуть, шаг на уступ/упор в стену, `FindLadderAbove`,
  переключение на следующую лестницу), `placedLadders` в сейве; HUD-подсказки `G Факел`, `L Лестница`. EditMode 25/25,
  PlayMode 31/31 (+8 тестов; `MiningInputTests` флейки: порог 2,5 с и допуск самородка ≤10 dg); Release/Pilot v2.16.0; архив
  `Builds/GoldTon-v2.16.0-win64.zip`.
- **«Сердце горы» v2.17 (20.12.2026):** кооп — **по своему рюкзаку у каждого**: `DIGREQ` → `Strike(..., diggerId: sender)`,
  `DIG|ownerId|…`, клиент с `ownerId == LocalPlayerId` кладёт руду в свой рюкзак (`ApplyNetworkDig` → `AddOreToLocalBackpack`),
  хост при `diggerId != 0` свой рюкзак не трогает; `NetApplyState` не перезаписывает локальные рюкзак/круш и считает смещения
  `skillsStart = 20 + UpgradeCount`, `flagsStart = skillsStart + SkillCount`; клиентский круш → `CRUSH|pieces|goldDg` →
  `NetHostHandleCrush` (общие золото/монеты/отправка/фура/сейв). Снег: `SnowMaterials` (наружные 33) + `MountainSnowMaterials`
  (7 пород/дёрн); `WeatherView.IsShelteredByMountain` (луч вверх в `MountainView`) → внутри пещеры блендинг горы 0. Подсказка:
  `PlayerTools.UpdateAimHighlight` + при не-Hands инструменте над самородком/находкой `1 — взять руки (1) и подобрать …`;
  `IsHighlighted` у NuggetView/ArtifactView. Звуки погоды (все CC0): дождь — `OGA/Kresiek/rain_loop.ogg` (AMB Rain Loop 2, 50 с),
  птицы — `OGA/isaiah658/birds_ambient.ogg`, град — `Freesound/Heklei/hail_loop.ogg` (Hail_2, 34 с), ветер —
  `Freesound/Qvantor/wind_loop.ogg` (Wind Arctic Cold, 33 с), гром — `Freesound/Thunder/thunder_1/2/3.ogg`; `StageAudio`:
  `ConfigureWeatherClips`, `RainLoopVolume/HailLoopVolume/BirdsLoopVolume/WindLoopVolume/ThunderPlayedCount`, снег = ветер без
  дождя, гроза = дождь + гром по `WeatherView.LightningCount`; Ylmir удалён. EditMode 25/25, PlayMode 34/34 (+3 теста);
  Release/Pilot v2.17.0; архив `Builds/GoldTon-v2.17.0-win64.zip`.
- **«Сердце горы» v2.18 (20.12.2026):** `NetworkSession.BuildAvatar` — детализированная модель удалённых игроков в стиле торговца
  (туника по цвету id, кушак, фартук, ожерелье, шея, голова с ушами/волосами/глазами/зрачками/бровями/носом/ртом, чалма с лентой
  и узлом, пивоты рук/ног, кирка; `AddPart` с `localRotation`). Общие прокачка/навыки/деньги: `NetApplyState` вызывает
  `ToolUnlockChanged` при изменении карточек; клиентские `TryCollectNugget/TryCollectArtifact` → `PICKUP|kind|index` → хост
  `NetHostHandlePickup` → общие золото/монеты/XP/цели + `OnLocalPickupApplied` (клиенты скрывают объект через
  `ApplyNetworkPickup`) + `NotifyLocalStateChanged`; `FIRSTUSE|tool` → `NetHostHandleToolFirstUse` (+30 XP общего уровня);
  `CreditGoldInternal`/`GrantXp` пушат `STATE` сразу; `BUY/INVEST/RESET` от клиентов применяются хостом и рассылаются всем.
  Тесты: `SaveStore.DirectoryOverride` изолирует сейв PlayMode-тестов от параллельно запущенного билда. EditMode 25/25,
  PlayMode 34/34; Release/Pilot v2.18.0; архив `Builds/GoldTon-v2.18.0-win64.zip`.
- **«Сердце горы» v2.19 (20.12.2026):** общие лестницы/факелы и глобальная погода в коопе. Клиент: `TORCHREQ`/`LADDERREQ`
  (`SendTorchRequest/SendLadderRequest`) → хост `TryPlaceTorch/TryPlaceLadder` (валидация общих списков, сейв) → broadcast
  `TORCH|`/`LADDER|` (`OnLocalTorchPlaced/OnLocalLadderPlaced`), клиенты `ApplyNetworkTorch/ApplyNetworkLadder`; при подключении
  `SendPlaceablesToPeer` + `NetFinishClientJoin` → `ResetPlaceablesForJoin`. Погода: `WeatherView.NetworkFollowHost`,
  `SetNetworkFollower`, `ApplyNetworkWeather`; хост `WEATHER|kind|timeTicks|snowTicks` каждые 0,5 с и при смене, `SendWeatherToPeer`
  при входе; `T` → `GameSession.RequestCycleWeather` (клиент `WEATHERCYCLE` → `NetHostHandleWeatherCycle` → `NotifyHostWeatherChanged`),
  `CycleWeather` на клиенте заблокирован, автосмена только на хосте. EditMode 25/25, PlayMode 34/34; Release/Pilot v2.19.0; архив
  `Builds/GoldTon-v2.19.0-win64.zip`.
- **«Сердце горы» v2.20 (20.12.2026):** удаление факелов/лестниц при наводке. `PlayerTools.FindPlaceableAim` (луч против отрезка
  факела ≤0,30 м / плоскости лестницы в пределах направляющих; `RayToSegmentDistance`), подсвеченная кнопка `HudHintKind.Warning`
  «E — Удалить факел/лестницу» (`HudDraft.SetRemoveRow`), E → `GameSession.TryRemoveTorch/TryRemoveLadder`; клиент шлёт
  `DELTORCH|px|py|pz` / `DELLADDER|…` → хост `NetHostHandleTorchRemove/NetHostHandleLadderRemove` (поиск ближайшего в радиусе
  0,45/0,60 м) → broadcast `TORCHGONE|`/`LADDERGONE|` (`OnLocalTorchRemoved/OnLocalLadderRemoved`) → клиенты
  `ApplyNetworkTorchRemoved/ApplyNetworkLadderRemoved`; при цели E не открывает магазин/дробилку. Тесты:
  `PlaceableAim_ShowsHighlightedRemoveButton_AndERemovesTorchAndLadder`, loopback `DELTORCH/DELLADDER` → `TORCHGONE/LADDERGONE`.
  EditMode 25/25, PlayMode 35/35; Release/Pilot v2.20.0; архив `Builds/GoldTon-v2.20.0-win64.zip`.
- **«Сердце горы» v2.21 (20.12.2026):** `GameSession.ValidateTorchSupport` (луч назад вдоль -normal 0,55 м; в `ProcessDigResult`
  и каждые 0,25 с в `Update`, только хост/одиночка) → `TryRemoveTorch` + `TORCHGONE`; `DynamiteVisual`; `SpawnDynamiteCharge`
  рассылает `DYNAMITE`/`DYNAMITEREQ` (`OnLocalDynamitePlaced`/`SendDynamitePlaced`), клиенты `SpawnRemoteDynamiteCharge`
  (визуал на время фитиля); `NetworkSession.BuildRemoteToolModels` + `RemoteAvatar.ToolModels`: у удалённых игроков в руке
  активна модель выбранного инструмента (`Pick/Shovel/Jackhammer/Dynamite/Drill/Cutter` по `avatar.Tool`). EditMode 25/25,
  PlayMode 36/36; Release/Pilot v2.21.0; архив `Builds/GoldTon-v2.21.0-win64.zip`.
- **«Сердце горы» v2.22 (20.12.2026):** снег только на внешней поверхности горы (оверлей-меш `SectionMeshData.SnowVertices/SnowTriangles`
  по `IsOpenToSky`, `MountainView._snowMaterial = MountainSnow`, `TotalSnowTriangles/GetSectionSnowTriangleCount`; `WeatherView` меняет
  только альфу оверлея, `MountainSnowMaterials/IsShelteredByMountain/IsMountainSheltered` удалены) — пещеры без снега даже снаружи;
  снег звучит вьюгой (`Assets/_Project/Audio/blizzard_loop.wav`, `StageAudio.BlizzardClip/BlizzardLoopVolume`, `ConfigureWeatherClips(...,
  blizzardClip)`; ветер Qvantor — только облачно/гроза). Кооп: дробилка/фура глобальны — `CRUSHFXREQ/CRUSHFX`, `TRUCK` (`SendCrushVisualRequest`,
  `OnLocalCrushStarted`, `ApplyNetworkCrushFx`, `DispatchTruckGlobally`, `ApplyNetworkTruckDispatch`, `NetworkSession`). Квоты на игрока:
  `TorchLimitPerPlayer = 10`, `LadderLimitPerPlayer = 5`, владельцы `_torchOwners/_ladderOwners`, `TORCH|ownerId|…`/`LADDER|ownerId|…`,
  `NetHostHandleTorchRequest/NetHostHandleLadderRequest`, `TorchRemaining/LadderRemaining`; HUD `gear-chip` слева («Факелы (G): X из 10»,
  «Лестницы (L): Y из 5»). Рюкзак: `AddOreToLocalBackpack` режет по вместимости + `FlushBackpackOverflowToast`; карточка «Рюкзак» до
  10 уровня (`GetUpgradeMaxLevel`, `BackpackPriceGrowth = 1.5`, до 480 кусков), `TotalUpgradePurchases = 75`, полный набор 33 816 монет;
  в `MenuView` полосы уровней на всю ширину (`Hud.uss .pips/.pip`). EditMode 25/25, PlayMode 38/38; Release/Pilot v2.22.0; архив
  `Builds/GoldTon-v2.22.0-win64.zip`.
- **«Сердце горы» v2.23 (20.12.2026):** кооп изолирован от одиночки (`SaveStore` слот `save_coop`, сейв v8 и миграция v7→v8;
  `GameSession.StartCoopHost/JoinCoop/LeaveCoop`, `_coopHostProfile/_coopClientJoined/_suppressLocalSave/_reloadToSinglePlayer`,
  `LoadProfileFromActiveStore`, `NetFinishClientJoin` чистит локальный рюкзак; хвост STATE `dynamiteCharges|artifactMask|nuggetMask`).
  Ники/чат/лента: `NetworkSession.Nickname` (`gt_nickname`), `NICK/PNAME/FEED/CHAT`, `GetPlayers/GetRemoteAvatars`, `HudView`
  nameplates + `chat-panel`/`chat-input` (Enter открывает чат, `IsChatInputActive` блокирует движение/инструменты/меню), экран сети
  с ником и списком игроков. Глобальный Бог: `GODVISIT`/`MOUNTAINRESTORE`/`CONTINUERESTORE`, `ApplyNetworkGodVisit/ApplyNetworkMountainRestore`.
  Дождь/снег не сквозь гору: `WeatherView.IsShelteredByMountain` глушит эмиссию под горой. Динамит: заряды по 30 монет
  (`DynamiteCharges`, `BUYDYNAMITE/USEDYNAMITE`, кнопка в шапке магазина), нерф 1,9/7,2 и карточки, `ComputeDynamiteRotation` кладёт
  плашмя + нормаль в `DYNAMITE/DYNAMITEREQ`. Лопата удалена (6 инструментов/слотов, 14 карточек: место лопаты заняла «Дробилка» 60 монет;
  отбойник/бур/рюкзак ослаблены: рюкзак 80+30/ур. до 380; полный набор 35 025 монет). Навыки: `PointsPerLevel = 6` (114+вехи ≥ 111).
  Alt-Tab: `runInBackground`, `IgnoreFocus`, `OnApplicationFocus` только сохраняет. Дробилка: `TryStartPouring` (стоять на месте,
  `ActionSpeedMultiplier=0`), затем `BeginCrushingBatch`; `CalculateCrusherSeconds = max(1,5; шт.×0,06)/CrusherSpeedMultiplier`
  (карточка «Дробилка» +25 %/ур.). Находки: `ArtifactCatalog` (8 имён/бустов, `SetArtifactMask`), `ArtifactStandView`/`BuildArtifactStand`
  у спавна, 8 уникальных моделей `BuildArtifactModel`, тост с бустом; `MountainLayout.CaveFloorPosition` заземляет находки/самородки
  на воксельный пол. EditMode 25/25, PlayMode 43/43; Release/Pilot v2.23.0; архив `Builds/GoldTon-v2.23.0-win64.zip`.
- **«Сердце горы» v2.24 (20.12.2026):** настройка персонажа в окне сети (`N` → вкладка «Персонаж»): тон кожи (5), цвет глаз (6), причёска (6) и цвет волос (6), головной убор (6: без убора/каска/кепка/панама/бандана/шляпа), цвет формы (8); живое превью `CharacterPreviewView`, данные `CharacterLook`/`CharacterLookCatalog` (`gt_character_look`), синхронизация `LOOK`/`PLOOK` (хост рассылает образ себя и пиров, клиент шлёт после `WORLD` и при смене). Удалённый аватар переписан (`NetworkSession.BuildAvatar`): исправлен масштаб пивотов 0,01 → 1 (раньше руки, ноги и инструменты сжимались в 100 раз), убраны фартук/ожерелье/туника/чалма торговца, добавлены куртка с ремнём и молнией, рукава с манжетами, карманы, ботинки, радужка/зрачки, 6 причёсок и 6 головных уборов (`ApplyLook`, `HairStyle_i`, `Headwear_i`). EditMode 29/29 (+`CharacterLookTests`), PlayMode 44/44 (+UI-тест персонажа, loopback-проверки `LOOK`/`PLOOK` и модели); версия 2.24.0, Release/Pilot пересобраны, архив `Builds/GoldTon-v2.24.0-win64.zip`, скриншоты `Builds/Screenshots-v2.24/`.
- **«Сердце горы» v2.25 (20.12.2026):** убрана нижняя левая подсказка «Находки спрятаны в пещерах внутри горы» у цели 9 (`HudView.RefreshContextHint`: `GoalCollector` → пустой текст, при скрытии `context-hint` очищается). Удалённый игрок теперь по-настоящему держит инструменты: `ToolMount` в пространстве аватара, `EvaluateToolPose`/`AimArmAt`, кирка — в правой руке диагонально вверх-вправо с замахом вперёд-вниз, динамит и резак — одной рукой, отбойник (T-рукоять) и бур (задняя + боковая ручки) — двумя руками (`IsTwoHandedTool`, `GetToolGripLocal`, модели инструментов переписаны под точки хвата). У всех шахтёров рюкзак (`BuildBackpack`: ранец, клапан, карман, боковые карманы, ручка, лямки с пряжками) и новый цвет «Цвет рюкзака» (8 цветов, `CharacterLook.BackpackColor`, `BackpackColorLabels/BackpackColors`, `GetBackpackAccent/GetBackpackStrap`; провод `LOOK`/`PLOOK` — 7 полей). EditMode 29/29 (+backpack round-trip 414 720 комбинаций), PlayMode 44/44 (проверки хвата рук за рукояти, одно-/двуручности, наклона кирки, цвета рюкзака, скрытой подсказки); версия 2.25.0, Release/Pilot пересобраны, архив `Builds/GoldTon-v2.25.0-win64.zip`, скриншоты `Builds/Screenshots-v2.25/` (и `Screenshots-v2.24/`).
- **«Сердце горы» v2.26 (20.12.2026):** настройка внешности вынесена из окна сети в отдельный «Павильон стиля» в лагере (восточнее спавна, между стендом находок и дорогой двора): `Act01SceneBuilder.BuildStylePavilion` (фиолетовая крыша с золотой отделкой, зеркало, манекен в красной шляпе, ящик с одеждой, фонари, вывеска), `GameSession.ConfigureStylePavilion`/`StylePavilionPosition`/`HasStylePavilion`/`OpenStylePavilion`, событие `StyleRequested`; `PlayerTools.TickStylePavilion` + `ApplyStylePavilionHint` («E — сменить внешность»). Окно сети снова только «Сеть» (без вкладки «Персонаж»); новая экранная форма `MenuScreen.Character` (`MenuView.BuildCharacterScreen`, заголовок «ПАВИЛЬОН СТИЛЯ», превью + 7 строк палитр, мир не ставится на паузу, Esc закрывает). Заодно `YardView.StopCrush` — `GameSession.CompleteCrushing` сразу скрывает прогресс-бар дробилки (флейк `FirstStrike…`). EditMode 29/29, PlayMode 44/44 (тест `CharacterCustomization_StylePavilion_OpensScreenAndAppliesLook`: павильон и его части в сцене, в окне сети нет вкладки/чипов, подход к павильону + E открывают экран «Павильон стиля», клики по чипам и `PlayerPrefs`); версия 2.26.0, Release/Pilot пересобраны, архив `Builds/GoldTon-v2.26.0-win64.zip`, скриншоты `Builds/Screenshots-v2.26/`.
- **«Сердце горы» v2.27 (20.12.2026):** у «Павильона стиля» теперь стоит продавец-стилист, работающий как торговец снаряжением: `Act01SceneBuilder.BuildStylistBody` (уникальная low-poly модель — бирюзовый фрак с золотыми лацканами/пуговицами и фалдами, кремовый жилет, сливовые брюки, туфли с золотыми носами, малиновый берет с золотым пером, золотые очки, усы-«гусарские» + эспаньолка, жёлтая сантиметровая лента на шее, трость с золотым набалдашником; 8 собственных материалов `StyleCoat/StyleCoatTrim/StyleVest/StyleTrousers/StyleBeret/StyleSkin/StyleHair/StyleTape` в `EnsureMaterials`), `StyleNpc` в павильоне (локально `(1.18, 0.18, 0.62)`) с `MerchantNpcView` (поворачивается к игроку, машет, покачивается). `GameSession` — `_styleNpc/_styleNpcPosition`, `HasStyleNpc`, `StyleNpcPosition`, `StyleNpcPhraseText`, `TalkToStyleNpc()` (6 собственных фраз `StyleNpcPhrases`, `Wave()`, `StyleRequested`), `ConfigureStylePavilion(pavilionPosition, styleNpc, npcPosition)`; `PlayerTools.TickStylePavilion` у `StyleNpcPosition` вызывает `TalkToStyleNpc` (подсказка-карточка убрана). HUD: второй пузырь `style-bubble` (`Hud.uxml`/`Hud.uss`/`HudView.RefreshStyleBubble`) — у стилиста над головой «E — сменить внешность», после нажатия там же его фраза. Заодно `GameSession.Start` вызывает `TutorialChanged` после QA/загрузки, чтобы скрытый туториал не зависал на экране. EditMode 29/29, PlayMode 44/44 (тест `CharacterCustomization_StylePavilion_OpensScreenAndAppliesLook` проверяет `StyleNpc`, его уникальные материалы/детали, пузырь с подсказкой и фразой, взмах, открытие экрана «ПАВИЛЬОН СТИЛЯ»). Версия 2.27.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.27.0-win64.zip`; скриншоты `Builds/Screenshots-v2.27/`.
- **«Сердце горы» v2.28 (20.12.2026):** большой батч исправлений и контента. **Погода в пещерах:** `WeatherView.ShelterRaycastDistance = 220` (луч вверх до потолка горы), при `IsSheltered` все осадки (`IsRainParticlesActive/IsSnowParticlesActive/IsHailParticlesActive`) полностью подавляются; `StageAudio` плавно (`ShelterBlendSpeed = 3.2`) приглушает погодные лупы и птиц до 22 % (`ShelterVolumeFactor`) и закрывает `AudioLowPassFilter` (22 кГц → 520 Гц) на лупах, амбиенте и отдельном `ThunderSource` (гром тоже тише; `WeatherMuffle/WeatherLowPassCutoffHz/LastThunderVolume`). **Лагерь:** `StylePavilionPosition = (-25, 0, -22)`, `TentPosition = (-30, 0, -26.5)`, `ArtifactStandPosition = (-16.5, 0, -16.6)` — стенд находок, павильон стиля и палатка убраны далеко от кольцевой дороги (проверка `BackdropView.DistanceToYardLoop`/`YardLoopHalfWidth`, зазор > 12 м), `CampDirt` расширен, у палатки `TentPad`. **Рукава от первого лица:** `FirstPersonViewTools` клонирует материалы `SleeveR/L`/`CuffR/L` в `SleeveMaterial/CuffMaterial` и каждый кадр красит их из `LocalLook.UniformColor` (рукав — цвет формы, манжеты — акцент), не трогая общий `Jacket`; `AppliedUniformColor`. **Динамит:** `ToolCatalog.DynamitePriceStepCoins = 15`, `DynamitePrice(bought) = 30 + 15·bought`; `GameSession.DynamiteBought/DynamitePriceCoins`, счётчик растёт при каждой покупке (в т.ч. у хоста в коопе), синхронизируется хвостом `STATE` и сохраняется; кнопка магазина показывает текущую цену. **Гора:** `MountainGrid` 160×180×160 (80×90×80 м, `Origin (-40, -20, -18)`, `MountainCenter (0, 0, 22)`), 20 м под землёй (y < 0), радиус подошвы ~35 м (clamp 37.4), высота до ~68 м, `HeartCenter (0, 6.2, 22)`, зал Сердца r = 4.8, `ChamberFloorY = 2`; генерация полностью сидовая (формы, плечи, жилы, 16–20 глубоких жеод вдали от пещер, пещеры 1–3), новый сид для каждой новой игры (`RollNewSeed`, `-qaSeed`), `mountainSeed` в сейве v9; снимок — сжатый Deflate RLE `GTR1`; неприкосновенная кромка 2 вокселя; **«Кристальный зал»** (пещера 5: цилиндр+купол r = 8.6, пол −16, свод −1, 6 кристальных колонн, кристально-золотая облицовка стен/свода, ход из Нижнего грота, 1 находка и 1 самородок внутри); игровая площадка расширена до x ±48, z −38…76 (4 плиты `PlayGround*` вокруг сетки горы, `MeadowView` покрывает всю площадь и обходит реальную породу, фон/лес/декор перестроены). **Погода без T:** удалены `PlayerTools._weatherAction`, подсказка «T Погода» в HUD, упоминание T в справочнике, `WeatherView.CycleWeather`, `GameSession.RequestCycleWeather/NetHostHandleWeatherCycle`, `WEATHERCYCLE` и запросы в `NetworkSession`; погода меняется только сама. **Остаток динамита:** `DroppedOreView` (low-poly золотые куски на камне, коллайдер, подсветка), `GameSession._droppedOres/DroppedOres/DroppedOreCount/TryCollectDroppedOre/ClearDroppedOres/EncodeDroppedOres`, `AddOreToLocalBackpack(result, center)` при переполнении роняет остаток на пол кучи (`SpawnDroppedOreAt`, луч вниз в пол кратера); подбор руками (частями, сколько влезает), тост, сохранение `droppedOre`; в коопе `WORLD` несёт сид (`WORLD|peerId|base64|seed`). Тесты: EditMode **31/31** (+`Mountain_Generation_VariesWithSeed_AndHasUndergroundCrystalHall`, `DynamitePrice_RisesAfterEveryPurchase`, v9-миграция v8→v9), PlayMode **50/50** (+подавление осадков и приглушение звука в пещере, отсутствие T, перекраска рукавов, дальность лагерных объектов от дороги, подбор и сохранение кучи руды, динамическая цена). Версия 2.28.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.28.0-win64.zip`; скриншоты `Builds/Screenshots-v2.28/`.
- **«Сердце горы» v2.29 (20.12.2026):** главное меню с живым фоном игры и вкладками «Музыка/Управление/Сеть» (`MenuScreen.MainMenu`, `FrontEndMenuActive`, `StartFromMainMenu`, `-qaMenuTab`), рюкзак над слотами (`backpack-panel` с иконкой, счётчиком, шкалой, статусом и весом), чистый HUD без «Сеть/Прыжок/Присесть/ESC Меню», мгновенное опустошение рюкзака при сдаче руды + видимая передача (руки + золотые куски в бункер, `YardView.PlayPour`, `FirstPersonViewTools.IsPourPoseActive`), оптимизация горы (секции — только коллайдеры, рендер-чанки 4×4×4 секций с компактными сабмешами: 61 032 → ~8 000 draw calls, FPS 70,6 → 338,8 на RTX 5070), коллизии стенда находок и павильона стиля, обжитой лагерь (костёр в каменном кольце, бочка/ящик/пенёк/лоток/поленница у костра, вторая палатка, тропы, фонари, склад у дробилки; ассеты Kenney Nature Kit и Quaternius Poly Pizza), 12 уровней у всех карточек (168 покупок, рост ×1,35, рюкзак ×1,3; отбойник 420, бур 900, резак 1800, кирка 24; все покупки 360 835 монет), птицы не поют ночью (`StageAudio`, `WeatherView.SetTimeOfDay`). Тесты: EditMode **31/31**, PlayMode **55/55**. Версия 2.29.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.29.0-win64.zip`; скриншоты `Builds/Screenshots-v2.29/`.
- **«Сердце горы» v2.30 (20.12.2026):** меню без лишних блоков (убраны абзац-подводка, 2 столбца прокачки, «выберите вкладку мышью» и «СОВЕТ»), яркие контрастные вкладки, кнопка «Справочник» в главном меню и паузе с возвратом в исходное меню (`OpenAlmanacFromMenu`, `_almanacReturnScreen`); HUD без верхнего блока «ДОБЫТО» и подсказок «E Магазин»/«H Справочник»/«ищите золотые вкрапления…», часы `ЧЧ:ММ` (`WeatherView.TimeLabel`), факелы/лестницы иконками `gear-torch.png`/`gear-ladder.png` с зазором (top 192 px), рюкзак по ширине слотов 1–6 (509 px); золото в целых кг (`DgPerKilogram = 10`, «1 кг» вместо «0,001 кг», 1 кг = 1 монета, цель «Тонна» 1 000 кг, фуры 60 000 кг); постепенная передача руды в дробилку (`CrusherPourMaxRange = 4.2 м`, куски по 0,8–2,2 с, можно идти, при уходе недоброшенное остаётся в рюкзаке, `YardView.EmitPourChunk`); гора 160×220×160 (40 м подземелья до y = −40, `IsMountainFootprint`/`MinMountainSurfaceY = 0.75` — плоская земля вне подошвы не копается, `IsValidPlayerPosition` y ≥ −39,5); замах кирки ПКМ работает и без цели на горе (промах = замах + кулдаун без копания); вода опущена на −1 м (дно −3 м), динамическая поверхность `WaterSurface` + 24 пенных гребня `WaterRipples`, коллизии `LakeWaterCollider`/`PoolWaterCollider`/17 `RiverWaterColliders`, трава на воде исключена (`IsWaterAt`); забор `PerimeterFence` по границе x ±48,35, z −38,35…76,35 с воротами ±12,6 м под дорогу; дорожные фонари `RoadLanternL/R_0..5` приземлены (основание/столб/обойма/фонарь/колпак); в лагере `StumpPan` на верхушке пенька, палитра `Wood`, убраны `CampSign` и `CampLanternPath`; факел как в Minecraft (палка + светящийся блок) с дымом `TorchSmoke` и зацикленным звуком углей `torch_embers_loop.wav` (`TorchLight.Smoke/Embers`). Тесты: EditMode **32/32**, PlayMode **58/58**. Версия 2.30.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.30.0-win64.zip`; скриншоты `Builds/Screenshots-v2.30/`.
- **«Сердце горы» v2.31 (21.12.2026):** копание без микрофризов (`MountainGrid.CollapseUnsupportedLocal` — локальный бокс ±8 вокселей вместо обхода 5,6 млн вокселей, `LastCollapseCheckedVoxels`; `SurfaceNetsMesher.BuildInto` + `ScratchPositions` без аллокаций; переиспользование `section.Data` и `Chunk.Materials`; пул обломков `DebrisRock_0..41` без Instantiate/Destroy); обводка Borderlands (`BorderlandsOutline.shader` + `BorderlandsOutline.mat`, `FullScreenPassRendererFeature "BorderlandsOutline"` на `PC_Renderer.asset`, `EnsureBorderlandsOutline()`, тест `ProjectSetupTests`, FPS 280,8 на 1600×900); раздельная прокачка оружия — 24 карточки (288 покупок): сила/радиус/скорость у кирки (24/16/18), отбойника (360/220/240), бура (500/380/450), резака (800/700/900), динамита (1700/1500/1400), `UpgradeStat`, `UpgradeDef.Tool/Stat`, `GetToolLevelTotal`, `DescribeToolStats`, чипы `weapon-chip-*` и панель `tool-stats` в лавке; динамит — самый дорогой (полный набор 966 181 монета), заряды ×10 (`DynamiteChargePriceCoins = 300`, `DynamitePriceStepCoins = 150`); очки навыков: венец 2 очка, дерево = 114 очков = 19 уровней × 6, вехи больше не дают бонусных очков, `RestoreState` считает потраченные очки по стоимости рангов; сохранения v10 (`MigrateUpgradeLevelsV9toV10`). Тесты: EditMode **35/35**, PlayMode **59/59**. Версия 2.31.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.31.0-win64.zip`; скриншоты `Builds/Screenshots-v2.31/`.
- **«Сердце горы» v2.32 (21.12.2026):** чёткая обводка Borderlands без «мыла» и дрожания в движении (`BorderlandsOutline.shader`: пиксельно-точные выборки `LoadSceneDepth`/`LoadSceneNormals` по 8 соседям с целочисленным радиусом 2 px на 1080p вместо дробных 1,6 px, чисто чёрные чернила до тонмаппинга, контур только по ближней поверхности, порог нормалей 0,62 и затухание складок 6–20 м, чтобы трава и листва не превращались в чёрные каракули); пасс `BorderlandsOutline` перенесён на `BeforeRenderingPostProcessing` (550), на камере игрока включён SMAA High (`AddUrpCameraData(cameraObject, true)`), который сглаживает контур и рёбра геометрии после пасса без временного шлейфа; FPS 226,3 на 1600×900 (RTX 5070). `Tab` теперь открывает дерево навыков (вместо `K`), подсказки HUD/меню/справочника/фразы торговца обновлены на `Tab`; тост «Улучшения продаются только в лавке торговца…» и `GameSession.NotifyShopOnlyHint`/`_shopHintCooldown` удалены — магазин по-прежнему открывается только по `E` у торговца. Тесты: EditMode **35/35**, PlayMode **59/59** (обновлены `BorderlandsOutline_MaterialAndRendererFeature_AreConfigured` и `Tab_OpensSkills_NotShop_AndShopOpensAtMerchant`). Версия 2.32.0; сцена пересобрана; Release/Pilot пересобраны; архив `Builds/GoldTon-v2.32.0-win64.zip`; скриншоты `Builds/Screenshots-v2.32/`.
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
