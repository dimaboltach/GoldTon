# План разработки «Намыть тонну» (GoldTon)

Канонический поэтапный чек-лист проекта. Источник игровых правил и чисел —
`gamedesign/GDD.md` (v1.1); ассеты — `gamedesign/GoldTon_Assets.md` (v1.1);
технические границы — `architecture/README.md`. Этап закрывается только после
реализации, проверки, обновления документов и записи передачи в журнале ниже.

## Этап 0. Бутстрап по правилам — выполнен (15.12.2026)

- [x] Unity CLI найден (`…\UnityHub_2vrhnee42bhxm\LocalCache\Local\Unity\bin\unity.exe`,
  v1.0.1), вход выполнен (BOLTACH), лицензия Unity Personal активна.
- [x] Unity-проект создан командой `unity projects create GoldTon --output-dir G:\
  --editor-version 6000.7.0f1 --no-cloud` (URP-шаблон `urp-blank`, Unity 6000.7.0f1,
  `com.unity.pipeline` 1.1.0).
- [x] Правила адаптированы и лежат в `.agents/global-agent-rules/`:
  `README.md`, `AGENTS.md`, `code-style.md`,
  `unity-ui-toolkit-interface-pipeline.md`, `pipelines/unity-cli.md`,
  `pipelines/unity-testing-asmdefs.md`.
- [x] Корневой `AGENTS.md` заведён (факты проекта, границы, команды, текущий этап).
- [x] Структура проекта: `Assets/_Project/{Art,Audio,Data,Prefabs,Scenes,Scripts,Settings,UI,Tests}`,
  `Assets/ThirdParty/`, `gamedesign/`, `architecture/`, `Docs/CREDITS.md`,
  `Docs/licenses/`, `Artifacts/`, `Builds/`.
- [x] Шаблонный мусор убран (`Assets/TutorialInfo`, `Assets/Readme.asset`), сцена
  перенесена в `Assets/_Project/Scenes/Act01_Verkhovye.unity`, URP-настройки — в
  `Assets/_Project/Settings/`, `InputSystem_Actions.inputactions` — в
  `Assets/_Project/Settings/Input/`.
- [x] Пакеты: удалены неиспользуемые `com.unity.cinemachine`, `com.unity.collab-proxy`,
  `com.unity.ugui`; добавлен явный `com.unity.test-framework`; остаются URP,
  Input System, Unity Pipeline, IDE-пакеты и встроенные модули Unity.
- [x] Заведены 4 сборки: `Game.Runtime`, `Game.Editor`, `Game.Tests.EditMode`,
  `Game.Tests.PlayMode`.
- [x] Документы v1.1 в проекте: `gamedesign/GDD.md`, `gamedesign/GoldTon_Assets.md`
  (+ `gamedesign/images/hud_mockup.png`); `Docs/CREDITS.md` и `Docs/licenses/`
  пустые (ассетов нет).
- [x] Unity batch resolve/import/компиляция — без ошибок (`unity run`, лог
  `Artifacts/logs/unity-resolve.log`): `com.unity.pipeline` 1.1.0 встал из
  реестра, `com.unity.test-framework` 1.9.0 — встроенный; `ugui`, `cinemachine`
  и `collab-proxy` из lock ушли. `Game.Runtime` и `Game.Editor` пока без
  скриптов (предупреждение Unity «will not be compiled, because it has no
  scripts»), поэтому их DLL появятся вместе с первым кодом на этапе 1;
  тестовые сборки компилируются и ссылаются на `Game.Runtime`.
- [x] Заведены smoke-тесты этапа 0: `ProjectSetupTests` (сцена в build
  settings, ровно 4 asmdef, нет скриптов вне сборок) и `Act01SceneSmokeTests`
  (сцена грузится, есть камера и свет).
- [x] `unity test`: EditMode — 3/3 passed (`Artifacts/test-results/editmode.xml`),
  PlayMode — 1/1 passed (`Artifacts/test-results/playmode.xml`).
