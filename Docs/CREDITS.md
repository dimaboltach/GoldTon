# CREDITS · «Намыть тонну»

Журнал сторонних ассетов. Строка на каждый ассет или пак: название, автор,
ссылка, лицензия, что изменено, где используется. Лицензии и снимки страниц —
в `Docs/licenses/<автор>/`.

**Статус на 16.12.2026 (этап 2): сторонние ассеты подключены к стилевому
пилоту.** Скачано в `Artifacts/downloads/` (git-игнор), отобрано в
`Assets/ThirdParty/`. Шорт-лист и правила — `gamedesign/GoldTon_Assets.md`
(v1.1), разделы 10–11.

## 3D-модели

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| Nature Kit 2.1 (57 моделей: деревья, кусты, трава, цветы, камни, коряги, пни, лилии, грибы, скалы) | Kenney (kenney.nl) | https://kenney.nl/assets/nature-kit | CC0 (`Docs/licenses/Kenney/License_nature-kit.txt`) | Отобраны 57 FBX из 330; материалы заменены на палитру пилота (URP/Lit); масштаб нормализован в сцене; коллайдеры убраны | Берег, дальний берег, лес, камни, лилии, декор (`Assets/ThirdParty/KenneyNatureKit/`) |
| Shovel | Quaternius (Poly Pizza) | https://poly.pizza/m/oNBQSf87ZJ | CC0 (`Docs/licenses/QuaterniusPolyPizza/`) | GLB → OBJ (`glb_to_obj.py`), палитра (Wood/AccentRed/Steel) | View-модель лопаты от первого лица (снова в v2.2) |
| Pan | Quaternius (Poly Pizza) | https://poly.pizza/m/f9my9iJZMv | CC0 | GLB → OBJ, палитра пилота | View-модель лотка от первого лица |
| Gold Rocks | Quaternius (Poly Pizza) | https://poly.pizza/m/49NgnJzOHc | CC0 | GLB → OBJ, палитра (Gold/Stone) | Визуал 6 самородков |
| Pickaxe Wood | Quaternius (Poly Pizza) | https://poly.pizza/m/Ip2iXOq381 | CC0 (`Docs/licenses/QuaterniusPolyPizza/`) | GLB → OBJ (`glb_to_obj.py`), атлас `PickaxeWood_tex0.png`, материал `PickaxeWoodMat` (URP/Lit) | View-модель кирки от первого лица (v2.2) |
| Tent, Barrel, Crate, Bonfire, Tree Stump with Moss | Quaternius (Poly Pizza) | https://poly.pizza/m/5Q7qIrfDxA · `ONdghDBByN` · `3VGWnZPXmG` · `Azj9hJwwwG` · `nFvEbUX6LE` | CC0 | GLB → OBJ, палитра пилота | Лагерь на южном берегу |
| Gold ore | Quaternius (Poly Pizza) | https://poly.pizza/m/i1ic0r7FUI | CC0 | GLB → OBJ (с атласом `GoldOre_tex0`) | Скачан, в пилоте не размещён (запас для богатого кармана, этап 3) |
| Fish | Quaternius (Poly Pizza) | https://poly.pizza/m/BEcU9rjiAq | CC0 | GLB → OBJ | Скачан, в пилоте не размещён (золотая рыбка — этап 3) |

Не скачано/не использовано: Ultimate Nature Pack (Quaternius) — заменён на
Kenney Nature Kit (вариант «всё из одного пака», `GoldTon_Assets.md` 3.3).

| Truck Flat, Car Kit colormap (Kenney Car Kit) | Kenney (kenney.nl) | https://kenney.nl/assets/car-kit · зеркало glTF: https://github.com/shorepine/kenney (`3d/car/`) | CC0 | GLB → OBJ (`kenney_glb_convert.py`), атлас `colormap.png` (V перевёрнут под OBJ/Unity), материал `KenneyCarMat`; колёса/кузов — оригинальная модель | Фура на дворе, три фуры финальной кассцены (v2.8) |
| Factory Kit: Machine Fortified, Hopper High Square, Cog A/B/C, Warning Orange | Kenney (kenney.nl) | https://kenney.nl/assets/factory-kit · зеркало glTF: https://github.com/shorepine/kenney (`3d/factory/`) | CC0 | GLB → OBJ, атлас `colormap.png`, материал `KenneyFactoryMat`; шестерни вращаются вокруг оси | Дробилка на дворе (корпус, бункер, вращающиеся шестерни, ограждения), v2.8 |
| Остальные модели Factory Kit / Car Kit (`truck`, `delivery`, `delivery-flat`, `tractor-shovel`, `conveyor*`, `hopper-square/round`, `machine-window`, `crane`, `robot-arm-a`, `pipe-large-valve`, `piston-round`, `structure-yellow-*`, `cog-d`) | Kenney (kenney.nl) | то же зеркало | CC0 | GLB → OBJ | Скачаны в `Assets/ThirdParty/KenneyVehiclesFactory/Models` как запас для следующих этапов, в сцене пока не размещены |