- [x] `git init`, `git lfs install --local` (git-lfs 3.6.1), первый коммит
  `Initial GoldTon bootstrap (stage 0)`.

## Этап 1. Серый прототип «Верховья» — следующий

### Feature Readiness (этап 1)

```text
Feature Readiness:
- goal: поиграбельный серый прототип «Верховья» на 15–20 минут, проверяющий петлю
  «подобрать/копнуть — промыть — забрать» и то, не утомляет ли удержание ЛКМ.
- behavior and boundaries: одна сцена Act01_Verkhovye из примитивов и серых
  материалов; контроллер от первого лица (WASD + мышь, CharacterController, без
  прыжка, ходьба 3,2 м/с, в воде 2,4 м/с); 6 самородков (2–5 г) на отмели/у косы;
  2 залежи по 24 ячейки (6×4) с песком/гравием; руки (1), лоток (2), лопата (3),
  желоб и 3 площадки; воды/берег/намёк на лагерь — примитивами. В прототипе все
  инструменты и желоб доступны сразу (целей и прогрессии нет). Вне области:
  арт, звук, сохранение, меню Tab/K/Esc, цели, апгрейды, навыки, рыбка, богатый
  карман, кучи, самородки из лотка, финал; полного 1 кг в прототипе достичь
  нельзя (запас ~400 г) — проверяется петля, а не прохождение.
- integrations/data: BalanceConfig (ScriptableObject) со стартовыми числами GDD
  13; обычные C#-классы EconomyRules, GoldLedger, DepositGrid, SluiceCycle;
  композиционный корень GameSession на корне сцены; Input System; минимальный HUD
  на UI Toolkit по пайплайну (короткий HTML → Approval 1 → UXML/USS/C# → Approval 2):
  «Намыто X,X / 1 000 г», монеты, прицел, подсказка у прицела, кольцо/прогресс
  промывки, выбранный инструмент.
- acceptance: EditMode-тесты (формулы creditedDg/скорости/XP, ячейки и выборка,
  цикл желоба, подбор самородка, монеты 1 г = 10 монет); PlayMode smoke (сцена
  стартует без ошибок Console, базовые взаимодействия); сборка
  Builds/Prototype/GoldTon.exe запускается; скриншоты в Artifacts/screenshots/;
  человек играет 15–20 минут и даёт feedback; Console без ошибок.
- delegated assumptions: стартовая доступность всех инструментов и желоба;
  размер залежей 2×24 ячейки; без куч и без высыпания на землю; Esc только
  освобождает курсор (служебно, меню нет).
- confidence: 92%
```

- [x] HTML-макет минимального HUD прототипа в `Artifacts/ui-prototypes/prototype-hud/`
  → Approval 1 (человек, 15.12.2026): макет утверждён; по замечанию человека
  «Намыто» отцентрировано, добавлены подсказки клавиш `B Строительство · X Убрать`,
  пояснение про 1 000 г / тонну; `TAB`/`K` — позже по плану.
- [x] Runtime-логика в `Game.Runtime`: `EconomyRules`, `GoldLedger`, `DepositGrid`,
  `SluiceCycle`, DTO/`BalanceConfig` (числа — GDD 13.1–13.2: порция 3 кг / 7 с /
  1,5–2,5 г; загрузка 10 кг / 12 с / 3,5–5,5 г; ёмкость 5; самородок 2–5 г;
  радиус подбора 1,8 м / 0,25 с; вода ≤ 3 м; монеты 1 г = 10).
- [x] Сцена `Act01_Verkhovye`: река, коса, 2 залежи (6×4), 6 самородков, 3 площадки,
  лагерь-намёк, свет/камера URP. Собирается из кода Editor-скриптом
  `GoldTon.Editor.Stage1SceneBuilder.Build()` (меню `GoldTon/Stage 1/Rebuild Act01 Scene`).
- [x] `FirstPersonWalker` (Input System, `CharacterController`, захват курсора).
- [x] Взаимодействие и инструменты: руки (самородки), лоток (зачерпнуть/держать/
  отпустить/ПКМ слить хвосты, только у воды), лопата (копок 1,2 с, одна загрузка,
  загрузка в желоб / отказ при полном), желоб (постановка `B` на площадку, отмена
  `ПКМ`/`Esc`, удаление `X` только пустым, 5 загрузок, 12 с последовательно,
  `E` забрать концентрат).
- [x] Минимальный HUD на UI Toolkit (`Hud.uxml`, `Hud.uss`, `HudView`,
  `ProgressRingElement`, PNG-иконки из HTML-макета, `PanelSettings` с
  `UnityDefaultRuntimeTheme`). Отличия от HTML: шрифт по умолчанию UI Toolkit
  вместо Rubik (Rubik — этап 2), плоские цвета вместо градиентов/теней.
- [x] EditMode-тесты логики (32/32) и PlayMode smoke + интеграции + ввод через
  Input System (11/11).
- [x] Сборка `Builds/Prototype/GoldTon.exe`, запуск, скриншоты в
  `Artifacts/screenshots/`, лог игрока без ошибок.
- [ ] Approval 2 (человек): HUD в Unity по сравнению с HTML.
- [ ] Ручная проверка человеком 15–20 минут; feedback записан в журнал.

Допущения и решения, принятые при реализации этапа 1 (зафиксировать в отчёте):
- Новые формулировки подсказок: «Лопата полна — загрузите в желоб» (бросили
  копать с полной лопатой), «[ПКМ] Отмена» в режиме удаления, когда прицел не
  на оборудовании.
- Удержание ЛКМ после завершения порции лотка (если прицел всё ещё на ячейке и
  в ней есть порода) автоматически берёт следующую порцию; отпустили — новая
  порция замирает. `ПКМ` — слить хвосты (порция не возвращается в ячейку).
- Желоб стартует неустановленным; площадки подсвечиваются в режиме стройки,
  призрак показывается на наведённой площадке (голубой/красный).
- `Esc` в прототипе освобождает курсор (вне режимов) или отменяет режим
  стройки/удаления; ЛКМ возвращает захват курсора.
- Игрок на слое `Ignore Raycast`, чтобы луч взаимодействия не попадал в
  собственный `CharacterController`.

## Этап 2. Ассеты и стилевой пилот (после подтверждения петли)

- [x] Загрузка минимального набора из раздела 10 `GoldTon_Assets.md` в
  `Artifacts/downloads/` → отбор в `Assets/ThirdParty/<PackName>/`; каждая позиция
  в `Docs/CREDITS.md`, лицензии — в `Docs/licenses/`. (16.12.2026: Kenney Nature
  Kit + 6 аудио-паков + Particle Pack, 10 моделей Quaternius с Poly Pizza, OGA
  Thimras/TinyWorlds/cynicmusic, Rubik, 10 иконок game-icons.net, Gravel043 и
  Ground110 от ambientCG, 2 HDRI Poly Haven. Ultimate Nature Pack заменён на
  Kenney Nature Kit — вариант «всё из одного пака»; UI Pack/Input Prompts не
  качались — HUD свой на UI Toolkit.)
- [x] Обработка звука (ручей 39 с цикл с кроссфейдом из первых 75 с WAV через
  HTTP Range, 48 кГц стерео; Kenney OGG отобраны, сжатие Vorbis в импорте),
  шрифт Rubik (статические Regular/SemiBold/Bold инстансы fontTools из
  `Rubik[wght].ttf` + `OFL.txt`), иконки game-icons.net (4 тона, PNG 128×128),
  текстуры частиц (импорт-настройки в `Stage2AssetImport`).