## Звук и музыка

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| Park ambiences — `park_ambience_river.wav` | Thimras (OpenGameArt) | https://opengameart.org/content/park-ambiences | CC0 (`Docs/licenses/OpenGameArt/Thimras_park_ambiences.html`) | Из первых 75 с (HTTP Range) вырезан цикл 39 с с кроссфейдом 1,8 с, нормализован (−3 дБ), 48 кГц стерео → `park_ambience_river_loop.wav` | Эмбиент ручья (2D-петля) |
| Forest Ambience | TinyWorlds (OpenGameArt) | https://opengameart.org/content/forest-ambience | CC0 | Без изменений (MP3) | Эмбиент леса (2D-петля) |
| Town Theme RPG | cynicmusic (OpenGameArt) | https://opengameart.org/content/town-theme-rpg | CC0 | Без изменений (MP3) | Тёплая фоновая музыка |
| Rain (50 с) — `amb_rain2.ogg` | Kresiek The Furry (OpenGameArt) | https://opengameart.org/content/amb-rain-loop-2 | CC0 (`Assets/ThirdParty/OGA/Kresiek/License.txt`) | Из записи GoPro Hero 12 (12+ мин) взяты первые 50 с и сведены в бесшовную петлю кроссфейдом 2 с → `rain_loop.ogg` | Дождь и гроза (`StageAudio.RainClip`; `Assets/ThirdParty/OGA/Kresiek/`) |
| Ambient Bird Sounds | isaiah658 (OpenGameArt) | https://opengameart.org/content/ambient-bird-sounds | CC0 (`Assets/ThirdParty/OGA/isaiah658/License.txt`) | 30,7 с OGG переименован в `birds_ambient.ogg`, без обработки | Птицы в ясную/облачную погоду (`StageAudio.BirdsClip`; `Assets/ThirdParty/OGA/isaiah658/`) |
| Hail_2 (Freesound 842650) | heklei (Freesound) | https://freesound.org/people/heklei/sounds/842650/ | CC0 (`Assets/ThirdParty/Freesound/Heklei/License.txt`) | 34 с-петля с кроссфейдом 2 с, мягкое ограничение и выравнивание громкости → `hail_loop.ogg` | Звук града (`StageAudio.HailClip`; `Assets/ThirdParty/Freesound/Heklei/`) |
| Wind Arctic Cold, Synthesized (Freesound 877968) | Qvantor (Freesound) | https://freesound.org/people/Qvantor/sounds/877968/ | CC0 (`Assets/ThirdParty/Freesound/Qvantor/License.txt`) | 33 с-петля, громкость поднята ×1,8 → `wind_loop.ogg` | Ветер в снег/облачность/грозу (`StageAudio.WindClip`; `Assets/ThirdParty/Freesound/Qvantor/`) |
| Thunder one-shots: thunder11 (696550), Closeup Thunder Strike 01 (840628), long thunder edited (195436) | saha213131, loganzsound, Littlebrojay (Freesound) | https://freesound.org/people/saha213131/sounds/696550/ · https://freesound.org/people/loganzsound/sounds/840628/ · https://freesound.org/people/Littlebrojay/sounds/195436/ | CC0 (`Assets/ThirdParty/Freesound/Thunder/License.txt`) | Три OGG-превью выровнены по громкости и мягко ограничены → `thunder_1/2/3.ogg` | Раскаты грома при вспышках молний в грозу (`StageAudio`; `Assets/ThirdParty/Freesound/Thunder/`) |
| RPG Audio (50), Impact Sounds (130), Interface Sounds (100), Music Jingles (85) | Kenney (kenney.nl) | https://kenney.nl/assets/rpg-audio · `impact-sounds` · `interface-sounds` · `music-jingles` | CC0 (`Docs/licenses/Kenney/`) | Отобрано 12 + 18 + 15 + 6 OGG; сжатие Vorbis в импорте | Шаги, копание, монеты, клики UI, «стук» желоба, джинглы (`Assets/ThirdParty/KenneyAudio/`) |