- [x] Стилевой пилот: `Act01_Verkhovye` пересобрана `Act01SceneBuilder.Build()`
  (замена серого `Stage1SceneBuilder`): 20 деревьев (зелёные/осенние/тёмные),
  валуны дальнего берега, кусты/трава/цветы/грибы/камешки, лилии, лагерь
  (палатка, бочка, ящик, костёр, пень), плоские тёплые цвета берега, текстура
  гравия в русле, полупрозрачная вода с пеной, процедурный небосклон и тёплый
  свет, view-модели лотка и лопаты от первого лица, частицы (пыль копания,
  золотые искры, блики на воде, костёр), звук (`StageAudio`: ручей, лес,
  музыка, шаги, копание, монеты, UI, желоб). Замер: **FPS 772–774** (1600×900,
  vsync off, `PilotPerfProbe` с флагом `-perfProbe`), draw calls ≈ 2 420,
  set-pass ≈ 46–54, треугольников ≈ 164 тыс.; скриншоты
  `Artifacts/screenshots/pilot-*.png`, лог `Artifacts/logs/pilot-run.log` без
  ошибок.
- [x] Финальный HTML HUD и меню (`Tab`, `K`, `B`, `Esc`, тосты, финальный экран) в
  `Artifacts/ui-prototypes/final/` — готов; **Approval 1 получен 16.12.2026**
  («в остальном всё гуд, можно переходить к следующему этапу») после правок:
  подсказки клавиш в 2 столбца, фон с обновлённым берегом. Локальный сервер:
  `http://127.0.0.1:8768/index.html`, `?clean=1`, `?state=<id>`; 19 состояний.
- [ ] Перенос финального HUD и меню в UI Toolkit (UXML/USS/C#,
  `UIDocument` + `PanelSettings`) → Approval 2; side-by-side сравнение с HTML;
  проверка 16:9 / 16:10 / ultrawide. **Следующий шаг.**
- [ ] Решение по составу ассетов после пилота (частично принято: HDRI и
  Ground110 в пилоте не используются, Gold ore и Fish оставлены на этап 3).

Итоги пилота (ответы на вопросы из `GoldTon_Assets.md` §10):
- **Kenney + Quaternius в одной сцене:** сочетаются — оба low-poly с плоскими
  цветами; после приведения к общей тёплой палитре разница в стиле не читается.
- **Читается ли золото:** да — тёплый песчаный цвет залежей, серый гравий и
  бирюзовая вода хорошо отделяют золотые самородки (эмиссия у материала Gold).
- **HDRI:** не использовали — процедурный небосклон + trilight-ambient даёт
  цельное «тёплое небо» без чужеродного фото-фона; кандидат остался на 3.4.
- **1K-текстур:** для русла достаточно; фотосканированная земля на берегу
  выбивается из flat-shaded стиля — берег сделан плоским цветом.
- **FPS / draw calls:** 772–774 FPS при 1600×900 без vsync; ~2,4 тыс. draw calls
  (много мелких моделей и теневой проход) — на RTX 5070 запас большой,
  оптимизация (инстансинг/батчинг) — на этапе 3.4.
- **Rubik в UI Toolkit:** FontAsset, созданный скриптом
  (`FontAsset.CreateFontAsset` + `TryAddCharacters`), в Unity 6000.7
  сохраняется пустым (0 глифов после `SaveAssets`) — в пилоте HUD остался на
  встроенном шрифте; Rubik подключён в HTML-прототипе. Решить при переносе
  финального HUD в UI Toolkit (создать FontAsset через редактор/Font Asset
  Creator или внутренний API).

## Этап 3. MVP «Верховье» (вертикальными срезами, билд после каждого)

- [ ] **3.1 Экономика и прокачка:** 5 карточек × 5 уровней, автосдача 1 г = 10
  монет, уровни 1–6, дерево 15 узлов + 3 венца (доступен один), экраны `Tab` и
  `K`, `BalanceConfig`-тюнинг, EditMode-тесты цен/рангов/очков.
- [ ] **3.2 Цели и флоу:** 7 целей с ретро-зачётом, подсказки, тосты, 3 залежи и
  кучи, богатый карман, золотая рыбка, самородки из лотка, режимы `B`/`X` по GDD.