## VFX

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| Particle Pack (31 текстура PNG 512×512) | Kenney (kenney.nl) | https://kenney.nl/assets/particle-pack | CC0 (`Docs/licenses/Kenney/License_particle-pack.txt`) | Отобраны dirt, spark, star, light, flame, smoke, twirl, magic и др. | Частицы: пыль копания, золотые искры, блики на воде, костёр (`Assets/ThirdParty/KenneyParticles/`) |

## Текстуры

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| Gravel043 (1K-JPG: Color, NormalGL) | ambientCG | https://ambientcg.com/a/Gravel043 | CC0 (`Docs/licenses/ambientCG/`) | Импорт 1K, Repeat, Normal Map | Русло реки под водой (`Materials/Stage1/RiverBed.mat`) |
| Ground110 (1K-JPG: Color, NormalGL) | ambientCG | https://ambientcg.com/a/Ground110 | CC0 | Импорт 1K | В пилоте не применён (см. `ambientCG/NOTE.md`) |
| HDRI `autumn_forest_03` (1K), `belfast_sunset_puresky` (1K) | Poly Haven | https://polyhaven.com/a/autumn_forest_03 | CC0 (`Docs/licenses/PolyHaven/`) | Без изменений | Кандидаты, в сцене не используются (см. `PolyHaven/NOTE.md`) |

## Шрифты

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| Rubik (переменный `Rubik[wght].ttf`) | The Rubik Project Authors (Hubert & Fischer, Meir Sadan) | https://github.com/google/fonts/tree/main/ofl/rubik · https://fonts.google.com/specimen/Rubik | SIL OFL 1.1 (`Docs/licenses/Rubik/OFL.txt`, в `Assets/ThirdParty/Rubik/OFL.txt`) | Инстансы статических начертаний Regular (400), SemiBold (600), Bold (700) через fontTools | HTML-прототип HUD/меню (`Artifacts/ui-prototypes/final/fonts/`). В UI Toolkit Unity пока не подключён (см. `DEVELOPMENT_PLAN.md`, журнал этапа 2) |

## Иконки

| Ассет | Автор | Источник | Лицензия | Что изменено | Где используется |
| --- | --- | --- | --- | --- | --- |
| 10 иконок: gold-nuggets, gold-stack, coins-pile, gold-mine, miner, beach-bucket, empty-wood-bucket (Delapouite); trench-spade (Skoll); spade, locked-chest (Lorc) | Delapouite, Lorc, Skoll (game-icons.net) | https://game-icons.net/ | **CC BY 3.0** (`Docs/licenses/GameIcons/`) | Перекраска в 4 тона палитры (cream, gold, muted, dark), растеризация PNG 128×128 | HTML-прототип финального HUD/меню (иконки карточек улучшений, ветвей навыков, оборудования); в Unity — после Approval 1 |

## Сгенерировано в проекте

- Иконки слотов инструментов «Сердца горы» `icon-pick.png`, `icon-jack.png`,
  `icon-dynamite.png`, `icon-drill.png`, `icon-cutter.png` (128×128 PNG) и
  ранее `icon-shovel.png`, `icon-hand.png`, `icon-lock.png`, `icon-coin.png`,
  `icon-nugget.png` нарисованы скриптами PIL в самом проекте (не сторонние
  ассеты, атрибуция не требуется). Иконки `icon-pan/ejector/monitor.png`
  прежней игры удалены.
- Иконки `icon-backpack.png` и обновлённая `icon-pick.png` (кирка с двусторонним изогнутым остриём вместо прежнего топора/крюка, 128×128) нарисованы скриптами PIL в проекте;
  материалы `Materials/Stage1/GodGold.mat`, `GodRobe.mat`, `VillageWall.mat`,
  `Thatch.mat`, `ThatchDark.mat`, `Water.mat`, `SkinDark.mat` создаются
  `Act01SceneBuilder` на URP/Lit (плоские лоу-поли цвета).
- Материалы `Materials/Stage1/Rock*.mat`, `GroundGrass.mat`, `PathDirt.mat`,
  `FarHill.mat` — плоские лоу-поли материалы, создаются `Act01SceneBuilder` на URP/Lit.
  Экспериментальные процедурные текстуры пород (v2.1, PIL) были отклонены
  человеком и удалены — в игре их нет.