- [ ] **3.3 Сохранение и меню:** автосейв JSON + `.bak` + атомарная запись,
  `Esc`-меню и настройки, пауза в меню и при потере фокуса, финальный экран
  «Ты прошёл демку!» и «Играть ещё»; тесты сериализации и миграции.
- [ ] **3.4 Полировка:** реальные модели и материалы из шорт-листа, вода, VFX,
  анимации от первого лица, звук и музыка, HUD по утверждённому макету.
- [ ] Каждый срез: EditMode/PlayMode-тесты, сборка, скриншоты, обновление плана.

## Этап 4. Плейтест, баланс и Definition of Done

- [ ] 5–8 новых игроков; замеры времени целей, мест застревания, ощущений.
- [ ] Тюнинг `BalanceConfig` по замерам; повторный прогон узких мест.
- [ ] Чек-лист GDD 17.3: проходимость, время 45–60 мин, ощущения, сохранение,
  60 FPS, возвраты `Tab`/`K`/`B`/`X`/`Esc`, содержание, чистота `CREDITS.md`,
  Release-билд Windows x64 с чистого профиля без интернета.

## Журнал передач

### 15.12.2026 · Этап 0 — бутстрап

- **Что сделано:** создан Unity-проект `G:\GoldTon` (Unity 6000.7.0f1, URP);
  адаптированы правила в `.agents/global-agent-rules/` (3 файла + пайплайн UI с
  заменой Minecraftorio на «Намыть тонну» + 2 pipeline-документа); заведены
  корневой `AGENTS.md`, 4 сборки, структура папок, `Docs/CREDITS.md` и
  `Docs/licenses/`; GDD и `GoldTon_Assets.md` обновлены до v1.1 (UI Toolkit,
  архитектура по правилам, дорожная карта 0–7, ассеты — после прототипа);
  manifest очищен от Cinemachine, Collab Proxy и UGUI, добавлен Test Framework.
- **Проверка:** см. «Verification» в отчёте этапа 0 (batch-компиляция, тесты,
  git-коммит).
- **Границы:** ассеты не скачаны; игровой код и наполнение сцены не создавались
  (это этап 1); шаблонная сцена `Act01_Verkhovye.unity` содержит только
  стартовую камеру/свет URP.
- **Следующее:** этап 1 — серый прототип «Верховья» (Feature Readiness выше).

### 15.12.2026 · Этап 1 — серый прототип «Верховья» (реализовано, ждёт Approval 2 и ручной проверки)

- **Что сделано:** HTML-макет HUD утверждён (Approval 1) и перенесён в UI Toolkit
  (`Assets/_Project/UI/Hud.uxml`, `Hud.uss`, иконки PNG в `UI/Icons/`,
  `PanelSettings.asset`); runtime-логика (`EconomyRules`, `GoldLedger`,
  `DepositGrid`, `SluiceCycle`, `BalanceConfig`), `GameSession`,
  `FirstPersonWalker`, `PlayerTools`, view-компоненты (`DepositView`,
  `NuggetView`, `SluiceAnchorView`, `SluiceView`, `WaterZone`), `HudView` и
  кольцо прогресса на `Painter2D`; сцена `Act01_Verkhovye` пересобрана
  Editor-скриптом `Stage1SceneBuilder.Build()` (серые примитивы, коллайдеры,
  материалы в `Materials/Stage1/`, `Settings/BalanceConfig.asset`); тесты
  `EconomyRulesTests`, `Stage1SceneTests`, `Stage1IntegrationTests`,
  `PlayerToolsInputTests`.
- **Проверка:** EditMode — 32/32 passed (`Artifacts/test-results/editmode.xml`);
  PlayMode — 11/11 passed (`Artifacts/test-results/playmode.xml`); сборка
  `Builds/Prototype/GoldTon.exe` запущена, лог `Artifacts/logs/player-run.log`
  без ошибок; скриншоты в `Artifacts/screenshots/` (старт, лоток «зачерпнуть»,
  промывка с кольцом, пауза, «Нужна вода», стройка, удаление, карточка желоба
  «загрузки 1/5» с концентратом и «пусто»). В сборке вручную-скриптованным
  вводом пройдено: подбор самородков, стройка и установка желоба, загрузка
  лопаты, промывка 12 с, `E` — зачисление 3,6 г, промывка лотком 7 с (+2,1 г).
- **Границы:** без арта, звука, сохранения, меню, целей и прогрессии; запас
  золота сцены 368,2 г (2 залежи 345,7 г + самородки 22,5 г), 1 кг недостижим;
  шрифт — встроенный UI Toolkit, Rubik — этап 2; ассеты не скачивались.
- **Следующее:** Approval 2 (HUD в Unity vs HTML) и ручная проверка человеком
  15–20 минут; по feedback — правки прототипа, затем этап 2 (ассеты, Rubik).

### 16.12.2026 · Этап 2 — ассеты, стилевой пилот, финальный HTML (идёт; ждёт Approval 1)

- **Что сделано:** скачан минимальный набор ассетов в `Artifacts/downloads/`
  (Kenney Nature Kit, Particle Pack, RPG/Impact/Interface/Music Jingles; 10
  моделей Quaternius с Poly Pizza; OGA ручей/лес/музыка; Rubik; 10 иконок
  game-icons.net; ambientCG Gravel043 + Ground110; 2 HDRI Poly Haven) →
  отобрано и обработано в `Assets/ThirdParty/` (~27 МБ): 57 FBX Kenney, 10
  GLB→OBJ (`glb_to_obj.py`), 39 OGG + 2 MP3 + цикл ручья 39 с WAV
  (кроссфейд), 31 PNG частиц, 4×10 PNG иконок, 3 статических Rubik TTF
  (fontTools), текстуры 1K. `Docs/CREDITS.md` и `Docs/licenses/` заполнены
  (включая атрибуцию CC BY 3.0 для иконок и OFL для Rubik).
  `Stage2AssetImport.Configure()` — импорт-настройки моделей/текстур/звука.
  Новый `Act01SceneBuilder.Build()` (вместо `Stage1SceneBuilder`) собирает
  `Act01_Verkhovye` как стилевой пилот: low-poly лес/валуны/лагерь из моделей,
  тёплые плоские цвета берега, текстура гравия в русле, вода с пеной,
  процедурный небосклон, тёплый свет и туман, 20 деревьев и ~180 объектов
  декора, view-модели лотка и лопаты (`FirstPersonViewTools`), частицы
  (`StageFx`), звук (`StageAudio`), `PilotPerfProbe` (флаг `-perfProbe`),
  флаг `-noHud` у `HudView` для чистых фонов. Финальный HTML HUD и меню — в
  `Artifacts/ui-prototypes/final/` (Rubik, иконки game-icons, фон из пилота,
  19 состояний: 8 HUD + 3 вкладки `Tab` + `K` + `B`/установлен + `Esc` +
  финальный экран; `?clean=1`, `?state=<id>`).
- **Проверка:** EditMode 32/32 и PlayMode 11/11 passed (сцена сохраняет
  игровые объекты и имена этапа 1); сборка `Builds/Pilot/GoldTonPilot.exe`
  запущена, лог без ошибок; `[PerfProbe] fps=774 drawCalls≈2420 setPass≈46
  triangles≈164k` на 1600×900; скриншоты пилота (`pilot-start`, `pilot-pan-view`,
  `pilot-shovel-view`, `pilot-camp`, `pilot-clean-start`) и HTML-прототипа
  проверены в браузере (ошибок консоли нет).
- **Границы:** играбельная сцена в билде `Pilot` — та же петля этапа 1, но с
  артом и звуком; геймплей/цели/меню в Unity ещё не переносились (меню и
  финальный экран — только HTML до Approval 1); Rubik в UI Toolkit не
  подключён (проблема сохранения FontAsset в Unity 6000.7, см. выше);
  HDRI и Ground110 в пилоте не используются.