## Атрибуция (CC BY 3.0 / OFL)

- **Иконки:** Delapouite, Lorc, Skoll — game-icons.net (CC BY 3.0), изменены
  (перекрашены). Атрибуция должна быть видима в игре (футер экранов `Tab`/`K`
  или экран «О игре» в `Esc`); строка для футера: `Иконки: Delapouite, Lorc,
  Skoll · game-icons.net · CC BY 3.0`.
- **Шрифт Rubik:** © The Rubik Project Authors, SIL Open Font License 1.1;
  текст лицензии распространяется вместе со шрифтом (`fonts/OFL.txt` в
  HTML-прототипе, `Assets/ThirdParty/Rubik/OFL.txt`).
- Остальные ассеты — CC0, атрибуция не обязательна и приведена в таблицах выше.
- Фильмы в игре (v2.9) — живой многоплановый кинопролёт камерой по собственной сцене проекта (`VillageView`, без видеофайлов, MP4-рендер и `FilmPlayer` удалены); сторонних видео, музыки и звука в них нет.
- Деревья игровой зоны (`ForestView`), луг с травой и цветами (`MeadowView`), дорога-продолжение (`RoadMap`), фоновые горы/лес/водопад (`BackdropView`) и погода (`WeatherView`) — процедурная генерация в проекте, сторонних моделей, текстур и видео не используют.
- Звуки погоды (v2.17): дождь — **Kresiek The Furry «AMB Rain Loop 2»** (50 с, CC0), птицы — **isaiah658 «Ambient Bird Sounds»** (CC0), град — **heklei «Hail_2»** (CC0, Freesound), ветер — **Qvantor «Wind Arctic Cold, Synthesized»** (CC0, Freesound), гром — три CC0-клипа с Freesound (saha213131, loganzsound, Littlebrojay). Все клипы назначаются в `StageAudio.ConfigureWeatherClips` из `Act01SceneBuilder.BuildAudio`; процедурный `StageAudio.CreateRainClip` (3 с) оставлен только запасным вариантом, если дождевой клип не назначен. Прежний `Assets/ThirdParty/OGA/Ylmir/` удалён.
- Звук вьюги для снега (v2.22): `Assets/_Project/Audio/blizzard_loop.wav` (24 с, 22,05 кГц, моно, бесшовная петля) — **собственный процедурный синтез проекта** (Python/numpy: полосовой шум с периодическими порывами и воющим свистом), сторонние сэмплы и лицензии не используются. Снег в `StageAudio` играет только этот луп; `Qvantor wind_loop.ogg` (CC0) остался тихим фоном для облачной погоды и грозы.
- Торговец и лавка (`BuildMerchant`, `MerchantNpcView`), фоновая трава (`BackdropView.BuildBackdropGrass`), икосаэдровые кроны (`ForestView`) — процедурная генерация в проекте, сторонних ассетов не используют.

## Изменения v2.23

- Лопата удалена из игры полностью: её иконка `Assets/_Project/UI/Icons/icon-shovel.png` удалена из проекта, карточка, слот, модель в руках и модель удалённого игрока убраны. Файл `Assets/ThirdParty/QuaterniusPolyPizza/Models/Shovel.obj` (CC0) остаётся в стороннем пакете как неиспользуемый исходник.
- 8 уникальных моделей находок (`Act01SceneBuilder.BuildArtifactModel`) и стенд находок (`ArtifactStandView`) — собственная процедурная low-poly геометрия проекта из примитивов и материалов проекта; сторонние ассеты не добавлялись. Имена и бусты находок — `Runtime/World/ArtifactCatalog.cs`.

## Изменения v2.24

- Модель удалённого игрока (`NetworkSession.BuildAvatar`, `BuildHairStyles`, `BuildHeadwearModels`) и превью персонажа (`CharacterPreviewView`) — собственная процедурная low-poly геометрия и UI-элементы проекта из примитивов; сторонние модели, текстуры и ассеты не добавлялись. Палитры и подписи — `Runtime/Network/CharacterLook.cs`.

## Изменения v2.26

- «Павильон стиля» (`Act01SceneBuilder.BuildStylePavilion`) — собственная процедурная low-poly постройка проекта из примитивов и материалов проекта (дерево, фиолетовая ткань, золото, зеркало, манекен, фонари); сторонние модели, текстуры и ассеты не добавлялись.

## Изменения v2.27