- **Следующее:** Approval 1 по финальному HTML → перенос HUD и меню
  (`Tab`, `K`, `B`, `Esc`, тосты, финальный экран) в UI Toolkit → Approval 2 и
  side-by-side; решение по Rubik FontAsset; затем этап 3 (MVP «Верховье»
  срезами 3.1–3.4).

### 16.12.2026 · Этап 2 — правки по отзыву человека (пилот + HTML перед Approval 1)

- **Дальний берег (пилот):** «горки с деревьями» (ряд крупных валунов с
  травой) убраны — берег теперь спокойный: видимая земляная стенка с травяной
  кромкой сверху, деревья отодвинуты назад (z ≈ 14), у подножия 8 полувкопанных
  камней. Коллайдер берега совпадает с видимой кромкой (z = 11.3, верх y = 1.0),
  поэтому в декоративные камни/берег нельзя войти. Добавлены коллайдеры декора:
  стволы всех 20 деревьев (капсулы), крупные камни (в т.ч. в воде), палатка,
  бочка, ящик, пень, бревно (боксы); кусты, трава, цветы, камешки и лилии — без
  коллизий. Замер после правки: FPS ≈ 1 241, draw calls ≈ 1 093, set-pass ≈ 23,
  треугольников ≈ 81 тыс. (1600×900, vsync off).
- **Лоток и ПКМ (правило изменено по отзыву):** ПКМ («слить хвосты») больше не
  уничтожает порцию — недопромытая порция возвращается в исходную ячейку
  (`DepositGrid.ReturnPortion`, `GameSession.ReturnPanPortionToCell`), запас
  золота в мире не уменьшается. Это расходится с формулировкой GDD v1.1
  («ПКМ — слить хвосты и обнулить порцию», 8.2 «хвосты повторно перемывать
  нельзя») — нужно подтверждение и правка GDD до v1.2.
- **HTML-прототип:** подсказки клавиш внизу справа перестроены в два столбца
  (`TAB Снаряжение / K Навыки / B Строительство` и `X Убрать / ESC Меню`) —
  не заходят на слоты инструментов; фон обновлён на новый берег.
- **Проверка:** EditMode 33/33 (добавлен тест `ReturnPortion_RestoresTakenPortionAndGold`),
  PlayMode 11/11 (тест ПКМ проверяет возврат порции в ячейку); сборка
  `Builds/Pilot/GoldTonPilot.exe` пересобрана, лог без ошибок.
- **Открытые вопросы к дизайну:** что происходит после 1 000 г (в MVP — финальный
  экран и «Играть ещё» в том же «Верховье», мир не меняется; «Порог» — только в
  полной версии); возврат порции по ПКМ (внести в GDD v1.2?).

### 16.12.2026 · Этап 2 — коллизии ячеек залежи; Approval 1 получен

- **Баг:** у полностью выкопанной ячейки залежи оставалась коллизия (общий
  `BoxCollider` на корне залежи) — игрок стоял на «пустоте». Исправлено:
  коллайдеры перенесены на отдельные ячейки (кубик ячейки = меш + `BoxCollider`),
  при выработке ячейка отключается вместе с коллайдером; корневой коллайдер
  убран (в старых сценах принудительно отключается в `DepositView.Initialize`).
  `PlayerTools.ResolveAim` ищет `DepositView` через `GetComponentInParent`.
  Добавлен PlayMode-тест `DepletedCell_RemovesItsCollider_AndNeighboursStaySolid`
  и обновлена проверка сцены в EditMode. Побочный эффект: по оставшимся ячейкам
  (высота 0,32–0,41 м) можно подняться — `stepOffset` 0,4 м.
- **Проверка:** EditMode 33/33, PlayMode 12/12; `Builds/Pilot/GoldTonPilot.exe`
  пересобран, лог без ошибок.
- **Approval 1:** финальный HTML HUD и меню утверждены человеком (16.12.2026).
  Следующий шаг — перенос HUD и меню в UI Toolkit (Approval 2), затем этап 3
  (MVP «Верховье» срезами 3.1–3.4).