- Продавец-стилист у «Павильона стиля» (`Act01SceneBuilder.BuildStylistBody`) — собственная процедурная low-poly модель из примитивов и 8 собственных flat-материалов проекта (`StyleCoat`, `StyleCoatTrim`, `StyleVest`, `StyleTrousers`, `StyleBeret`, `StyleSkin`, `StyleHair`, `StyleTape` в `Assets/_Project/Materials/Stage1/`); фототекстуры и сторонние ассеты не добавлялись.


## Изменения v2.28

- «Кристальный зал» и обновлённая генерация горы (`MountainGrid`) — процедурные воксельные данные и существующие flat-материалы пород проекта; сторонние модели, текстуры и звуки не добавлялись.
- Кучи выпавшей руды (`DroppedOreView`) — собственная процедурная low-poly геометрия на основе `SurfaceNetsMesher.CreateDebrisRockMesh` и материалы URP/Lit, создаваемые в рантайме; фототекстуры и сторонние ассеты не использовались.
- Пещерное приглушение звука (`StageAudio`) использует встроенный `AudioLowPassFilter` Unity и уже подключённые CC0-лупы дождя/града/птиц/ветра, вьюгу проекта и клипы грома; новых аудиофайлов нет.


## Материалы v2.29

- Новых сторонних загрузок в v2.29 не было. Для обжитого лагеря и склада у дробилки переиспользованы уже подключённые CC0-ассеты из `Assets/ThirdParty/`:
  - **Kenney Nature Kit 2.1** (CC0, `Docs/licenses/Kenney/License_nature-kit.txt`): `campfire_stones.fbx` (костёр в каменном кольце), `log_large.fbx` (сиденье у костра), `log_stack.fbx` (поленницы у костра и дробилки), `sign.fbx` (лагерная табличка), `tent_smallClosed.fbx` (вторая маленькая палатка).
  - **Quaternius / Poly Pizza** (CC0, `Docs/licenses/QuaterniusPolyPizza/`): `Pan.obj` (лоток на пеньке), `PickaxeWood.obj` (кирка у ящиков, атлас `PickaxeWoodMat`), `Shovel.obj` (лопата на складе у дробилки), `GoldRocks.obj` (куча руды у дробилки), а также уже использовавшиеся `Barrel.obj`, `Crate.obj`, `TreeStumpMoss.obj`, `Bonfire.obj`, `Tent.obj`.


## Материалы v2.30

- Новых сторонних загрузок в v2.30 не было. Для факела, HUD и лагеря переиспользованы уже подключённые материалы проекта (частицы `ParticleSmoke` из Kenney Particle Pack, CC0; палитра `Wood`/`WoodDark`/`IronDark`/`EmissionOrange`/`EmissionSpark`), а также существующие CC0-модели Kenney Nature Kit и Quaternius Poly Pizza (`TreeStumpMoss.obj`, `Pan.obj` и др.).
- Процедурно сгенерированы специально для проекта (собственные материалы, не сторонние ассеты):
  - `Assets/_Project/UI/Icons/gear-torch.png` и `gear-ladder.png` — пиктограммы факела и лестницы для HUD (64×64 RGBA, нарисованы скриптом проекта).
  - `Assets/_Project/Audio/torch_embers_loop.wav` — зацикленный звук потрескивающих углей (5,75 с, моно 22,05 кГц, 16 бит), синтезирован процедурно (шумовые щелчки/угли + низкочастотная подложка с кроссфейдом для бесшовной петли).


## Материалы v2.31

- Новых сторонних загрузок в v2.31 не было. Весь мир использует прежние материалы и текстуры; для обводки добавлен собственный шейдер проекта `Assets/_Project/Shaders/BorderlandsOutline.shader` и материал `Assets/_Project/Materials/BorderlandsOutline.mat` (full-screen edge-пасс по глубине и нормалям, без изменения текстур мира).
- Обводка Borderlands вдохновлена визуальным стилем серии игр Borderlands (Gearbox Software); код шейдера и настройки пасса написаны для проекта, сторонние ассеты не заимствовались.

## Материалы v2.32

- Новых сторонних загрузок в v2.32 не было. Обводка использует существующий собственный шейдер проекта `Assets/_Project/Shaders/BorderlandsOutline.shader` и материал `Assets/_Project/Materials/BorderlandsOutline.mat`; сглаживание — встроенный в URP пакет `com.unity.render-pipelines.universal` SMAA (новых ассетов не добавлено).
