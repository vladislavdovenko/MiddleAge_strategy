> **ІСТОРИЧНИЙ ЗНІМОК Economy Iteration 1.** Не використовувати для сигнатур Iteration 2. Актуальна специфікація: [TECHNICAL_SPECIFICATION.md](TECHNICAL_SPECIFICATION.md).

> Допоміжний автоматизований покажчик декларацій попередньої редакції. Нормативна документація: [TECHNICAL_SPECIFICATION.md](TECHNICAL_SPECIFICATION.md). Не є самостійною інженерною специфікацією.

# Project 0.2.0 — технічна специфікація вихідного коду

**Редакція:** Economy Iteration 1, після рефакторингу, 2026-12-07.  
**Статус:** довідник фактичного стану джерел, не нове ТЗ і не сертифікат працездатності.  
**База:** каталог `econ_refactor`. Усі шляхи нижче відносні до кореня архіву.

Документ призначений для розробника, техліда і наступного агента. Перед зміною модуля потрібно звірити його API, власника стану і конфігурацію. Дозволені значення вказані за фактичними перевірками коду; рекомендації для балансування не є додатковими обмеженнями. Довідник складено статично: C# не компільовано, типи `var` і локальних виразів остаточно визначає компілятор. Старі документи Resource Lab залишені як історичні матеріали; `Economy-iteration-01.md` описує попередню редакцію і не є актуальним описом назв, Routing та першого засівання.

## 1. Архітектура і межі відповідальності

```text
Apps/Headless  ──> WorldGenerator ──> GeneratedWorld ──> WorldBuilder
                                                        │
                                                 WorldSimulator
                                                        │ IWorldModule
                  ┌───────────────┬─────────────┬───────┴────────┬───────────┐
              Resources       WorldObjects    Economy          Routing    Knowledge
                  └───────────────┴─────────────┴────────────────┴───────────┘
                              EconomicInteractions (предметні API)
```

WorldSimulator не має предметних залежностей. WorldBuilder є місцем композиції конкретних реалізацій. EconomicInteractions виконує погоджені операції між API; у цій редакції ще містить значну частину циклу споживання, ренти та виконання угод. Не вважати це остаточним розподілом логіки. Модулі незалежні за власним станом; запаси не дублюються в Economy. Knowledge зараз спеціалізований на MarketReport, а не на універсальних знаннях. Routing незалежний від економіки, але ще не є глобальним сервісом рухомих сутностей.

| Модуль / ID | Власник стану | Публічна межа | Розклад / версія |
| --- | --- | --- | --- |
| WorldSimulator | спільний час, список модулів | WorldSimulator; IWorldModule | найближча подія; WorldSave schema 1 |
| Resources / resources | матриці, профілі, впливи, ізольовані запаси, баланси | IResourceModel, IResourceModelFactory | ResourceModule v1; NextUpdateHour |
| WorldObjects / objects | Site, Field, Development, Demography, SiteDefinition | IObjectModel | v2; виклики з Interactions, NextHour=null |
| Economy / economy | гаманці, котирування, каравани, журнал | IEconomyModel | v2; виклики з Interactions |
| Routing / routing | граф RouteEdge, відкритість ребер | IRoutingModel, IRouteGraphBuilder | v1; за запитом |
| Knowledge / knowledge | черга повідомлень та останні відомості | IKnowledgeModel | v1; найближча доставка |
| Interactions / world.economic-interactions | наступний момент циклу, посилання на API | IWorldModule; EconomicInteractions | v1; щогодини |
| WorldGenerator | не зберігає живий світ; створює початкові дані | Generate | одноразово |
| WorldBuilder | композиція, ResourceModule, BuiltWorld | Build/Restore | одноразово; SimulationSave schema 2 |

### Правила інтеграції

- Модулі викликаються через предметні інтерфейси. Core не має звертатися до внутрішніх колекцій іншого Core. `ResourceAccess` є адаптером API, а не альтернативною ресурсною математикою.
- Для ігрового клієнта передбачено майбутній централізований API команд. Наразі `BuiltWorld` повертає предметні API з методами зміни стану; це не повністю реалізований контроль доступу. Загального транзакційного механізму між кількома модулями ще немає. `Restore` координатора має відкат, але це не атомарність торговельної угоди.
- Фізичні запаси належать Resources; грошові рахунки Economy; чисельність і зайняті поля WorldObjects; маршрути Routing; відомості Knowledge. `SownSeed` у Field є кількістю вже витраченого насіння поточного циклу, а не додатковим складом.
- Збереження включає спільний час, модульні версії, незавершені роботи, каравани, повідомлення. Не підміняти фактичний стан новим пресетом при відновленні. Перевіряти сумісність схем.

## 2. Типи, одиниці та ідентифікатори

| Тип / поняття | Формат і межі |
| --- | --- |
| int | 32-бітове ціле зі знаком; населення, індекси, розмір, лічильники. Для населення/розмірів додаткові обмеження наведені нижче. |
| long | 64-бітове ціле; послідовність подій, сумарні народження/смерті. |
| double | IEEE 754; модельний час, ресурси, відстані, швидкості. Для конфігурацій потрібні скінченні значення; конкретні перевірки залежать від методу. |
| decimal | грошові рахунки, платежі, бюджет; невід’ємні, без створення грошей переказом; суми в абстрактних монетах. |
| bool | true/false; перемикач механіки або властивості. |
| string / string? | рядок ID, назва або опис; ? допускає null. ID зіставляються точно; файлові ID SafeName: A–Z, a–z, 0–9, _, -, 1–80 символів. |
| T[] | масив указаного типу; порядок може бути суттєвий (маршрут, клітинки, час). |
| Dictionary<K,V> | словник ключ→значення; JSON-словники з рядковими ключами; внутрішні складені ключі серіалізуються через DTO. |
| record | тип даних C# з позиційними властивостями або init-властивостями; знімок не обов’язково глибоко незмінний. |
| var | тип виводиться C# з ініціалізатора; не динамічний тип. |
| enum | набір допустимих значень за декларацією; JSON-конвертер рядкових enum. |
| Cell | цілий індекс 0..Width*Height-1; x=Cell%Width, y=Cell/Width; рядковий порядок. X/Y Site у метрах. |
| Hour / DueHour / NextHour | модельні години; 24 год/доба, 168 год/тиждень. null NextHour означає відсутність запланованої події. |
| ResourceId | ідентифікатор шару, матеріальна одиниця за ResourceType.Unit; food/wood/goods — абстрактні од., не кг. |
| Risk / Fraction | безрозмірна частка 0..1, якщо перевірено; не відсоток 0..100. |
| PerHour / PerPersonDay | одиниць ресурсу на годину / одиниць на людину за добу. |
| JsonElement | серіалізований стан модуля; не універсальна команда. |

## 3. Фактичний цикл світу

1. WorldGenerator читає профілі, генерує природну карту, розміщує об’єкти і викликає IRouteGraphBuilder. WorldBuilder створює Resource Core та решту модулів, переводить комірки поселень у `settlement`, створює склади й джерела впливу.
2. Окремий екземпляр ресурсної моделі прогріває тільки конкурентні впливи (100 кроків за стандартним налаштуванням). Основний час не витрачається. Стан впливів переноситься до основного світу.
3. `EconomicInteractions.Initialize` запускає початкові ринкові/земельні операції. Tick виконує FinishDevelopment → Harvest → ConsumeAndProduce → (щодня) ReviewPopulation → ReconcileLand → (періодично) ReviewMarkets → AdvanceCaravans → SendReports → Dispatch → перевірка грошової маси. Повідомлення Knowledge мають власний розклад, фізика Resources теж.
4. Освоєння поля: ceil(населення/HouseholdPeople), підбір найближчої придатної комірки, резервування завдання, списання вартості; тривалість max(1, ceil(distance×HoursPerCell)). Зайві поля занедбуються від найдальших. Зміна типу не очищає ресурс комірки; невитрачений резерв насіння випускається на землю.
5. Засівання: необхідний фонд = HarvestPerField×SeedFraction. Фактичне насіння вилучається на початку циклу, кількість зберігається у Field.SownSeed. Урожай = HarvestPerField×min(availableSeed, required)/required; за нульового засівання урожай нуль. Частина врожаю резервується, потенційна рента розподіляється за впливом. Політика поповнення насіння зі складу села є тимчасовою, не затвердженим законом. Вартість освоєння не включає автоматично повний фонд насіння.
6. Споживання/виробництво: доступні матеріали й місткість обмежують рецепти, продукція за добовою нормою переводиться в годинну; харчування записується у WorldObjects. Демографія переглядається раз на добу. Приріст та смертність акумулюють дробові залишки, населення ціле.
7. Ринок: цільова забезпеченість, згладжування, bid/ask, захищений резерв і бюджет. TradePlanner розраховує рейс за відомостями, не гарантує угоди. На прибутті фактичні ціни та запаси перевіряються повторно. Рейс першої ітерації має один торговельний пункт; список Itinerary передбачає наступне розширення. Ризик реалізується частковою втратою вантажу. Повернення розвантажує склад і гаманець.
8. Рівновага не є окремою функцією; статистика її досягнення не підтверджена. Довготривалі тести, обговорення 9.3+ та повна інтерактивна World Lab залишаються відкритими.

## 4. Папки та файли

| Папка | Призначення | Файлів безпосередньо |
| --- | --- | --- |
| `.github` | налаштування GitHub | 0 |
| `.github/workflows` | CI перевірки | 1 |
| `Apps` | точки входу застосунків | 0 |
| `Apps/Headless` | консольний запуск без графіки | 2 |
| `Content` | контент і початкові параметри сценарію | 0 |
| `Content/Campaigns` | сценарні пресети | 0 |
| `Content/Campaigns/EconomyTest` | конфігурації Standard та CampaignScale | 2 |
| `Content/Shared` | резерв спільного контенту | 0 |
| `Docs` | документація | 0 |
| `Docs/Architecture` | архітектурні документи | 1 |
| `Engine` | ядро рушія | 0 |
| `Engine/Contracts` | контракти модульного часу і збереження | 2 |
| `Engine/Interactions` | операції між предметними API | 4 |
| `Engine/Models` | незалежні моделі | 0 |
| `Engine/Models/Economy` | гроші, ринки, рейси, розрахунки виробництва | 0 |
| `Engine/Models/Economy/API` | предметні контракти і типи | 2 |
| `Engine/Models/Economy/Core` | власник стану, алгоритми | 5 |
| `Engine/Models/Economy/Data` | редаговані визначення і пресети | 1 |
| `Engine/Models/Economy/Tests` | модульні перевірки або резерв | 0 |
| `Engine/Models/Knowledge` | доставка і зберігання ринкових відомостей | 0 |
| `Engine/Models/Knowledge/API` | предметні контракти і типи | 2 |
| `Engine/Models/Knowledge/Core` | власник стану, алгоритми | 2 |
| `Engine/Models/Knowledge/Data` | редаговані визначення і пресети | 0 |
| `Engine/Models/Knowledge/Tests` | модульні перевірки або резерв | 0 |
| `Engine/Models/Resources` | ресурсна фізика, впливи та склади | 3 |
| `Engine/Models/Resources/API` | предметні контракти і типи | 2 |
| `Engine/Models/Resources/Benchmarks` | вимірювання продуктивності Resource Core | 2 |
| `Engine/Models/Resources/Core` | власник стану, алгоритми | 8 |
| `Engine/Models/Resources/Data` | редаговані визначення і пресети | 0 |
| `Engine/Models/Resources/Data/Definitions` | каталоги ресурсів та місцевості | 2 |
| `Engine/Models/Resources/Data/Presets` | готові набори параметрів | 0 |
| `Engine/Models/Resources/Data/Presets/Experiments` | склади експериментів | 4 |
| `Engine/Models/Resources/Data/Presets/Landscapes` | правила генерації природної карти | 6 |
| `Engine/Models/Resources/Data/Presets/Objects` | пресети ресурсних об’єктів, не WorldObjects | 4 |
| `Engine/Models/Resources/Data/Presets/Physics` | профілі механік | 5 |
| `Engine/Models/Resources/Data/Presets/Terrain` | матриця властивостей ресурс × місцевість | 4 |
| `Engine/Models/Resources/Docs` | документація | 9 |
| `Engine/Models/Resources/Docs/UX_reference` | макети попередньої Resource Lab | 6 |
| `Engine/Models/Resources/Headless` | консольний запуск без графіки | 2 |
| `Engine/Models/Resources/Lab` | Godot-інтерфейс Resource Lab | 7 |
| `Engine/Models/Resources/Support` | JSON, файли, генератор, RGB-кодування | 3 |
| `Engine/Models/Resources/Tests` | модульні перевірки або резерв | 5 |
| `Engine/Models/Resources/Tests/Fixtures` | тестові вектори і вхідні дані | 4 |
| `Engine/Models/Routing` | граф і пошук шляхів | 0 |
| `Engine/Models/Routing/API` | предметні контракти і типи | 2 |
| `Engine/Models/Routing/Core` | власник стану, алгоритми | 3 |
| `Engine/Models/WorldObjects` | стаціонарні об’єкти, господарства, демографія | 0 |
| `Engine/Models/WorldObjects/API` | предметні контракти і типи | 2 |
| `Engine/Models/WorldObjects/Core` | власник стану, алгоритми | 4 |
| `Engine/Models/WorldObjects/Data` | редаговані визначення і пресети | 1 |
| `Engine/Models/WorldObjects/Tests` | модульні перевірки або резерв | 0 |
| `Engine/Persistence` | резерв для окремого модуля збереження | 0 |
| `Engine/WorldBuilder` | композиція світу | 3 |
| `Engine/WorldGenerator` | генерація початкових даних | 2 |
| `Engine/WorldSimulator` | годинник і планувальник | 2 |
| `tests` | загальні тести | 0 |
| `tests/Integration` | перевірки інтеграції | 2 |
| `tools` | інструменти діагностики | 0 |
| `tools/WorldInspector` | офлайн HTML інспектор | 1 |

### 4.1. Бібліотеки та реальні залежності (.csproj)
| Проєкт | SDK | TargetFramework | ProjectReference (точний шлях) |
| --- | --- | --- | --- |
| `Apps/Headless/Economy.Headless.csproj` | Microsoft.NET.Sdk | net8.0 | `../../Engine/WorldBuilder/World.Builder.csproj` |
| `Engine/Contracts/World.Contracts.csproj` | Microsoft.NET.Sdk | net8.0 | немає |
| `Engine/Interactions/World.Interactions.csproj` | Microsoft.NET.Sdk | net8.0 | `../Contracts/World.Contracts.csproj`; `../Models/Resources/API/Resources.API.csproj`; `../Models/WorldObjects/API/WorldObjects.API.csproj`; `../Models/Economy/API/Economy.API.csproj`; `../Models/Knowledge/API/Knowledge.API.csproj`; `../Models/Routing/API/Routing.API.csproj` |
| `Engine/Models/Economy/API/Economy.API.csproj` | Microsoft.NET.Sdk | net8.0 | немає |
| `Engine/Models/Economy/Core/Economy.Core.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Economy.API.csproj`; `../../../Contracts/World.Contracts.csproj` |
| `Engine/Models/Knowledge/API/Knowledge.API.csproj` | Microsoft.NET.Sdk | net8.0 | `../../Economy/API/Economy.API.csproj` |
| `Engine/Models/Knowledge/Core/Knowledge.Core.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Knowledge.API.csproj`; `../../../Contracts/World.Contracts.csproj` |
| `Engine/Models/Resources/API/Resources.API.csproj` | Microsoft.NET.Sdk | net8.0 | немає |
| `Engine/Models/Resources/Benchmarks/Resources.Benchmarks.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Resources.API.csproj`; `../Core/Resources.Core.csproj`; `../Support/Resources.Support.csproj` |
| `Engine/Models/Resources/Core/Resources.Core.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Resources.API.csproj` |
| `Engine/Models/Resources/Headless/Resources.Headless.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Resources.API.csproj`; `../Core/Resources.Core.csproj`; `../Support/Resources.Support.csproj` |
| `Engine/Models/Resources/Lab/ResourceLab.NG.csproj` | Godot.NET.Sdk/4.7.2 | net8.0 | `../API/Resources.API.csproj`; `../Core/Resources.Core.csproj`; `../Support/Resources.Support.csproj` |
| `Engine/Models/Resources/Support/Resources.Support.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Resources.API.csproj` |
| `Engine/Models/Resources/Tests/Resources.Tests.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Resources.API.csproj`; `../Core/Resources.Core.csproj`; `../Support/Resources.Support.csproj` |
| `Engine/Models/Routing/API/Routing.API.csproj` | Microsoft.NET.Sdk | net8.0 | немає |
| `Engine/Models/Routing/Core/Routing.Core.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/Routing.API.csproj`; `../../../Contracts/World.Contracts.csproj` |
| `Engine/Models/WorldObjects/API/WorldObjects.API.csproj` | Microsoft.NET.Sdk | net8.0 | немає |
| `Engine/Models/WorldObjects/Core/WorldObjects.Core.csproj` | Microsoft.NET.Sdk | net8.0 | `../API/WorldObjects.API.csproj`; `../../../Contracts/World.Contracts.csproj` |
| `Engine/WorldBuilder/World.Builder.csproj` | Microsoft.NET.Sdk | net8.0 | `../WorldGenerator/World.Generator.csproj`; `../WorldSimulator/World.Simulator.csproj`; `../Interactions/World.Interactions.csproj`; `../Models/Resources/Core/Resources.Core.csproj`; `../Models/WorldObjects/Core/WorldObjects.Core.csproj`; `../Models/Economy/Core/Economy.Core.csproj`; `../Models/Knowledge/Core/Knowledge.Core.csproj`; `../Models/Routing/Core/Routing.Core.csproj` |
| `Engine/WorldGenerator/World.Generator.csproj` | Microsoft.NET.Sdk | net8.0 | `../Models/Resources/API/Resources.API.csproj`; `../Models/Resources/Support/Resources.Support.csproj`; `../Models/WorldObjects/API/WorldObjects.API.csproj`; `../Models/Economy/API/Economy.API.csproj`; `../Models/Routing/API/Routing.API.csproj` |
| `Engine/WorldSimulator/World.Simulator.csproj` | Microsoft.NET.Sdk | net8.0 | `../Contracts/World.Contracts.csproj` |
| `tests/Integration/Economy.Integration.csproj` | Microsoft.NET.Sdk | net8.0 | `../../Engine/WorldBuilder/World.Builder.csproj` |

### 4.2. Реєстр усіх файлів
| Файл | Призначення | Байт до додавання документа |
| --- | --- | --- |
| `.github/workflows/economy-ci.yml` | GitHub Actions CI | 872 |
| `Apps/Headless/Economy.Headless.csproj` | конфігурація складання і залежностей | 346 |
| `Apps/Headless/Program.cs` | точка входу: консоль економіки | 6343 |
| `Content/Campaigns/EconomyTest/CampaignScale.json` | конфігурація або тестові дані (див. розділ 7) | 1501 |
| `Content/Campaigns/EconomyTest/Standard.json` | конфігурація або тестові дані (див. розділ 7) | 1290 |
| `Docs/Architecture/Economy-iteration-01.md` | попередня документація або інструкція | 14931 |
| `Engine/Contracts/World.Contracts.csproj` | конфігурація складання і залежностей | 241 |
| `Engine/Contracts/WorldModule.cs` | спільний контракт та серіалізація | 1036 |
| `Engine/Interactions/EconomicInteractions.cs` | цикл міжмодульних економічних операцій | 11337 |
| `Engine/Interactions/ResourceAccess.cs` | допоміжні обмежені запасом/місткістю операції через API | 1404 |
| `Engine/Interactions/Trade.cs` | координація котирувань, повідомлень, відправлення, руху й угод | 10864 |
| `Engine/Interactions/World.Interactions.csproj` | конфігурація складання і залежностей | 680 |
| `Engine/Models/Economy/API/Economy.API.csproj` | конфігурація складання і залежностей | 241 |
| `Engine/Models/Economy/API/Economy.cs` | DTO, налаштування й інтерфейс Economy | 7120 |
| `Engine/Models/Economy/Core/Economy.Core.csproj` | конфігурація складання і залежностей | 369 |
| `Engine/Models/Economy/Core/EconomyModel.cs` | власник фінансових та торговельних даних, фасад розрахунків | 5129 |
| `Engine/Models/Economy/Core/LegacyPricing.cs` | старе ціноутворення Entity Lab, згладжування | 915 |
| `Engine/Models/Economy/Core/Production.cs` | розрахунок урожаю з насіння, обмежений рецепт | 1079 |
| `Engine/Models/Economy/Core/TradePlanner.cs` | план продажу/закупівлі за котируваннями, бюджетом, ризиком | 2629 |
| `Engine/Models/Economy/Data/Standard.json` | конфігурація або тестові дані (див. розділ 7) | 1313 |
| `Engine/Models/Knowledge/API/Knowledge.API.csproj` | конфігурація складання і залежностей | 308 |
| `Engine/Models/Knowledge/API/Knowledge.cs` | DTO повідомлень і знань, API | 581 |
| `Engine/Models/Knowledge/Core/Knowledge.Core.csproj` | конфігурація складання і залежностей | 371 |
| `Engine/Models/Knowledge/Core/KnowledgeModel.cs` | відкладена доставка і заміна застарілої інформації | 2075 |
| `Engine/Models/Resources/API/Contracts.cs` | повний контракт Resources, DTO, enum | 7665 |
| `Engine/Models/Resources/API/Resources.API.csproj` | конфігурація складання і залежностей | 215 |
| `Engine/Models/Resources/Benchmarks/Program.cs` | точка входу: ресурсні бенчмарки | 2277 |
| `Engine/Models/Resources/Benchmarks/Resources.Benchmarks.csproj` | конфігурація складання і залежностей | 453 |
| `Engine/Models/Resources/Core/Commands.cs` | команди ресурсного API | 11657 |
| `Engine/Models/Resources/Core/EffectiveProfiles.cs` | ефективні профілі та оптимізація їх обчислення | 1459 |
| `Engine/Models/Resources/Core/Formula.cs` | безпечний арифметичний вираз дифузії | 2938 |
| `Engine/Models/Resources/Core/IsolatedStock.cs` | прямі операції ізольованих матеріальних запасів | 2480 |
| `Engine/Models/Resources/Core/ResourceModel.cs` | внутрішній стан, валідатори, доступ, планування | 10938 |
| `Engine/Models/Resources/Core/Resources.Core.csproj` | конфігурація складання і залежностей | 299 |
| `Engine/Models/Resources/Core/SimulationPipeline.cs` | фізичний крок, одночасний розподіл, дифузія, впливи, баланс | 8830 |
| `Engine/Models/Resources/Core/StatePersistence.cs` | знімок, відновлення та fork Resource Core | 3470 |
| `Engine/Models/Resources/Data/Definitions/ResourceTypes.json` | конфігурація або тестові дані (див. розділ 7) | 990 |
| `Engine/Models/Resources/Data/Definitions/TerrainTypes.json` | конфігурація або тестові дані (див. розділ 7) | 791 |
| `Engine/Models/Resources/Data/Presets/Experiments/EntityLab07.json` | конфігурація або тестові дані (див. розділ 7) | 277 |
| `Engine/Models/Resources/Data/Presets/Experiments/InfluenceDemo.json` | конфігурація або тестові дані (див. розділ 7) | 304 |
| `Engine/Models/Resources/Data/Presets/Experiments/Legacy.json` | конфігурація або тестові дані (див. розділ 7) | 257 |
| `Engine/Models/Resources/Data/Presets/Experiments/NGStandard.json` | конфігурація або тестові дані (див. розділ 7) | 269 |
| `Engine/Models/Resources/Data/Presets/Landscapes/Forest.json` | конфігурація або тестові дані (див. розділ 7) | 330 |
| `Engine/Models/Resources/Data/Presets/Landscapes/Mountains.json` | конфігурація або тестові дані (див. розділ 7) | 422 |
| `Engine/Models/Resources/Data/Presets/Landscapes/Plains.json` | конфігурація або тестові дані (див. розділ 7) | 436 |
| `Engine/Models/Resources/Data/Presets/Landscapes/RiverValley.json` | конфігурація або тестові дані (див. розділ 7) | 436 |
| `Engine/Models/Resources/Data/Presets/Landscapes/Uniform.json` | конфігурація або тестові дані (див. розділ 7) | 261 |
| `Engine/Models/Resources/Data/Presets/Landscapes/Wetlands.json` | конфігурація або тестові дані (див. розділ 7) | 432 |
| `Engine/Models/Resources/Data/Presets/Objects/Empty.json` | конфігурація або тестові дані (див. розділ 7) | 115 |
| `Engine/Models/Resources/Data/Presets/Objects/InfluenceDemo.json` | конфігурація або тестові дані (див. розділ 7) | 532 |
| `Engine/Models/Resources/Data/Presets/Objects/Legacy.json` | конфігурація або тестові дані (див. розділ 7) | 2623 |
| `Engine/Models/Resources/Data/Presets/Objects/NGStandard.json` | конфігурація або тестові дані (див. розділ 7) | 2999 |
| `Engine/Models/Resources/Data/Presets/Physics/EntityLab07.json` | конфігурація або тестові дані (див. розділ 7) | 2236 |
| `Engine/Models/Resources/Data/Presets/Physics/InfluenceDemo.json` | конфігурація або тестові дані (див. розділ 7) | 1954 |
| `Engine/Models/Resources/Data/Presets/Physics/Legacy.json` | конфігурація або тестові дані (див. розділ 7) | 3268 |
| `Engine/Models/Resources/Data/Presets/Physics/NGStandard.json` | конфігурація або тестові дані (див. розділ 7) | 3298 |
| `Engine/Models/Resources/Data/Presets/Physics/PureDiffusion.json` | конфігурація або тестові дані (див. розділ 7) | 3327 |
| `Engine/Models/Resources/Data/Presets/Terrain/EntityLab07.json` | конфігурація або тестові дані (див. розділ 7) | 12232 |
| `Engine/Models/Resources/Data/Presets/Terrain/InfluenceDemo.json` | конфігурація або тестові дані (див. розділ 7) | 8644 |
| `Engine/Models/Resources/Data/Presets/Terrain/Legacy.json` | конфігурація або тестові дані (див. розділ 7) | 14211 |
| `Engine/Models/Resources/Data/Presets/Terrain/NGStandard.json` | конфігурація або тестові дані (див. розділ 7) | 18014 |
| `Engine/Models/Resources/Docs/AGENT_NEXT.md` | попередня документація або інструкція | 13695 |
| `Engine/Models/Resources/Docs/Architecture_and_Physics.md` | попередня документація або інструкція | 14182 |
| `Engine/Models/Resources/Docs/Resource_API.md` | попередня документація або інструкція | 5979 |
| `Engine/Models/Resources/Docs/UX_REVISION.md` | попередня документація або інструкція | 2758 |
| `Engine/Models/Resources/Docs/UX_REVISION_2.md` | попередня документація або інструкція | 1258 |
| `Engine/Models/Resources/Docs/UX_reference/01_start.png` | зображення UX-референсу | 93229 |
| `Engine/Models/Resources/Docs/UX_reference/02_world.png` | зображення UX-референсу | 86941 |
| `Engine/Models/Resources/Docs/UX_reference/03_editor.png` | зображення UX-референсу | 74790 |
| `Engine/Models/Resources/Docs/UX_reference/04_simulation.png` | зображення UX-референсу | 189987 |
| `Engine/Models/Resources/Docs/UX_reference/05_library.png` | зображення UX-референсу | 110716 |
| `Engine/Models/Resources/Docs/UX_reference/index.html` | UX-референс | 58947 |
| `Engine/Models/Resources/Docs/source_manifest.json` | конфігурація або тестові дані (див. розділ 7) | 722 |
| `Engine/Models/Resources/Docs/static_validation.txt` | збережений звіт статичної перевірки | 685 |
| `Engine/Models/Resources/Docs/ux_rev2_static.txt` | збережений звіт статичної перевірки | 439 |
| `Engine/Models/Resources/Docs/ux_static_validation.txt` | збережений звіт статичної перевірки | 540 |
| `Engine/Models/Resources/Headless/Program.cs` | точка входу: ресурсний headless | 2178 |
| `Engine/Models/Resources/Headless/Resources.Headless.csproj` | конфігурація складання і залежностей | 453 |
| `Engine/Models/Resources/Lab/HistoryGraph.cs` | порівняння історій ресурсів A/B | 1722 |
| `Engine/Models/Resources/Lab/Main.cs` | головний контролер Resource Lab та редакторів | 76045 |
| `Engine/Models/Resources/Lab/Main.tscn` | сцена Godot | 270 |
| `Engine/Models/Resources/Lab/MapCanvas.cs` | камера, теплова карта, вибір, перетягування | 7553 |
| `Engine/Models/Resources/Lab/ObjectPaletteButton.cs` | елемент drag-and-drop ресурсного об’єкта | 357 |
| `Engine/Models/Resources/Lab/ResourceLab.NG.csproj` | конфігурація складання і залежностей | 519 |
| `Engine/Models/Resources/Lab/project.godot` | налаштування Godot | 724 |
| `Engine/Models/Resources/README.md` | попередня документація або інструкція | 7096 |
| `Engine/Models/Resources/Run-Benchmarks.ps1` | скрипт запуску перевірок | 332 |
| `Engine/Models/Resources/Run-Tests.ps1` | скрипт запуску перевірок | 461 |
| `Engine/Models/Resources/Support/Files.cs` | серіалізація JSON, файли, пресети | 4677 |
| `Engine/Models/Resources/Support/MapGenerator.cs` | генерація ландшафту і RGB | 3448 |
| `Engine/Models/Resources/Support/Resources.Support.csproj` | конфігурація складання і залежностей | 299 |
| `Engine/Models/Resources/Tests/Fixtures/EntityLabFields.json` | конфігурація або тестові дані (див. розділ 7) | 871 |
| `Engine/Models/Resources/Tests/Fixtures/EntityLabTerrain.json` | конфігурація або тестові дані (див. розділ 7) | 12996 |
| `Engine/Models/Resources/Tests/Fixtures/LegacyTerrain.json` | конфігурація або тестові дані (див. розділ 7) | 5221 |
| `Engine/Models/Resources/Tests/Fixtures/oracle_vectors.json` | конфігурація або тестові дані (див. розділ 7) | 383751 |
| `Engine/Models/Resources/Tests/Program.cs` | точка входу: ресурсні тести | 14593 |
| `Engine/Models/Resources/Tests/Resources.Tests.csproj` | конфігурація складання і залежностей | 453 |
| `Engine/Models/Resources/Tests/generate_oracle.py` | скрипт перевірки/генерації тестових даних | 4767 |
| `Engine/Models/Resources/Tests/legacy_reference_check.py` | скрипт перевірки/генерації тестових даних | 3183 |
| `Engine/Models/Resources/Tests/verify_static.py` | скрипт перевірки/генерації тестових даних | 4284 |
| `Engine/Models/Routing/API/Routing.API.csproj` | конфігурація складання і залежностей | 241 |
| `Engine/Models/Routing/API/Routing.cs` | контракти графа, шляху та побудови | 798 |
| `Engine/Models/Routing/Core/Routing.Core.csproj` | конфігурація складання і залежностей | 369 |
| `Engine/Models/Routing/Core/RoutingModel.cs` | граф, пошук маршруту, доступність, збереження | 2403 |
| `Engine/Models/Routing/Core/TerrainGraphBuilder.cs` | будує граф із природної карти та вузлів | 1885 |
| `Engine/Models/WorldObjects/API/WorldObjects.API.csproj` | конфігурація складання і залежностей | 241 |
| `Engine/Models/WorldObjects/API/WorldObjects.cs` | DTO об’єктів, господарств, визначень, демографії та API | 2699 |
| `Engine/Models/WorldObjects/Core/Demographics.cs` | добовий розрахунок населення | 993 |
| `Engine/Models/WorldObjects/Core/LandDevelopment.cs` | кількість господарств, кандидатні ділянки, тривалість | 1116 |
| `Engine/Models/WorldObjects/Core/ObjectModel.cs` | реєстр об’єктів, полів, робіт, стану демографії | 4811 |
| `Engine/Models/WorldObjects/Core/WorldObjects.Core.csproj` | конфігурація складання і залежностей | 374 |
| `Engine/Models/WorldObjects/Data/Standard.json` | конфігурація або тестові дані (див. розділ 7) | 1383 |
| `Engine/WorldBuilder/ResourceModule.cs` | адаптер IResourceModel до IWorldModule | 641 |
| `Engine/WorldBuilder/World.Builder.csproj` | конфігурація складання і залежностей | 838 |
| `Engine/WorldBuilder/WorldBuilder.cs` | композиція, створення сховищ і впливів, прогрів, відновлення | 8413 |
| `Engine/WorldGenerator/World.Generator.csproj` | конфігурація складання і залежностей | 622 |
| `Engine/WorldGenerator/WorldGenerator.cs` | генерація карти, шаблони об’єктів, виклик побудови графа | 5271 |
| `Engine/WorldSimulator/World.Simulator.csproj` | конфігурація складання і залежностей | 307 |
| `Engine/WorldSimulator/WorldSimulator.cs` | топологічне впорядкування, розклад, збереження/відкат | 2397 |
| `tests/Integration/Economy.Integration.csproj` | конфігурація складання і залежностей | 346 |
| `tests/Integration/Program.cs` | точка входу: інтеграційні тести | 7546 |
| `tools/WorldInspector/index.html` | офлайн інспектор результатів | 10466 |
| `Docs/Architecture/TECHNICAL_SPECIFICATION.md` | цей довідник | — |

## 5. Довідник предметних типів та параметрів

Нижче поля, що визначають зовнішні контракти й серіалізований стан. Повні сигнатури C# з точними типами і значеннями за замовчуванням наведені в розділі 8. Списки допустимих ID беруться з каталогів, а не зі списку прикладів.

### Site / Field / Development
| Поле / група | Значення |
| --- | --- |
| `Site.Id, Name, DefinitionId` | ID екземпляра, назва, необов’язкове визначення; за null береться назва Kind у нижньому регістрі |
| `Kind` | SiteKind: City, Village, Estate; залишкове обмеження генератора |
| `Cell, X, Y` | опорна комірка; безперервні координати у метрах |
| `Population, CaravanSlots` | цілі ≥0; кількість людей і одночасних рейсів |
| `OwnerId` | ID феодала або null |
| `StorageCapacity` | позитивна місткість на кожний торговельний ресурс |
| `Field.Cell, VillageId` | комірка-господарство та ID поселення |
| `CreatedHour, NextHarvestHour` | час завершення освоєння та наступного врожаю |
| `SownSeed` | фактично витрачене на поточний цикл насіння; ≥0, не другий склад |
| `Development.StartedHour, DueHour, FoodCost` | початок, завершення та витрачений ресурс освоєння |

### Demography / LandPolicy / SiteDefinition
| Поле / група | Значення |
| --- | --- |
| `Need, Fed` | накопичена добова потреба та фактичне харчування |
| `HungerDays, FedDays` | накопичений дефіцит і дні достатнього забезпечення |
| `BirthCarry, DeathCarry` | дробові залишки, що переносяться між днями |
| `Births, Deaths` | сумарні лічильники; PopulationChange містить приріст за один огляд і Deficit 0..1 |
| `HungerGraceDays, HungerDeathPerDay` | поріг голоду та частка смертності при повному дефіциті |
| `GrowthAfterFedDays, GrowthPerYear` | затримка приросту і річна частка |
| `HouseholdPeople, RadiusCells` | середня чисельність господарства, радіус освоєння |
| `FoodCost, HoursPerCell, ReserveDays` | вартість освоєння, час/комірку відстані, резерв продовольства в днях |
| `SourceTerrain, FieldTerrain` | ID початкового і цільового типу |
| `LandCandidate.VillageId, Cell, Distance` | претендент, ділянка і евклідова відстань у комірках |
| `DevelopsLand, GeneratesInfluence, ReceivesRent` | прапорці можливостей визначення |
| `PreferredExports, Purchases` | список ID пріоритетних експортів / дозволених закупівель |
| `ConsumptionPerPersonDay, FixedDemandPerDay, DemandPerDependentFamilyDay` | словники ресурс→невід’ємна норма: на людину/доба, на об’єкт/доба, на залежне господарство/доба |
| `ProductionRecipe.Id, InputsPerPersonDay, OutputsPerPersonDay, ScaleByNutrition` | ID рецепту; матеріальні входи/виходи за нормою на людину/доба; залежність від харчування |

### Market / Caravan / фінанси
| Поле / група | Значення |
| --- | --- |
| `Wallet.Id, Coins` | ID гаманця, сума decimal |
| `Market.SiteId, ResourceId` | ключ котирування |
| `Ask, Bid` | ціна продажу ринком / закупівлі ринком, монет/од. |
| `DailyDemand, Reserve` | добова потреба >0; резерв ≥0 |
| `SoldSinceReview, Volume, LastVolume` | накопичені продажі/обсяг і обсяг попереднього огляду |
| `MarketQuote.Offer, Want, Budget, Stock` | доступний продаж, потреба закупівлі, бюджет, запас на момент спостереження |
| `MarketReport.ObservedHour` | час спостереження (не час доставки) |
| `TradeLine.Sell, Quantity, Limit` | напрям відносно каравану, кількість, мінімальна ціна продажу/максимальна закупівлі |
| `Caravan.Id, HomeId, Itinerary` | ID, домашній вузол, список торговельних пунктів |
| `Phase` | Outbound або Returning |
| `Node, ActiveEdge, LegTo` | останній вузол, поточне ребро або null, кінець сегмента або null |
| `LegStarted, DueHour, LegIndex` | час початку/кінця сегмента і номер сегмента |
| `Lines, Visited` | торговельний план та необов’язковий звіт відвіданого ринку |
| `EconomicEvent.Sequence, Hour, Kind, Subject, Detail, Quantity, Coins` | порядковий номер, час, тип, суб’єкт, пояснення, кількість і сума операції |
| `TradePlanInput.Destination, Hours, Fee, Risk, Cash` | контрагент, час/вартість/ризик в один бік, наявні гроші |
| `Own, Remote, ExpectedInbound, FoodDailyDemand` | власні й відомі чужі котирування, очікувані поставки, добова потреба їжі |
| `TradePlan.Cash, Fee, Score` | гроші на рейс, плата за рейс, оцінка вигоди/годину |
| `HarvestResult.Sown, Gross, SeedReserve, Rent` | засів, валовий урожай, наступний резерв, потенційна рента |
| `ProductionAmount.ResourceId, Amount; ProductionPlan.Inputs, Outputs` | заплановані матеріальні потоки |
| `RentWeight.EstateId, Influence` | одержувач і вплив; NormalizeRent повертає нормовані частки |

### Routing / Knowledge
| Поле / група | Значення |
| --- | --- |
| `RouteEdge.Id, A, B, Cells` | ребро графа, кінцеві вузли, шлях індексів комірок |
| `DistanceCells, Hours, Fee, Risk, Open` | довжина, час ≥1 год, плата ≥0, ризик 0..1, доступність |
| `RoutePlan.Edges, Hours, Fee, Risk, DistanceCells` | послідовність ребер та агреговані характеристики; ризик 1−добуток(1−risk) |
| `RoutingNode.Id, Cell` | вузол та комірка |
| `GraphSettings.Width, Height, CellMeters, Neighbors` | геометрія та кількість сусідів |
| `MetersPerHour, FeePerCell, RiskPerCell, MovementCost` | швидкість, плата, ризик/комірку, множники місцевості |
| `MarketMessage.RecipientId, Report, DeliveryHour, Sequence` | одержувач, звіт, майбутній час доставки, номер повідомлення |
| `KnownMarket.ObserverId, Report, ReceivedHour` | спостерігач, останній звіт, час отримання |
| `KnowledgeState.Pending, Known, Sequence` | черга, словник знань у вигляді масиву, лічильник |

### Resources / профіль
| Поле / група | Значення |
| --- | --- |
| `TerrainType.Id, Name, Color` | ID, назва, колір #RRGGBB; кольори місцевості унікальні |
| `ResourceType.Id, Name, Unit, Color` | ID, назва, одиниця, #RRGGBB |
| `Capacity` | ємність для насичення і дифузії, не абсолютна стеля поля; >0 |
| `Permeability` | проникність ≥0; 0 блокує дифузію |
| `Generation` | природна генерація од./год ≥0 |
| `Flat` | абсолютне поглинання од./год ≥0 |
| `Decay` | коефіцієнт пропорційних втрат 1/год ≥0; втрата stock×(1−exp(−Decay×dt)) |
| `East, West, North, South` | напрямні множники ≥0 |
| `Minimum` | недоторканний для дифузії мінімум, не заборона локального споживання |
| `Initial` | початковий запас ≥0 |
| `Physics: Diffusion, Generate, Retention, Absorption, Spoilage, Directional, Diagonals, PreventCornerCut, Consumption, Production, Storage, Transfers` | булеві перемикачі відповідних етапів фізики |
| `Model, GenerationModel` | DiffusionModel A/B/C/Blend/Custom; GenerationModel Constant/Saturating |
| `Mobility, Alpha, Beta, Formula` | коефіцієнт ≥0, степінь 1e−9..100, змішування 0..1, арифметичний вираз для Custom |
| `LayerDefinition.ResourceId, Physics, TerrainProfiles` | шар, фізика, профіль на кожний тип місцевості |
| `WorldDefinition.Width, Height, CellMeters, StartHour, StepHours` | геометрія, початок і крок; масиви мають Width×Height елементів |
| `TerrainIds, Terrains, Resources, Layers, InitialStocks` | карта, каталоги, шари, необов’язкові задані початкові масиви |
| `CellResource / CellOverride` | комірка+ресурс; для override також Property та Value |
| `Modifier.Id, ResourceId, Cells, Property, Operation, Value, StartHour, EndHour, Priority` | модифікатор властивості; null Cells — вся карта, null EndHour — без завершення; порядок Priority, потім ID |
| `Quantity.ResourceId, Amount` | матеріальний ресурс та кількість/швидкість залежно від контексту |
| `StoragePort.Capacity, IntakePerHour, ReleasePerHour` | місткість і автоматичні потоки, не грошові рахунки |
| `ObjectDefinition.Id, Name, Inputs, Outputs, Storage` | ресурсний об’єкт: входи/виходи за годину та порти |
| `ObjectState.Id, TypeId, Cell, Enabled, Efficiency` | екземпляр, посилання на визначення, місце, активність, множник |
| `StoredStock.ObjectId, ResourceId, Amount` | ізольована кількість |
| `TransferRule.Id, From, To, ResourceId, RatePerHour, Enabled` | явний потік між комірками |
| `EdgeOverride.From, To, ResourceId, Multiplier` | напрямне ребро і множник проникності |
| `InfluenceGroup.Id, Capacity, ResourceIds` | конкурентна група, спільна ємність, шари |
| `ResourceBalance.Initial, ExternalIn, ExternalOut, Generated, Consumed, Lost, Displaced` | накопичені категорії матеріального балансу |
| `ResourceEvent.Sequence, Hour, Kind, ResourceId, Cell, Amount, Reason` | подія, номер, час, вид, шар, комірка або null, кількість, причина |
| `FlowSample.From, To, Amount` | діагностичний потік |
| `CellState.Stock, Base, Effective, Physics, CurrentGenerationRate` | запас, вихідний і ефективний профілі, фізика, поточна генерація |
| `LayerSummary.Stock, IsolatedStock, Balance, Residual` | сума поля, склад, категорії та залишок помилки балансу |
| `Snapshot` | Definition, Hour, NextStepHour, Stocks, Balances, Overrides, Modifiers, ObjectTypes, Objects, Edges, InfluenceGroups, Events, Sequence, EventThresholds, Storage, Transfers, DisabledGeneration: повний знімок ресурсного стану |

### Generation / Persistence / Support
| Поле / група | Значення |
| --- | --- |
| `SiteTemplate.Count, MinPopulation, MaxPopulation` | кількість об’єктів і межі населення |
| `MinMoney, MaxMoney` | межі стартових монет |
| `InitialFoodDays, InitialWood, InitialGoods` | стартові дні їжі та кількості деревини/виробів |
| `StorageCapacity, MinCaravans, MaxCaravans` | місткість на ресурс і межі числа рейсів |
| `SiteInitial.Site, Money, Food, Wood, Goods, InitialStocks` | початковий екземпляр, гроші, старі фіксовані запаси та необов’язковий словник запасів |
| `GeneratedWorld.Settings, NaturalWorld, Sites, Routes` | початковий опис, не стан запущеного світу |
| `ModuleSave.Id, Version, State; WorldSave.Schema, Hour, Modules` | збереження модуля, схема і спільний момент |
| `SimulationSave.Schema, Generation, World` | схема 2, параметри генерації та модульне збереження |
| `TerrainPreset.Id, Name, Description, TerrainIds, ResourceIds, Profiles` | каталоги і матриця властивостей resource→terrain→profile |
| `PhysicsPreset.Layers, InfluenceGroups` | фізика по ресурсу, конкурентні групи |
| `ObjectPreset.Types` | визначення ресурсних об’єктів |
| `ExperimentPreset.*PresetId, Width, Height, CellMeters, StepHours, Seed, FillTerrainId` | посилання на пресети, геометрія, крок, seed і тип заливки |
| `GenerationRule.TerrainId, Weight, Clustering` | ID, невід’ємна вага і масштаб кластерів |
| `LandscapePreset.RegionSize, Rules, River` | розмір області, правила, генерація річки |
| `HistoryPoint.Hour, ResourceId, Field, Storage, Generated, Consumed, Lost, Displaced, Residual` | точка історії матеріального балансу |
| `SaveFile.SchemaVersion, Id, Name, ParentId, ForkHour, State, History` | збереження Resource Lab, схема 1, гілка експерименту і необов’язкова історія |

### Математичні контракти

- Ціна: `basePrice × resourceMultiplier × ((targetDays+buffer)/(stock/dailyDemand+buffer))^alpha`; clamp MinPrice..MaxPrice; Ask/Bid множники; потім згладжування. Ціна не є гарантією угоди. Залишкова константа 1e-9 у LegacyPricing захищає знаменник.
- Наявні маршрути двонапрямні. RoutingModel мінімізує `Hours + riskWeightHours×Risk`, а не грошову плату. Перекриті ребра не беруться в пошук.
- Ресурсна дифузія: насичення stock/capacity; гармонічна середня проникностей та ємностей; локальні обмеження стабільності й наявного запасу. A використовує 100, B гармонічну ємність, C ємність донора, Blend степеневе змішування. Формула Custom має змінні k (ефективна проникність), ci/cj (ємності), ri/rj (запаси), si/sj (насичення), ds (модуль різниці), h (гармонічна ємність), alpha, beta, dt (години). Допустимі + − * / ^, дужки, pow/min/max/abs/sqrt/exp/log; максимум 2048 символів, глибина 64. Результат повинен бути скінченним і невід’ємним. Не виконуються довільні скрипти.
- Баланс ресурсів: Initial + ExternalIn − ExternalOut + Generated − Consumed − Lost − Displaced − FieldStock − IsolatedStock = Residual. Передача між складами не змінює зовнішні надходження/вилучення. Грошова маса: сума всіх гаманців включно з караванами дорівнює InitialMoney.

## 6. Конфігураційні параметри, типи та обмеження

### 6.1. EconomySettings — `Engine/Models/Economy/Data/Standard.json`
| Властивість | C# тип | C# default | JSON Standard | Призначення | Допустимі значення |
| --- | --- | --- | --- | --- | --- |
| `DevelopmentSourceTerrain` | `string` | `"meadow"` | `"meadow"` | початковий тип комірки | непорожній, відмінний від DevelopmentTargetTerrain |
| `DevelopmentTargetTerrain` | `string` | `"field"` | `"field"` | цільовий тип поля | непорожній, відмінний від джерела |
| `FoodResource` | `string` | `"food"` | `"food"` | ресурс харчування | ID у TradeResources |
| `HarvestResource` | `string` | `"food"` | `"food"` | ресурс урожаю | ID у TradeResources, дорівнює SeedResource |
| `SeedResource` | `string` | `"food"` | `"food"` | ресурс насіння | ID у TradeResources, дорівнює HarvestResource |
| `ObjectCatalog` | `string` | `"Standard.json"` | `"Standard.json"` | файл каталогу типів | ім’я файлу; SafeName після видалення розширення |
| `PriceBufferDays` | `double` | `.1` | `0.1` | буфер формули ціни, діб | >0 |
| `ObservedSalesDemandWeight` | `double` | `.25` | `0.25` | вага минулих продажів у попиті | ≥0 |
| `MinimumDailyDemand` | `double` | `.001` | `0.001` | мінімальна добова потреба, од./добу | >0 |
| `ResourceBasePriceMultipliers` | `Dictionary<string,double>` | `new(){{"goods",5}}` | `{"goods":5}` | базова ціна за ресурсом | Dictionary<string,double>, значення >0 |
| `HouseholdPeople` | `int` | `4` | `4` | людей на господарство | ціле >0 |
| `VillageRadiusCells` | `int` | `10` | `10` | радіус освоєння, комірки | ціле >0 |
| `DevelopmentFoodCost` | `double` | `1` | `1` | ціна освоєння, од. їжі | ≥0 |
| `DevelopmentHoursPerCell` | `double` | `12` | `12` | години на одиницю відстані | >0 |
| `DevelopmentReserveDays` | `double` | `0` | `0` | резерв перед освоєнням/засіванням, діб | ≥0 |
| `HarvestHours` | `double` | `168` | `168` | період урожаю, год | ≥1 |
| `HarvestPerField` | `double` | `56` | `56` | потенційний урожай поля, од. | >0 |
| `RentFraction` | `double` | `.25` | `0.25` | частка потенційної ренти | ≥0; сума з SeedFraction ≤1 |
| `SeedFraction` | `double` | `.25` | `0.25` | частка посівного фонду | >0; сума з RentFraction ≤1 |
| `FoodPerPersonDay` | `double` | `1` | `1` | потреба їжі/особу/добу | >0 |
| `HouseholdReserveDays` | `double` | `7` | `7` | залишок їжі на полі, діб потреби | ≥0 |
| `BasePrice` | `double` | `1` | `1` | базова ціна монет/од. | >0 |
| `PriceTargetDays` | `double` | `12` | `12` | цільова забезпеченість, діб | >0 |
| `ReserveMarketDays` | `double` | `2` | `2` | ринковий резерв, діб | ≥0 |
| `PriceAlpha` | `double` | `.65` | `0.65` | чутливість до дефіциту | >0 |
| `PriceSmoothing` | `double` | `.35` | `0.35` | частка нової ціни | (0,1] |
| `MinPrice` | `double` | `.05` | `0.05` | нижня межа розрахункової ціни | >0 |
| `MaxPrice` | `double` | `12` | `12` | верхня межа розрахункової ціни | ≥MinPrice |
| `AskMultiplier` | `double` | `1.08` | `1.08` | множник ціни продажу | >0; ≥BidMultiplier |
| `BidMultiplier` | `double` | `.92` | `0.92` | множник ціни закупівлі | >0; ≤AskMultiplier |
| `MarketReviewHours` | `int` | `24` | `24` | період переоцінки ринку, год | ціле >0 |
| `MarketReportHours` | `int` | `24` | `24` | період обміну звітами, год | ціле >0 |
| `InfoHoursPerCell` | `double` | `.6` | `0.6` | затримка інформації, год/комірку маршруту | >0 |
| `CaravanCapacity` | `double` | `360` | `360` | сумарна вантажопідйомність рейсу, од. | >0 |
| `RouteRiskWeightHours` | `double` | `48` | `48` | вага ризику в пошуку маршруту, год | ≥0 |
| `CargoLossFraction` | `double` | `.35` | `0.35` | частка вантажу, що втрачається при інциденті | [0,1] |
| `TradeReviewHours` | `int` | `6` | `6` | період торговельних рішень, год | ціле >0 |
| `RouteRetryHours` | `int` | `6` | `6` | затримка повторного пошуку, год | ціле >0 |
| `HungerGraceDays` | `double` | `7` | `7` | накопичений поріг дефіциту, діб | ≥0 |
| `HungerDeathPerDay` | `double` | `.02` | `0.02` | частка додаткової смертності/добу | [0,1] |
| `GrowthAfterFedDays` | `double` | `30` | `30` | поріг ситих діб для приросту | ≥0 |
| `GrowthPerYear` | `double` | `.01` | `0.01` | річна частка приросту | ≥0; верхню межу код не перевіряє |
| `MinimumTradeQuantity` | `double` | `.01` | `0.01` | мінімальна кількість для угоди | >0 |
| `EventLimit` | `int` | `20000` | `20000` | цільовий ліміт журналу Economy; очищення після +1000 | ціле ≥100 |
| `TradeResources` | `string[]` | `["food","wood","goods"]` | `["food","wood","goods"]` | торговельні шари | непорожній string[], унікальні непорожні ID, містить Food/Harvest/Seed/RentResource |
| `RentResource` | `string` | `"food"` | `"food"` | ресурс ренти | ID у TradeResources |

### 6.2. GenerationSettings — `Content/Campaigns/EconomyTest/Standard.json`
| Властивість | C# тип | C# default | JSON Standard | Призначення | Допустимі значення |
| --- | --- | --- | --- | --- | --- |
| `Width` | `int` | `48` | `48` | ширина карти, комірки | ціле ≥1 |
| `Height` | `int` | `48` | `48` | висота карти, комірки | ціле ≥1 |
| `CellMeters` | `double` | `250` | `250` | розмір комірки, м | >0 |
| `Seed` | `int` | `421` | `421` | зерно генератора | int |
| `Landscape` | `string` | `"Plains"` | `"Plains"` | пресет природної карти | існуючий ID |
| `TerrainPreset` | `string` | `"NGStandard"` | `"NGStandard"` | пресет місцевості | існуючий ID |
| `PhysicsPreset` | `string` | `"NGStandard"` | `"NGStandard"` | пресет фізики | існуючий ID |
| `Cities` | `SiteTemplate` | `new(2,120,170,2000,3500,5,200,60,3000,2,3)` | `{"count":2,"minPopulation":120,"maxPopulation":170,"minMoney":2000,"maxMoney":3500,"initialFoodDays":5,"initialWood":200,"initialGoods":60,"storageCapacity":3000,"minCaravans":2,"maxCaravans":3}` | шаблон міст | SiteTemplate |
| `Villages` | `SiteTemplate` | `new(6,80,120,100,200,14,50,10,8000,0,0)` | `{"count":6,"minPopulation":80,"maxPopulation":120,"minMoney":100,"maxMoney":200,"initialFoodDays":14,"initialWood":50,"initialGoods":10,"storageCapacity":8000,"minCaravans":0,"maxCaravans":0}` | шаблон сіл | SiteTemplate |
| `Estates` | `SiteTemplate` | `new(3,12,20,800,1200,12,100,20,16000,1,1)` | `{"count":3,"minPopulation":12,"maxPopulation":20,"minMoney":800,"maxMoney":1200,"initialFoodDays":12,"initialWood":100,"initialGoods":20,"storageCapacity":16000,"minCaravans":1,"maxCaravans":1}` | шаблон маєтків | SiteTemplate |
| `MinimumSiteDistanceCells` | `int` | `4` | `4` | мінімальна відстань між центрами | ціле ≥1 |
| `RouteNeighbors` | `int` | `4` | `4` | число сусідів для побудови графа | ціле ≥1 |
| `CaravanMetersPerHour` | `double` | `300` | `300` | базова швидкість каравану, м/год | >0 |
| `RouteFeePerCell` | `double` | `.08` | `0.08` | грошова плата на комірку | ≥0 |
| `RouteRiskPerCell` | `double` | `.0015` | `0.0015` | ризик на комірку | ≥0; кінцевий ризик обмежений алгоритмом |
| `InfluenceWarmupIterations` | `int` | `100` | `100` | кількість кроків прогріву | ціле ≥0 |
| `InfluenceSourcePerHour` | `double` | `80` | `80` | потужність джерела впливу/год | >0 |
| `InfluenceCapacity` | `double` | `100` | `100` | спільна ємність впливів | >0 |
| `InfluenceTerrainPreset` | `string` | `"InfluenceDemo"` | `"InfluenceDemo"` | пресет впливів для місцевості/фізики | існуючий ID |
| `MovementCost` | `Dictionary<string,double>` | `new(){{"meadow",1},{"forest",2},{"mountain",4},{"swamp",5},{"pasture",1},{"settlement",1},{"field",1},{"road",.5},{"bridge",.5}}` | `{"meadow":1,"forest":2,"mountain":4,"swamp":5,"pasture":1,"settlement":1,"field":1,"road":0.5,"bridge":0.5}` | вартість проходження за типом | словник, значення >0; відсутній тип непрохідний у графі |
| `EconomyPreset` | `string` | `"Standard.json"` | `"Standard.json"` | файл економічного пресету | існуючий JSON, SafeName |

Усі числові поля списків positive/nonnegative у EconomySettings.Validate перевіряються на скінченність. Для GenerationSettings явні перевірки скінченності стосуються глобальних double і MovementCost, не всіх полів SiteTemplate. Не припускати суворішу валідацію, ніж у коді. SiteTemplate: Count≥0; MinPopulation≥0, MaxPopulation≥MinPopulation; MinMoney≥0, MaxMoney≥MinMoney; MinCaravans≥0, MaxCaravans≥MinCaravans; StorageCapacity>0; InitialFoodDays/InitialWood/InitialGoods≥0. У стандартному каталозі WorldObjects перевіряються ID ресурсів, невід’ємні скінченні норми; типи об’єктів ще не повністю конфігуровані, оскільки генератор лишається на SiteKind.

### 6.3. Ресурсні обмеження

В `ResourceModel.cs`: Nonneg 0..1e12 включно, скінченне; Positive 1e−9..1e12. Width/Height додатні, добуток checked та відповідає розміру масиву; початковий час невід’ємний; крок і розмір комірки Positive. Каталоги непорожні, унікальні ID, коректні кольори; один профіль на кожну пару ресурс/місцевість. Alpha≤100, Beta 0..1, Formula перевіряється парсером. StoragePort і конкретні операції мають додаткові перевірки у Commands.cs. Прямі операції IsolatedStock перевіряють матеріальний ресурс, не шар конкурентного впливу, обсяг, залишок, місткість і клітинку; не запускають проміжну дифузію. Додавання шести методів ізольованих запасів ще не пройшло окремого аудиту необхідності; документ описує наявний API, не затверджує його розширення.

## 7. Каталог JSON-даних

Наведені усі JSON-файли, структура ключів та фактичні типи. Масивні тестові вектори не дублюються цілком; для них вказано кількість і структуру. Для редагування використовувати оригінальний JSON, а не копію прикладу в документації. Ключі у JSON зазвичай camelCase; типи C# та правила перевірок наведені вище й у розділі 8.

### `Content/Campaigns/EconomyTest/CampaignScale.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.width` | integer | `400` |
| `$.height` | integer | `400` |
| `$.cellMeters` | integer | `250` |
| `$.seed` | integer | `421` |
| `$.landscape` | string | `"Plains"` |
| `$.terrainPreset` | string | `"NGStandard"` |
| `$.physicsPreset` | string | `"NGStandard"` |
| `$.cities` | object | — |
| `$.cities.count` | integer | `12` |
| `$.cities.minPopulation` | integer | `120` |
| `$.cities.maxPopulation` | integer | `170` |
| `$.cities.minMoney` | integer | `2000` |
| `$.cities.maxMoney` | integer | `3500` |
| `$.cities.initialFoodDays` | integer | `5` |
| `$.cities.initialWood` | integer | `200` |
| `$.cities.initialGoods` | integer | `60` |
| `$.cities.storageCapacity` | integer | `3000` |
| `$.cities.minCaravans` | integer | `2` |
| `$.cities.maxCaravans` | integer | `3` |
| `$.villages` | object | — |
| `$.villages.count` | integer | `60` |
| `$.villages.minPopulation` | integer | `80` |
| `$.villages.maxPopulation` | integer | `120` |
| `$.villages.minMoney` | integer | `100` |
| `$.villages.maxMoney` | integer | `200` |
| `$.villages.initialFoodDays` | integer | `14` |
| `$.villages.initialWood` | integer | `50` |
| `$.villages.initialGoods` | integer | `10` |
| `$.villages.storageCapacity` | integer | `8000` |
| `$.villages.minCaravans` | integer | `0` |
| `$.villages.maxCaravans` | integer | `0` |
| `$.estates` | object | — |
| `$.estates.count` | integer | `15` |
| `$.estates.minPopulation` | integer | `12` |
| `$.estates.maxPopulation` | integer | `20` |
| `$.estates.minMoney` | integer | `800` |
| `$.estates.maxMoney` | integer | `1200` |
| `$.estates.initialFoodDays` | integer | `12` |
| `$.estates.initialWood` | integer | `100` |
| `$.estates.initialGoods` | integer | `20` |
| `$.estates.storageCapacity` | integer | `16000` |
| `$.estates.minCaravans` | integer | `1` |
| `$.estates.maxCaravans` | integer | `1` |
| `$.minimumSiteDistanceCells` | integer | `8` |
| `$.routeNeighbors` | integer | `4` |
| `$.caravanMetersPerHour` | integer | `300` |
| `$.routeFeePerCell` | number | `0.08` |
| `$.routeRiskPerCell` | number | `0.0015` |
| `$.influenceWarmupIterations` | integer | `100` |
| `$.influenceSourcePerHour` | integer | `80` |
| `$.influenceCapacity` | integer | `100` |
| `$.influenceTerrainPreset` | string | `"InfluenceDemo"` |
| `$.movementCost` | object | — |
| `$.movementCost.meadow` | integer | `1` |
| `$.movementCost.forest` | integer | `2` |
| `$.movementCost.mountain` | integer | `4` |
| `$.movementCost.swamp` | integer | `5` |
| `$.movementCost.pasture` | integer | `1` |
| `$.movementCost.settlement` | integer | `1` |
| `$.movementCost.field` | integer | `1` |
| `$.movementCost.road` | number | `0.5` |
| `$.movementCost.bridge` | number | `0.5` |
| `$.economyPreset` | string | `"Standard.json"` |

### `Content/Campaigns/EconomyTest/Standard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.width` | integer | `48` |
| `$.height` | integer | `48` |
| `$.cellMeters` | integer | `250` |
| `$.seed` | integer | `421` |
| `$.landscape` | string | `"Plains"` |
| `$.terrainPreset` | string | `"NGStandard"` |
| `$.physicsPreset` | string | `"NGStandard"` |
| `$.cities` | object | — |
| `$.cities.count` | integer | `2` |
| `$.cities.minPopulation` | integer | `120` |
| `$.cities.maxPopulation` | integer | `170` |
| `$.cities.minMoney` | integer | `2000` |
| `$.cities.maxMoney` | integer | `3500` |
| `$.cities.initialFoodDays` | integer | `5` |
| `$.cities.initialWood` | integer | `200` |
| `$.cities.initialGoods` | integer | `60` |
| `$.cities.storageCapacity` | integer | `3000` |
| `$.cities.minCaravans` | integer | `2` |
| `$.cities.maxCaravans` | integer | `3` |
| `$.villages` | object | — |
| `$.villages.count` | integer | `6` |
| `$.villages.minPopulation` | integer | `80` |
| `$.villages.maxPopulation` | integer | `120` |
| `$.villages.minMoney` | integer | `100` |
| `$.villages.maxMoney` | integer | `200` |
| `$.villages.initialFoodDays` | integer | `14` |
| `$.villages.initialWood` | integer | `50` |
| `$.villages.initialGoods` | integer | `10` |
| `$.villages.storageCapacity` | integer | `8000` |
| `$.villages.minCaravans` | integer | `0` |
| `$.villages.maxCaravans` | integer | `0` |
| `$.estates` | object | — |
| `$.estates.count` | integer | `3` |
| `$.estates.minPopulation` | integer | `12` |
| `$.estates.maxPopulation` | integer | `20` |
| `$.estates.minMoney` | integer | `800` |
| `$.estates.maxMoney` | integer | `1200` |
| `$.estates.initialFoodDays` | integer | `12` |
| `$.estates.initialWood` | integer | `100` |
| `$.estates.initialGoods` | integer | `20` |
| `$.estates.storageCapacity` | integer | `16000` |
| `$.estates.minCaravans` | integer | `1` |
| `$.estates.maxCaravans` | integer | `1` |
| `$.minimumSiteDistanceCells` | integer | `4` |
| `$.routeNeighbors` | integer | `4` |
| `$.caravanMetersPerHour` | integer | `300` |
| `$.routeFeePerCell` | number | `0.08` |
| `$.routeRiskPerCell` | number | `0.0015` |
| `$.influenceWarmupIterations` | integer | `100` |
| `$.influenceSourcePerHour` | integer | `80` |
| `$.influenceCapacity` | integer | `100` |
| `$.influenceTerrainPreset` | string | `"InfluenceDemo"` |
| `$.movementCost` | object | — |
| `$.movementCost.meadow` | integer | `1` |
| `$.movementCost.forest` | integer | `2` |
| `$.movementCost.mountain` | integer | `4` |
| `$.movementCost.swamp` | integer | `5` |
| `$.movementCost.pasture` | integer | `1` |
| `$.movementCost.settlement` | integer | `1` |
| `$.movementCost.field` | integer | `1` |
| `$.movementCost.road` | number | `0.5` |
| `$.movementCost.bridge` | number | `0.5` |
| `$.economyPreset` | string | `"Standard.json"` |

### `Engine/Models/Economy/Data/Standard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.householdPeople` | integer | `4` |
| `$.villageRadiusCells` | integer | `10` |
| `$.developmentFoodCost` | integer | `1` |
| `$.developmentHoursPerCell` | integer | `12` |
| `$.developmentReserveDays` | integer | `0` |
| `$.harvestHours` | integer | `168` |
| `$.harvestPerField` | integer | `56` |
| `$.rentFraction` | number | `0.25` |
| `$.seedFraction` | number | `0.25` |
| `$.rentResource` | string | `"food"` |
| `$.foodPerPersonDay` | integer | `1` |
| `$.householdReserveDays` | integer | `7` |
| `$.basePrice` | integer | `1` |
| `$.priceTargetDays` | integer | `12` |
| `$.reserveMarketDays` | integer | `2` |
| `$.priceAlpha` | number | `0.65` |
| `$.priceSmoothing` | number | `0.35` |
| `$.minPrice` | number | `0.05` |
| `$.maxPrice` | integer | `12` |
| `$.askMultiplier` | number | `1.08` |
| `$.bidMultiplier` | number | `0.92` |
| `$.marketReviewHours` | integer | `24` |
| `$.marketReportHours` | integer | `24` |
| `$.infoHoursPerCell` | number | `0.6` |
| `$.caravanCapacity` | integer | `360` |
| `$.routeRiskWeightHours` | integer | `48` |
| `$.cargoLossFraction` | number | `0.35` |
| `$.tradeReviewHours` | integer | `6` |
| `$.routeRetryHours` | integer | `6` |
| `$.hungerGraceDays` | integer | `7` |
| `$.hungerDeathPerDay` | number | `0.02` |
| `$.growthAfterFedDays` | integer | `30` |
| `$.growthPerYear` | number | `0.01` |
| `$.minimumTradeQuantity` | number | `0.01` |
| `$.eventLimit` | integer | `20000` |
| `$.tradeResources` | array | `len=3` |
| `$.tradeResources[]` | string | `"food"`, `"wood"`, `"goods"` |
| `$.developmentSourceTerrain` | string | `"meadow"` |
| `$.developmentTargetTerrain` | string | `"field"` |
| `$.foodResource` | string | `"food"` |
| `$.harvestResource` | string | `"food"` |
| `$.seedResource` | string | `"food"` |
| `$.objectCatalog` | string | `"Standard.json"` |
| `$.priceBufferDays` | number | `0.1` |
| `$.observedSalesDemandWeight` | number | `0.25` |
| `$.minimumDailyDemand` | number | `0.001` |
| `$.resourceBasePriceMultipliers` | object | — |
| `$.resourceBasePriceMultipliers.goods` | integer | `5` |

### `Engine/Models/Resources/Data/Definitions/ResourceTypes.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | array | `len=9` |
| `$[]` | object | — |
| `$[].id` | string | `"food"`, `"wood"`, `"iron"` |
| `$[].name` | string | `"Їжа / зерно"`, `"Деревина"`, `"Залізо"` |
| `$[].unit` | string | `"од."`, `"од. впливу"` |
| `$[].color` | string | `"#e5bb65"`, `"#9ec081"`, `"#B4BEC8"` |

### `Engine/Models/Resources/Data/Definitions/TerrainTypes.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | array | `len=10` |
| `$[]` | object | — |
| `$[].id` | string | `"field"`, `"road"`, `"forest"` |
| `$[].name` | string | `"Поле"`, `"Дорога"`, `"Ліс"` |
| `$[].color` | string | `"#647F65"`, `"#B09A72"`, `"#365C49"` |

### `Engine/Models/Resources/Data/Presets/Experiments/EntityLab07.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"EntityLab07"` |
| `$.name` | string | `"Entity Lab 07 parameters"` |
| `$.terrainPresetId` | string | `"EntityLab07"` |
| `$.physicsPresetId` | string | `"EntityLab07"` |
| `$.objectPresetId` | string | `"Empty"` |
| `$.width` | integer | `40` |
| `$.height` | integer | `30` |
| `$.cellMeters` | integer | `250` |
| `$.stepHours` | integer | `1` |
| `$.seed` | integer | `1` |
| `$.fillTerrainId` | string | `"meadow"` |

### `Engine/Models/Resources/Data/Presets/Experiments/InfluenceDemo.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"InfluenceDemo"` |
| `$.name` | string | `"Дослідження впливів"` |
| `$.terrainPresetId` | string | `"InfluenceDemo"` |
| `$.physicsPresetId` | string | `"InfluenceDemo"` |
| `$.objectPresetId` | string | `"InfluenceDemo"` |
| `$.width` | integer | `80` |
| `$.height` | integer | `60` |
| `$.cellMeters` | integer | `250` |
| `$.stepHours` | integer | `1` |
| `$.seed` | integer | `1` |
| `$.fillTerrainId` | string | `"meadow"` |

### `Engine/Models/Resources/Data/Presets/Experiments/Legacy.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Legacy"` |
| `$.name` | string | `"Resource Lab Legacy"` |
| `$.terrainPresetId` | string | `"Legacy"` |
| `$.physicsPresetId` | string | `"Legacy"` |
| `$.objectPresetId` | string | `"Legacy"` |
| `$.width` | integer | `31` |
| `$.height` | integer | `21` |
| `$.cellMeters` | integer | `250` |
| `$.stepHours` | integer | `1` |
| `$.seed` | integer | `1` |
| `$.fillTerrainId` | string | `"field"` |

### `Engine/Models/Resources/Data/Presets/Experiments/NGStandard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"NGStandard"` |
| `$.name` | string | `"NG Standard"` |
| `$.terrainPresetId` | string | `"NGStandard"` |
| `$.physicsPresetId` | string | `"NGStandard"` |
| `$.objectPresetId` | string | `"NGStandard"` |
| `$.width` | integer | `100` |
| `$.height` | integer | `100` |
| `$.cellMeters` | integer | `250` |
| `$.stepHours` | integer | `1` |
| `$.seed` | integer | `42` |
| `$.fillTerrainId` | string | `"meadow"` |

### `Engine/Models/Resources/Data/Presets/Landscapes/Forest.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Forest"` |
| `$.name` | string | `"Лісовий край"` |
| `$.description` | string | `"Ліси та галявини"` |
| `$.regionSize` | integer | `18` |
| `$.rules` | array | `len=2` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"forest"`, `"meadow"` |
| `$.rules[].weight` | integer | `8`, `2` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `false` |

### `Engine/Models/Resources/Data/Presets/Landscapes/Mountains.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Mountains"` |
| `$.name` | string | `"Гірський край"` |
| `$.description` | string | `"Гори, ліси, долини"` |
| `$.regionSize` | integer | `22` |
| `$.rules` | array | `len=3` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"mountain"`, `"forest"`, `"meadow"` |
| `$.rules[].weight` | integer | `7`, `3`, `2` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `false` |

### `Engine/Models/Resources/Data/Presets/Landscapes/Plains.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Plains"` |
| `$.name` | string | `"Рівнинний край"` |
| `$.description` | string | `"Дикі луки та лісові масиви"` |
| `$.regionSize` | integer | `14` |
| `$.rules` | array | `len=3` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"meadow"`, `"forest"`, `"swamp"` |
| `$.rules[].weight` | integer/number | `8`, `2`, `0.3` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `false` |

### `Engine/Models/Resources/Data/Presets/Landscapes/RiverValley.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"RiverValley"` |
| `$.name` | string | `"Річкова долина"` |
| `$.description` | string | `"Річка серед лук та лісів"` |
| `$.regionSize` | integer | `14` |
| `$.rules` | array | `len=3` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"meadow"`, `"forest"`, `"swamp"` |
| `$.rules[].weight` | integer/number | `6`, `3`, `0.5` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `true` |

### `Engine/Models/Resources/Data/Presets/Landscapes/Uniform.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Uniform"` |
| `$.name` | string | `"Лабораторний полігон"` |
| `$.description` | string | `"Однорідні луки"` |
| `$.regionSize` | integer | `12` |
| `$.rules` | array | `len=1` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"meadow"` |
| `$.rules[].weight` | integer | `1` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `false` |

### `Engine/Models/Resources/Data/Presets/Landscapes/Wetlands.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Wetlands"` |
| `$.name` | string | `"Заболочений край"` |
| `$.description` | string | `"Болота та сухі острови"` |
| `$.regionSize` | integer | `12` |
| `$.rules` | array | `len=3` |
| `$.rules[]` | object | — |
| `$.rules[].terrainId` | string | `"swamp"`, `"meadow"`, `"forest"` |
| `$.rules[].weight` | integer | `7`, `3`, `1` |
| `$.rules[].clustering` | integer | `1` |
| `$.river` | boolean | `true` |

### `Engine/Models/Resources/Data/Presets/Objects/Empty.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Empty"` |
| `$.name` | string | `"Без об’єктів"` |
| `$.description` | string | `"No object definitions"` |
| `$.types` | array | `len=0` |

### `Engine/Models/Resources/Data/Presets/Objects/InfluenceDemo.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"InfluenceDemo"` |
| `$.name` | string | `"Джерела впливу"` |
| `$.description` | string | `"Abstract sources per hour"` |
| `$.types` | array | `len=2` |
| `$.types[]` | object | — |
| `$.types[].id` | string | `"source_a"`, `"source_b"` |
| `$.types[].name` | string | `"Джерело A"`, `"Джерело B"` |
| `$.types[].inputs` | array | `len=0`, `len=0` |
| `$.types[].outputs` | array | `len=1`, `len=1` |
| `$.types[].outputs[]` | object | — |
| `$.types[].outputs[].resourceId` | string | `"influence_a"`, `"influence_b"` |
| `$.types[].outputs[].amount` | integer | `10` |

### `Engine/Models/Resources/Data/Presets/Objects/Legacy.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Legacy"` |
| `$.name` | string | `"Виробничі об’єкти RL"` |
| `$.description` | string | `"Original recipes per old time unit mapped to hour; storage is an explicit sample."` |
| `$.types` | array | `len=9` |
| `$.types[]` | object | — |
| `$.types[].id` | string | `"farm"`, `"logging"`, `"sawmill"` |
| `$.types[].name` | string | `"Ферма"`, `"Лісозаготівля"`, `"Лісопильня"` |
| `$.types[].inputs` | array | `len=1`, `len=0` |
| `$.types[].inputs[]` | object | — |
| `$.types[].inputs[].resourceId` | string | `"water"`, `"wood"`, `"iron"` |
| `$.types[].inputs[].amount` | integer/number | `0.5`, `5`, `2` |
| `$.types[].outputs` | array | `len=1`, `len=1` |
| `$.types[].outputs[]` | object | — |
| `$.types[].outputs[].resourceId` | string | `"food"`, `"wood"`, `"boards"` |
| `$.types[].outputs[].amount` | integer | `8`, `5`, `3` |
| `$.types[].storage` | array | `len=1` |
| `$.types[].storage[]` | object | — |
| `$.types[].storage[].resourceId` | string | `"food"` |
| `$.types[].storage[].capacity` | integer | `500` |
| `$.types[].storage[].intakePerHour` | integer | `30` |
| `$.types[].storage[].releasePerHour` | integer | `20` |

### `Engine/Models/Resources/Data/Presets/Objects/NGStandard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"NGStandard"` |
| `$.name` | string | `"NG · стандартні об’єкти"` |
| `$.description` | string | `"Legacy recipes; provisional hourly rates, not balanced"` |
| `$.types` | array | `len=11` |
| `$.types[]` | object | — |
| `$.types[].id` | string | `"farm"`, `"logging"`, `"sawmill"` |
| `$.types[].name` | string | `"Ферма"`, `"Лісозаготівля"`, `"Лісопильня"` |
| `$.types[].inputs` | array | `len=1`, `len=0` |
| `$.types[].inputs[]` | object | — |
| `$.types[].inputs[].resourceId` | string | `"water"`, `"wood"`, `"iron"` |
| `$.types[].inputs[].amount` | integer/number | `0.5`, `5`, `2` |
| `$.types[].outputs` | array | `len=1`, `len=1` |
| `$.types[].outputs[]` | object | — |
| `$.types[].outputs[].resourceId` | string | `"food"`, `"wood"`, `"boards"` |
| `$.types[].outputs[].amount` | integer | `8`, `5`, `3` |
| `$.types[].storage` | array | `len=1` |
| `$.types[].storage[]` | object | — |
| `$.types[].storage[].resourceId` | string | `"food"` |
| `$.types[].storage[].capacity` | integer | `500` |
| `$.types[].storage[].intakePerHour` | integer | `30` |
| `$.types[].storage[].releasePerHour` | integer | `20` |

### `Engine/Models/Resources/Data/Presets/Physics/EntityLab07.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"EntityLab07"` |
| `$.name` | string | `"Entity Lab 0.7 physics"` |
| `$.description` | string | `"Mobility divided by six; hourly units"` |
| `$.layers` | object | — |
| `$.layers.food` | object | — |
| `$.layers.food.diffusion` | boolean | `true` |
| `$.layers.food.generate` | boolean | `true` |
| `$.layers.food.retention` | boolean | `true` |
| `$.layers.food.absorption` | boolean | `true` |
| `$.layers.food.spoilage` | boolean | `true` |
| `$.layers.food.directional` | boolean | `true` |
| `$.layers.food.diagonals` | boolean | `true` |
| `$.layers.food.preventCornerCut` | boolean | `true` |
| `$.layers.food.consumption` | boolean | `true` |
| `$.layers.food.production` | boolean | `true` |
| `$.layers.food.model` | string | `"B"` |
| `$.layers.food.generationModel` | string | `"Saturating"` |
| `$.layers.food.mobility` | number | `0.04` |
| `$.layers.food.alpha` | integer | `1` |
| `$.layers.food.beta` | number | `0.7` |
| `$.layers.food.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.food.storage` | boolean | `true` |
| `$.layers.food.transfers` | boolean | `true` |
| `$.layers.water` | object | — |
| `$.layers.water.diffusion` | boolean | `true` |
| `$.layers.water.generate` | boolean | `true` |
| `$.layers.water.retention` | boolean | `true` |
| `$.layers.water.absorption` | boolean | `true` |
| `$.layers.water.spoilage` | boolean | `true` |
| `$.layers.water.directional` | boolean | `true` |
| `$.layers.water.diagonals` | boolean | `true` |
| `$.layers.water.preventCornerCut` | boolean | `true` |
| `$.layers.water.consumption` | boolean | `true` |
| `$.layers.water.production` | boolean | `true` |
| `$.layers.water.model` | string | `"Blend"` |
| `$.layers.water.generationModel` | string | `"Saturating"` |
| `$.layers.water.mobility` | number | `0.24` |
| `$.layers.water.alpha` | integer | `1` |
| `$.layers.water.beta` | number | `0.7` |
| `$.layers.water.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.water.storage` | boolean | `true` |
| `$.layers.water.transfers` | boolean | `true` |
| `$.layers.wood` | object | — |
| `$.layers.wood.diffusion` | boolean | `true` |
| `$.layers.wood.generate` | boolean | `true` |
| `$.layers.wood.retention` | boolean | `true` |
| `$.layers.wood.absorption` | boolean | `true` |
| `$.layers.wood.spoilage` | boolean | `true` |
| `$.layers.wood.directional` | boolean | `true` |
| `$.layers.wood.diagonals` | boolean | `true` |
| `$.layers.wood.preventCornerCut` | boolean | `true` |
| `$.layers.wood.consumption` | boolean | `true` |
| `$.layers.wood.production` | boolean | `true` |
| `$.layers.wood.model` | string | `"Blend"` |
| `$.layers.wood.generationModel` | string | `"Saturating"` |
| `$.layers.wood.mobility` | number | `0.24` |
| `$.layers.wood.alpha` | integer | `1` |
| `$.layers.wood.beta` | number | `0.7` |
| `$.layers.wood.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.wood.storage` | boolean | `true` |
| `$.layers.wood.transfers` | boolean | `true` |
| `$.layers.goods` | object | — |
| `$.layers.goods.diffusion` | boolean | `true` |
| `$.layers.goods.generate` | boolean | `true` |
| `$.layers.goods.retention` | boolean | `true` |
| `$.layers.goods.absorption` | boolean | `true` |
| `$.layers.goods.spoilage` | boolean | `true` |
| `$.layers.goods.directional` | boolean | `true` |
| `$.layers.goods.diagonals` | boolean | `true` |
| `$.layers.goods.preventCornerCut` | boolean | `true` |
| `$.layers.goods.consumption` | boolean | `true` |
| `$.layers.goods.production` | boolean | `true` |
| `$.layers.goods.model` | string | `"Blend"` |
| `$.layers.goods.generationModel` | string | `"Saturating"` |
| `$.layers.goods.mobility` | number | `0.24` |
| `$.layers.goods.alpha` | integer | `1` |
| `$.layers.goods.beta` | number | `0.7` |
| `$.layers.goods.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.goods.storage` | boolean | `true` |
| `$.layers.goods.transfers` | boolean | `true` |

### `Engine/Models/Resources/Data/Presets/Physics/InfluenceDemo.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"InfluenceDemo"` |
| `$.name` | string | `"Конкурентні впливи"` |
| `$.description` | string | `"Experimental proportional absolute displacement"` |
| `$.layers` | object | — |
| `$.layers.influence_a` | object | — |
| `$.layers.influence_a.diffusion` | boolean | `true` |
| `$.layers.influence_a.generate` | boolean | `true` |
| `$.layers.influence_a.retention` | boolean | `false` |
| `$.layers.influence_a.absorption` | boolean | `false` |
| `$.layers.influence_a.spoilage` | boolean | `true` |
| `$.layers.influence_a.directional` | boolean | `true` |
| `$.layers.influence_a.diagonals` | boolean | `true` |
| `$.layers.influence_a.preventCornerCut` | boolean | `true` |
| `$.layers.influence_a.consumption` | boolean | `false` |
| `$.layers.influence_a.production` | boolean | `true` |
| `$.layers.influence_a.model` | string | `"B"` |
| `$.layers.influence_a.generationModel` | string | `"Constant"` |
| `$.layers.influence_a.mobility` | number | `0.12` |
| `$.layers.influence_a.alpha` | integer | `1` |
| `$.layers.influence_a.beta` | number | `0.7` |
| `$.layers.influence_a.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.influence_a.storage` | boolean | `true` |
| `$.layers.influence_a.transfers` | boolean | `true` |
| `$.layers.influence_b` | object | — |
| `$.layers.influence_b.diffusion` | boolean | `true` |
| `$.layers.influence_b.generate` | boolean | `true` |
| `$.layers.influence_b.retention` | boolean | `false` |
| `$.layers.influence_b.absorption` | boolean | `false` |
| `$.layers.influence_b.spoilage` | boolean | `true` |
| `$.layers.influence_b.directional` | boolean | `true` |
| `$.layers.influence_b.diagonals` | boolean | `true` |
| `$.layers.influence_b.preventCornerCut` | boolean | `true` |
| `$.layers.influence_b.consumption` | boolean | `false` |
| `$.layers.influence_b.production` | boolean | `true` |
| `$.layers.influence_b.model` | string | `"B"` |
| `$.layers.influence_b.generationModel` | string | `"Constant"` |
| `$.layers.influence_b.mobility` | number | `0.12` |
| `$.layers.influence_b.alpha` | integer | `1` |
| `$.layers.influence_b.beta` | number | `0.7` |
| `$.layers.influence_b.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.influence_b.storage` | boolean | `true` |
| `$.layers.influence_b.transfers` | boolean | `true` |
| `$.layers.influence_neutral` | object | — |
| `$.layers.influence_neutral.diffusion` | boolean | `true` |
| `$.layers.influence_neutral.generate` | boolean | `true` |
| `$.layers.influence_neutral.retention` | boolean | `false` |
| `$.layers.influence_neutral.absorption` | boolean | `false` |
| `$.layers.influence_neutral.spoilage` | boolean | `true` |
| `$.layers.influence_neutral.directional` | boolean | `true` |
| `$.layers.influence_neutral.diagonals` | boolean | `true` |
| `$.layers.influence_neutral.preventCornerCut` | boolean | `true` |
| `$.layers.influence_neutral.consumption` | boolean | `false` |
| `$.layers.influence_neutral.production` | boolean | `true` |
| `$.layers.influence_neutral.model` | string | `"B"` |
| `$.layers.influence_neutral.generationModel` | string | `"Constant"` |
| `$.layers.influence_neutral.mobility` | number | `0.12` |
| `$.layers.influence_neutral.alpha` | integer | `1` |
| `$.layers.influence_neutral.beta` | number | `0.7` |
| `$.layers.influence_neutral.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.influence_neutral.storage` | boolean | `true` |
| `$.layers.influence_neutral.transfers` | boolean | `true` |
| `$.influenceGroups` | array | `len=1` |
| `$.influenceGroups[]` | object | — |
| `$.influenceGroups[].id` | string | `"political_demo"` |
| `$.influenceGroups[].capacity` | integer | `100` |
| `$.influenceGroups[].resourceIds` | array | `len=3` |
| `$.influenceGroups[].resourceIds[]` | string | `"influence_a"`, `"influence_b"`, `"influence_neutral"` |

### `Engine/Models/Resources/Data/Presets/Physics/Legacy.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Legacy"` |
| `$.name` | string | `"Original physics"` |
| `$.description` | string | `"Original Resource Lab settings"` |
| `$.layers` | object | — |
| `$.layers.food` | object | — |
| `$.layers.food.diffusion` | boolean | `true` |
| `$.layers.food.generate` | boolean | `true` |
| `$.layers.food.retention` | boolean | `false` |
| `$.layers.food.absorption` | boolean | `true` |
| `$.layers.food.spoilage` | boolean | `true` |
| `$.layers.food.directional` | boolean | `true` |
| `$.layers.food.diagonals` | boolean | `true` |
| `$.layers.food.preventCornerCut` | boolean | `true` |
| `$.layers.food.consumption` | boolean | `true` |
| `$.layers.food.production` | boolean | `true` |
| `$.layers.food.model` | string | `"Blend"` |
| `$.layers.food.generationModel` | string | `"Constant"` |
| `$.layers.food.mobility` | number | `0.12` |
| `$.layers.food.alpha` | integer | `1` |
| `$.layers.food.beta` | number | `0.7` |
| `$.layers.food.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.food.storage` | boolean | `true` |
| `$.layers.food.transfers` | boolean | `true` |
| `$.layers.wood` | object | — |
| `$.layers.wood.diffusion` | boolean | `true` |
| `$.layers.wood.generate` | boolean | `true` |
| `$.layers.wood.retention` | boolean | `false` |
| `$.layers.wood.absorption` | boolean | `true` |
| `$.layers.wood.spoilage` | boolean | `true` |
| `$.layers.wood.directional` | boolean | `true` |
| `$.layers.wood.diagonals` | boolean | `true` |
| `$.layers.wood.preventCornerCut` | boolean | `true` |
| `$.layers.wood.consumption` | boolean | `true` |
| `$.layers.wood.production` | boolean | `true` |
| `$.layers.wood.model` | string | `"Blend"` |
| `$.layers.wood.generationModel` | string | `"Constant"` |
| `$.layers.wood.mobility` | number | `0.12` |
| `$.layers.wood.alpha` | integer | `1` |
| `$.layers.wood.beta` | number | `0.7` |
| `$.layers.wood.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.wood.storage` | boolean | `true` |
| `$.layers.wood.transfers` | boolean | `true` |
| `$.layers.iron` | object | — |
| `$.layers.iron.diffusion` | boolean | `true` |
| `$.layers.iron.generate` | boolean | `true` |
| `$.layers.iron.retention` | boolean | `false` |
| `$.layers.iron.absorption` | boolean | `true` |
| `$.layers.iron.spoilage` | boolean | `true` |
| `$.layers.iron.directional` | boolean | `true` |
| `$.layers.iron.diagonals` | boolean | `true` |
| `$.layers.iron.preventCornerCut` | boolean | `true` |
| `$.layers.iron.consumption` | boolean | `true` |
| `$.layers.iron.production` | boolean | `true` |
| `$.layers.iron.model` | string | `"Blend"` |
| `$.layers.iron.generationModel` | string | `"Constant"` |
| `$.layers.iron.mobility` | number | `0.12` |
| `$.layers.iron.alpha` | integer | `1` |
| `$.layers.iron.beta` | number | `0.7` |
| `$.layers.iron.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.iron.storage` | boolean | `true` |
| `$.layers.iron.transfers` | boolean | `true` |
| `$.layers.water` | object | — |
| `$.layers.water.diffusion` | boolean | `true` |
| `$.layers.water.generate` | boolean | `true` |
| `$.layers.water.retention` | boolean | `false` |
| `$.layers.water.absorption` | boolean | `true` |
| `$.layers.water.spoilage` | boolean | `true` |
| `$.layers.water.directional` | boolean | `true` |
| `$.layers.water.diagonals` | boolean | `true` |
| `$.layers.water.preventCornerCut` | boolean | `true` |
| `$.layers.water.consumption` | boolean | `true` |
| `$.layers.water.production` | boolean | `true` |
| `$.layers.water.model` | string | `"Blend"` |
| `$.layers.water.generationModel` | string | `"Constant"` |
| `$.layers.water.mobility` | number | `0.12` |
| `$.layers.water.alpha` | integer | `1` |
| `$.layers.water.beta` | number | `0.7` |
| `$.layers.water.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.water.storage` | boolean | `true` |
| `$.layers.water.transfers` | boolean | `true` |
| `$.layers.boards` | object | — |
| `$.layers.boards.diffusion` | boolean | `true` |
| `$.layers.boards.generate` | boolean | `true` |
| `$.layers.boards.retention` | boolean | `false` |
| `$.layers.boards.absorption` | boolean | `true` |
| `$.layers.boards.spoilage` | boolean | `true` |
| `$.layers.boards.directional` | boolean | `true` |
| `$.layers.boards.diagonals` | boolean | `true` |
| `$.layers.boards.preventCornerCut` | boolean | `true` |
| `$.layers.boards.consumption` | boolean | `true` |
| `$.layers.boards.production` | boolean | `true` |
| `$.layers.boards.model` | string | `"Blend"` |
| `$.layers.boards.generationModel` | string | `"Constant"` |
| `$.layers.boards.mobility` | number | `0.12` |
| `$.layers.boards.alpha` | integer | `1` |
| `$.layers.boards.beta` | number | `0.7` |
| `$.layers.boards.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.boards.storage` | boolean | `true` |
| `$.layers.boards.transfers` | boolean | `true` |
| `$.layers.goods` | object | — |
| `$.layers.goods.diffusion` | boolean | `true` |
| `$.layers.goods.generate` | boolean | `true` |
| `$.layers.goods.retention` | boolean | `false` |
| `$.layers.goods.absorption` | boolean | `true` |
| `$.layers.goods.spoilage` | boolean | `true` |
| `$.layers.goods.directional` | boolean | `true` |
| `$.layers.goods.diagonals` | boolean | `true` |
| `$.layers.goods.preventCornerCut` | boolean | `true` |
| `$.layers.goods.consumption` | boolean | `true` |
| `$.layers.goods.production` | boolean | `true` |
| `$.layers.goods.model` | string | `"Blend"` |
| `$.layers.goods.generationModel` | string | `"Constant"` |
| `$.layers.goods.mobility` | number | `0.12` |
| `$.layers.goods.alpha` | integer | `1` |
| `$.layers.goods.beta` | number | `0.7` |
| `$.layers.goods.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.goods.storage` | boolean | `true` |
| `$.layers.goods.transfers` | boolean | `true` |

### `Engine/Models/Resources/Data/Presets/Physics/NGStandard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"NGStandard"` |
| `$.name` | string | `"NG Standard"` |
| `$.description` | string | `"EntityLab07 hourly settings with legacy extra resource layers"` |
| `$.layers` | object | — |
| `$.layers.food` | object | — |
| `$.layers.food.diffusion` | boolean | `true` |
| `$.layers.food.generate` | boolean | `true` |
| `$.layers.food.retention` | boolean | `true` |
| `$.layers.food.absorption` | boolean | `true` |
| `$.layers.food.spoilage` | boolean | `true` |
| `$.layers.food.directional` | boolean | `true` |
| `$.layers.food.diagonals` | boolean | `true` |
| `$.layers.food.preventCornerCut` | boolean | `true` |
| `$.layers.food.consumption` | boolean | `true` |
| `$.layers.food.production` | boolean | `true` |
| `$.layers.food.model` | string | `"B"` |
| `$.layers.food.generationModel` | string | `"Saturating"` |
| `$.layers.food.mobility` | number | `0.04` |
| `$.layers.food.alpha` | integer | `1` |
| `$.layers.food.beta` | number | `0.7` |
| `$.layers.food.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.food.storage` | boolean | `true` |
| `$.layers.food.transfers` | boolean | `true` |
| `$.layers.water` | object | — |
| `$.layers.water.diffusion` | boolean | `true` |
| `$.layers.water.generate` | boolean | `true` |
| `$.layers.water.retention` | boolean | `true` |
| `$.layers.water.absorption` | boolean | `true` |
| `$.layers.water.spoilage` | boolean | `true` |
| `$.layers.water.directional` | boolean | `true` |
| `$.layers.water.diagonals` | boolean | `true` |
| `$.layers.water.preventCornerCut` | boolean | `true` |
| `$.layers.water.consumption` | boolean | `true` |
| `$.layers.water.production` | boolean | `true` |
| `$.layers.water.model` | string | `"Blend"` |
| `$.layers.water.generationModel` | string | `"Saturating"` |
| `$.layers.water.mobility` | number | `0.24` |
| `$.layers.water.alpha` | integer | `1` |
| `$.layers.water.beta` | number | `0.7` |
| `$.layers.water.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.water.storage` | boolean | `true` |
| `$.layers.water.transfers` | boolean | `true` |
| `$.layers.wood` | object | — |
| `$.layers.wood.diffusion` | boolean | `true` |
| `$.layers.wood.generate` | boolean | `true` |
| `$.layers.wood.retention` | boolean | `true` |
| `$.layers.wood.absorption` | boolean | `true` |
| `$.layers.wood.spoilage` | boolean | `true` |
| `$.layers.wood.directional` | boolean | `true` |
| `$.layers.wood.diagonals` | boolean | `true` |
| `$.layers.wood.preventCornerCut` | boolean | `true` |
| `$.layers.wood.consumption` | boolean | `true` |
| `$.layers.wood.production` | boolean | `true` |
| `$.layers.wood.model` | string | `"Blend"` |
| `$.layers.wood.generationModel` | string | `"Saturating"` |
| `$.layers.wood.mobility` | number | `0.24` |
| `$.layers.wood.alpha` | integer | `1` |
| `$.layers.wood.beta` | number | `0.7` |
| `$.layers.wood.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.wood.storage` | boolean | `true` |
| `$.layers.wood.transfers` | boolean | `true` |
| `$.layers.goods` | object | — |
| `$.layers.goods.diffusion` | boolean | `true` |
| `$.layers.goods.generate` | boolean | `true` |
| `$.layers.goods.retention` | boolean | `true` |
| `$.layers.goods.absorption` | boolean | `true` |
| `$.layers.goods.spoilage` | boolean | `true` |
| `$.layers.goods.directional` | boolean | `true` |
| `$.layers.goods.diagonals` | boolean | `true` |
| `$.layers.goods.preventCornerCut` | boolean | `true` |
| `$.layers.goods.consumption` | boolean | `true` |
| `$.layers.goods.production` | boolean | `true` |
| `$.layers.goods.model` | string | `"Blend"` |
| `$.layers.goods.generationModel` | string | `"Saturating"` |
| `$.layers.goods.mobility` | number | `0.24` |
| `$.layers.goods.alpha` | integer | `1` |
| `$.layers.goods.beta` | number | `0.7` |
| `$.layers.goods.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.goods.storage` | boolean | `true` |
| `$.layers.goods.transfers` | boolean | `true` |
| `$.layers.iron` | object | — |
| `$.layers.iron.diffusion` | boolean | `true` |
| `$.layers.iron.generate` | boolean | `true` |
| `$.layers.iron.retention` | boolean | `false` |
| `$.layers.iron.absorption` | boolean | `true` |
| `$.layers.iron.spoilage` | boolean | `true` |
| `$.layers.iron.directional` | boolean | `true` |
| `$.layers.iron.diagonals` | boolean | `true` |
| `$.layers.iron.preventCornerCut` | boolean | `true` |
| `$.layers.iron.consumption` | boolean | `true` |
| `$.layers.iron.production` | boolean | `true` |
| `$.layers.iron.model` | string | `"Blend"` |
| `$.layers.iron.generationModel` | string | `"Constant"` |
| `$.layers.iron.mobility` | number | `0.12` |
| `$.layers.iron.alpha` | integer | `1` |
| `$.layers.iron.beta` | number | `0.7` |
| `$.layers.iron.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.iron.storage` | boolean | `true` |
| `$.layers.iron.transfers` | boolean | `true` |
| `$.layers.boards` | object | — |
| `$.layers.boards.diffusion` | boolean | `true` |
| `$.layers.boards.generate` | boolean | `true` |
| `$.layers.boards.retention` | boolean | `false` |
| `$.layers.boards.absorption` | boolean | `true` |
| `$.layers.boards.spoilage` | boolean | `true` |
| `$.layers.boards.directional` | boolean | `true` |
| `$.layers.boards.diagonals` | boolean | `true` |
| `$.layers.boards.preventCornerCut` | boolean | `true` |
| `$.layers.boards.consumption` | boolean | `true` |
| `$.layers.boards.production` | boolean | `true` |
| `$.layers.boards.model` | string | `"Blend"` |
| `$.layers.boards.generationModel` | string | `"Constant"` |
| `$.layers.boards.mobility` | number | `0.12` |
| `$.layers.boards.alpha` | integer | `1` |
| `$.layers.boards.beta` | number | `0.7` |
| `$.layers.boards.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.boards.storage` | boolean | `true` |
| `$.layers.boards.transfers` | boolean | `true` |

### `Engine/Models/Resources/Data/Presets/Physics/PureDiffusion.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"PureDiffusion"` |
| `$.name` | string | `"Чиста дифузія"` |
| `$.description` | string | `"All non-diffusion mechanics off"` |
| `$.layers` | object | — |
| `$.layers.food` | object | — |
| `$.layers.food.diffusion` | boolean | `true` |
| `$.layers.food.generate` | boolean | `false` |
| `$.layers.food.retention` | boolean | `false` |
| `$.layers.food.absorption` | boolean | `false` |
| `$.layers.food.spoilage` | boolean | `false` |
| `$.layers.food.directional` | boolean | `true` |
| `$.layers.food.diagonals` | boolean | `true` |
| `$.layers.food.preventCornerCut` | boolean | `true` |
| `$.layers.food.consumption` | boolean | `false` |
| `$.layers.food.production` | boolean | `false` |
| `$.layers.food.model` | string | `"Blend"` |
| `$.layers.food.generationModel` | string | `"Constant"` |
| `$.layers.food.mobility` | number | `0.12` |
| `$.layers.food.alpha` | integer | `1` |
| `$.layers.food.beta` | number | `0.7` |
| `$.layers.food.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.food.storage` | boolean | `false` |
| `$.layers.food.transfers` | boolean | `false` |
| `$.layers.wood` | object | — |
| `$.layers.wood.diffusion` | boolean | `true` |
| `$.layers.wood.generate` | boolean | `false` |
| `$.layers.wood.retention` | boolean | `false` |
| `$.layers.wood.absorption` | boolean | `false` |
| `$.layers.wood.spoilage` | boolean | `false` |
| `$.layers.wood.directional` | boolean | `true` |
| `$.layers.wood.diagonals` | boolean | `true` |
| `$.layers.wood.preventCornerCut` | boolean | `true` |
| `$.layers.wood.consumption` | boolean | `false` |
| `$.layers.wood.production` | boolean | `false` |
| `$.layers.wood.model` | string | `"Blend"` |
| `$.layers.wood.generationModel` | string | `"Constant"` |
| `$.layers.wood.mobility` | number | `0.12` |
| `$.layers.wood.alpha` | integer | `1` |
| `$.layers.wood.beta` | number | `0.7` |
| `$.layers.wood.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.wood.storage` | boolean | `false` |
| `$.layers.wood.transfers` | boolean | `false` |
| `$.layers.iron` | object | — |
| `$.layers.iron.diffusion` | boolean | `true` |
| `$.layers.iron.generate` | boolean | `false` |
| `$.layers.iron.retention` | boolean | `false` |
| `$.layers.iron.absorption` | boolean | `false` |
| `$.layers.iron.spoilage` | boolean | `false` |
| `$.layers.iron.directional` | boolean | `true` |
| `$.layers.iron.diagonals` | boolean | `true` |
| `$.layers.iron.preventCornerCut` | boolean | `true` |
| `$.layers.iron.consumption` | boolean | `false` |
| `$.layers.iron.production` | boolean | `false` |
| `$.layers.iron.model` | string | `"Blend"` |
| `$.layers.iron.generationModel` | string | `"Constant"` |
| `$.layers.iron.mobility` | number | `0.12` |
| `$.layers.iron.alpha` | integer | `1` |
| `$.layers.iron.beta` | number | `0.7` |
| `$.layers.iron.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.iron.storage` | boolean | `false` |
| `$.layers.iron.transfers` | boolean | `false` |
| `$.layers.water` | object | — |
| `$.layers.water.diffusion` | boolean | `true` |
| `$.layers.water.generate` | boolean | `false` |
| `$.layers.water.retention` | boolean | `false` |
| `$.layers.water.absorption` | boolean | `false` |
| `$.layers.water.spoilage` | boolean | `false` |
| `$.layers.water.directional` | boolean | `true` |
| `$.layers.water.diagonals` | boolean | `true` |
| `$.layers.water.preventCornerCut` | boolean | `true` |
| `$.layers.water.consumption` | boolean | `false` |
| `$.layers.water.production` | boolean | `false` |
| `$.layers.water.model` | string | `"Blend"` |
| `$.layers.water.generationModel` | string | `"Constant"` |
| `$.layers.water.mobility` | number | `0.12` |
| `$.layers.water.alpha` | integer | `1` |
| `$.layers.water.beta` | number | `0.7` |
| `$.layers.water.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.water.storage` | boolean | `false` |
| `$.layers.water.transfers` | boolean | `false` |
| `$.layers.boards` | object | — |
| `$.layers.boards.diffusion` | boolean | `true` |
| `$.layers.boards.generate` | boolean | `false` |
| `$.layers.boards.retention` | boolean | `false` |
| `$.layers.boards.absorption` | boolean | `false` |
| `$.layers.boards.spoilage` | boolean | `false` |
| `$.layers.boards.directional` | boolean | `true` |
| `$.layers.boards.diagonals` | boolean | `true` |
| `$.layers.boards.preventCornerCut` | boolean | `true` |
| `$.layers.boards.consumption` | boolean | `false` |
| `$.layers.boards.production` | boolean | `false` |
| `$.layers.boards.model` | string | `"Blend"` |
| `$.layers.boards.generationModel` | string | `"Constant"` |
| `$.layers.boards.mobility` | number | `0.12` |
| `$.layers.boards.alpha` | integer | `1` |
| `$.layers.boards.beta` | number | `0.7` |
| `$.layers.boards.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.boards.storage` | boolean | `false` |
| `$.layers.boards.transfers` | boolean | `false` |
| `$.layers.goods` | object | — |
| `$.layers.goods.diffusion` | boolean | `true` |
| `$.layers.goods.generate` | boolean | `false` |
| `$.layers.goods.retention` | boolean | `false` |
| `$.layers.goods.absorption` | boolean | `false` |
| `$.layers.goods.spoilage` | boolean | `false` |
| `$.layers.goods.directional` | boolean | `true` |
| `$.layers.goods.diagonals` | boolean | `true` |
| `$.layers.goods.preventCornerCut` | boolean | `true` |
| `$.layers.goods.consumption` | boolean | `false` |
| `$.layers.goods.production` | boolean | `false` |
| `$.layers.goods.model` | string | `"Blend"` |
| `$.layers.goods.generationModel` | string | `"Constant"` |
| `$.layers.goods.mobility` | number | `0.12` |
| `$.layers.goods.alpha` | integer | `1` |
| `$.layers.goods.beta` | number | `0.7` |
| `$.layers.goods.formula` | string | `"k * pow(h, 1-beta) * pow(ci, beta) * pow(ds, alpha)"` |
| `$.layers.goods.storage` | boolean | `false` |
| `$.layers.goods.transfers` | boolean | `false` |

### `Engine/Models/Resources/Data/Presets/Terrain/EntityLab07.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"EntityLab07"` |
| `$.name` | string | `"Entity Lab v0.7"` |
| `$.description` | string | `"Raw terrain parameters imported; time rates divided by six. Food aliases legacy grain solely for profile interchange; n` |
| `$.terrainIds` | array | `len=10` |
| `$.terrainIds[]` | string | `"road"`, `"forest"`, `"mountain"` |
| `$.resourceIds` | array | `len=4` |
| `$.resourceIds[]` | string | `"food"`, `"water"`, `"wood"` |
| `$.profiles` | object | — |
| `$.profiles.food` | object | — |
| `$.profiles.food.road` | object | — |
| `$.profiles.food.road.initial` | number | `4.0` |
| `$.profiles.food.road.capacity` | number | `70.0` |
| `$.profiles.food.road.permeability` | number | `10.0` |
| `$.profiles.food.road.generation` | number | `0.0` |
| `$.profiles.food.road.flat` | number | `0.0` |
| `$.profiles.food.road.decay` | number | `0.004` |
| `$.profiles.food.road.east` | number | `1.0` |
| `$.profiles.food.road.west` | number | `1.0` |
| `$.profiles.food.road.north` | number | `1.0` |
| `$.profiles.food.road.south` | number | `1.0` |
| `$.profiles.food.road.minimum` | number | `0.1` |
| `$.profiles.food.forest` | object | — |
| `$.profiles.food.forest.initial` | number | `10.0` |
| `$.profiles.food.forest.capacity` | number | `100.0` |
| `$.profiles.food.forest.permeability` | number | `0.4` |
| `$.profiles.food.forest.generation` | number | `0.08333333333333333` |
| `$.profiles.food.forest.flat` | number | `0.0` |
| `$.profiles.food.forest.decay` | number | `0.004` |
| `$.profiles.food.forest.east` | number | `1.0` |
| `$.profiles.food.forest.west` | number | `1.0` |
| `$.profiles.food.forest.north` | number | `1.0` |
| `$.profiles.food.forest.south` | number | `1.0` |
| `$.profiles.food.forest.minimum` | number | `0.1` |
| `$.profiles.food.mountain` | object | — |
| `$.profiles.food.mountain.initial` | number | `4.0` |
| `$.profiles.food.mountain.capacity` | number | `150.0` |
| `$.profiles.food.mountain.permeability` | number | `0.15` |
| `$.profiles.food.mountain.generation` | number | `0.014583333333333332` |
| `$.profiles.food.mountain.flat` | number | `0.0` |
| `$.profiles.food.mountain.decay` | number | `0.004` |
| `$.profiles.food.mountain.east` | number | `1.0` |
| `$.profiles.food.mountain.west` | number | `1.0` |
| `$.profiles.food.mountain.north` | number | `1.0` |
| `$.profiles.food.mountain.south` | number | `1.0` |
| `$.profiles.food.mountain.minimum` | number | `0.1` |
| `$.profiles.food.river` | object | — |
| `$.profiles.food.river.initial` | number | `8.0` |
| `$.profiles.food.river.capacity` | number | `100.0` |
| `$.profiles.food.river.permeability` | number | `0.0` |
| `$.profiles.food.river.generation` | number | `0.012499999999999999` |
| `$.profiles.food.river.flat` | number | `0.0` |
| `$.profiles.food.river.decay` | number | `0.004` |
| `$.profiles.food.river.east` | number | `1.0` |
| `$.profiles.food.river.west` | number | `1.0` |
| `$.profiles.food.river.north` | number | `1.0` |
| `$.profiles.food.river.south` | number | `1.0` |
| `$.profiles.food.river.minimum` | number | `0.1` |
| `$.profiles.food.bridge` | object | — |
| `$.profiles.food.bridge.initial` | number | `4.0` |
| `$.profiles.food.bridge.capacity` | number | `70.0` |
| `$.profiles.food.bridge.permeability` | number | `10.0` |
| `$.profiles.food.bridge.generation` | number | `0.0` |
| `$.profiles.food.bridge.flat` | number | `0.0` |
| `$.profiles.food.bridge.decay` | number | `0.004` |
| `$.profiles.food.bridge.east` | number | `1.0` |
| `$.profiles.food.bridge.west` | number | `1.0` |
| `$.profiles.food.bridge.north` | number | `1.0` |
| `$.profiles.food.bridge.south` | number | `1.0` |
| `$.profiles.food.bridge.minimum` | number | `0.1` |
| `$.profiles.food.swamp` | object | — |
| `$.profiles.food.swamp.initial` | number | `4.0` |
| `$.profiles.food.swamp.capacity` | number | `110.0` |
| `$.profiles.food.swamp.permeability` | number | `0.05` |
| `$.profiles.food.swamp.generation` | number | `0.008333333333333333` |
| `$.profiles.food.swamp.flat` | number | `0.0` |
| `$.profiles.food.swamp.decay` | number | `0.004` |
| `$.profiles.food.swamp.east` | number | `1.0` |
| `$.profiles.food.swamp.west` | number | `1.0` |
| `$.profiles.food.swamp.north` | number | `1.0` |
| `$.profiles.food.swamp.south` | number | `1.0` |
| `$.profiles.food.swamp.minimum` | number | `0.1` |
| `$.profiles.food.settlement` | object | — |
| `$.profiles.food.settlement.initial` | number | `70.0` |
| `$.profiles.food.settlement.capacity` | number | `400.0` |
| `$.profiles.food.settlement.permeability` | number | `1.0` |
| `$.profiles.food.settlement.generation` | number | `0.0` |
| `$.profiles.food.settlement.flat` | number | `0.0` |
| `$.profiles.food.settlement.decay` | number | `0.004` |
| `$.profiles.food.settlement.east` | number | `1.0` |
| `$.profiles.food.settlement.west` | number | `1.0` |
| `$.profiles.food.settlement.north` | number | `1.0` |
| `$.profiles.food.settlement.south` | number | `1.0` |
| `$.profiles.food.settlement.minimum` | number | `0.1` |
| `$.profiles.food.pasture` | object | — |
| `$.profiles.food.pasture.initial` | number | `14.0` |
| `$.profiles.food.pasture.capacity` | number | `100.0` |
| `$.profiles.food.pasture.permeability` | number | `1.0` |
| `$.profiles.food.pasture.generation` | number | `0.0` |
| `$.profiles.food.pasture.flat` | number | `0.0` |
| `$.profiles.food.pasture.decay` | number | `0.004` |
| `$.profiles.food.pasture.east` | number | `1.0` |
| `$.profiles.food.pasture.west` | number | `1.0` |
| `$.profiles.food.pasture.north` | number | `1.0` |
| `$.profiles.food.pasture.south` | number | `1.0` |
| `$.profiles.food.pasture.minimum` | number | `0.1` |
| `$.profiles.food.meadow` | object | — |
| `$.profiles.food.meadow.initial` | number | `14.0` |
| `$.profiles.food.meadow.capacity` | number | `100.0` |
| `$.profiles.food.meadow.permeability` | number | `1.0` |
| `$.profiles.food.meadow.generation` | number | `0.041666666666666664` |
| `$.profiles.food.meadow.flat` | number | `0.0` |
| `$.profiles.food.meadow.decay` | number | `0.004` |
| `$.profiles.food.meadow.east` | number | `1.0` |
| `$.profiles.food.meadow.west` | number | `1.0` |
| `$.profiles.food.meadow.north` | number | `1.0` |
| `$.profiles.food.meadow.south` | number | `1.0` |
| `$.profiles.food.meadow.minimum` | number | `0.1` |
| `$.profiles.food.field` | object | — |
| `$.profiles.food.field.initial` | number | `0.0` |
| `$.profiles.food.field.capacity` | number | `100.0` |
| `$.profiles.food.field.permeability` | number | `1.0` |
| `$.profiles.food.field.generation` | number | `0.0` |
| `$.profiles.food.field.flat` | number | `0.0` |
| `$.profiles.food.field.decay` | number | `0.004` |
| `$.profiles.food.field.east` | number | `1.0` |
| `$.profiles.food.field.west` | number | `1.0` |
| `$.profiles.food.field.north` | number | `1.0` |
| `$.profiles.food.field.south` | number | `1.0` |
| `$.profiles.food.field.minimum` | number | `0.1` |
| `$.profiles.water` | object | — |
| `$.profiles.water.road` | object | — |
| `$.profiles.water.road.initial` | number | `14.0` |
| `$.profiles.water.road.capacity` | number | `70.0` |
| `$.profiles.water.road.permeability` | number | `5.0` |
| `$.profiles.water.road.generation` | number | `0.02` |
| `$.profiles.water.road.flat` | number | `0.0` |
| `$.profiles.water.road.decay` | number | `0.002` |
| `$.profiles.water.road.east` | number | `1.0` |
| `$.profiles.water.road.west` | number | `1.0` |
| `$.profiles.water.road.north` | number | `1.0` |
| `$.profiles.water.road.south` | number | `1.0` |
| `$.profiles.water.road.minimum` | number | `0.0` |
| `$.profiles.water.forest` | object | — |
| `$.profiles.water.forest.initial` | number | `22.0` |
| `$.profiles.water.forest.capacity` | number | `100.0` |
| `$.profiles.water.forest.permeability` | number | `0.4` |
| `$.profiles.water.forest.generation` | number | `0.06` |
| `$.profiles.water.forest.flat` | number | `0.0` |
| `$.profiles.water.forest.decay` | number | `0.002` |
| `$.profiles.water.forest.east` | number | `1.0` |
| `$.profiles.water.forest.west` | number | `1.0` |
| `$.profiles.water.forest.north` | number | `1.0` |
| `$.profiles.water.forest.south` | number | `1.0` |
| `$.profiles.water.forest.minimum` | number | `0.0` |
| `$.profiles.water.mountain` | object | — |
| `$.profiles.water.mountain.initial` | number | `14.0` |
| `$.profiles.water.mountain.capacity` | number | `150.0` |
| `$.profiles.water.mountain.permeability` | number | `0.15` |
| `$.profiles.water.mountain.generation` | number | `0.16` |
| `$.profiles.water.mountain.flat` | number | `0.0` |
| `$.profiles.water.mountain.decay` | number | `0.002` |
| `$.profiles.water.mountain.east` | number | `1.0` |
| `$.profiles.water.mountain.west` | number | `1.0` |
| `$.profiles.water.mountain.north` | number | `1.0` |
| `$.profiles.water.mountain.south` | number | `1.0` |
| `$.profiles.water.mountain.minimum` | number | `0.0` |
| `$.profiles.water.river` | object | — |
| `$.profiles.water.river.initial` | number | `100.0` |
| `$.profiles.water.river.capacity` | number | `100.0` |
| `$.profiles.water.river.permeability` | number | `1.5` |
| `$.profiles.water.river.generation` | number | `10.0` |
| `$.profiles.water.river.flat` | number | `0.0` |
| `$.profiles.water.river.decay` | number | `0.002` |
| `$.profiles.water.river.east` | number | `1.0` |
| `$.profiles.water.river.west` | number | `1.0` |
| `$.profiles.water.river.north` | number | `1.0` |
| `$.profiles.water.river.south` | number | `1.0` |
| `$.profiles.water.river.minimum` | number | `0.0` |
| `$.profiles.water.bridge` | object | — |
| `$.profiles.water.bridge.initial` | number | `14.0` |
| `$.profiles.water.bridge.capacity` | number | `70.0` |
| `$.profiles.water.bridge.permeability` | number | `5.0` |
| `$.profiles.water.bridge.generation` | number | `0.04` |
| `$.profiles.water.bridge.flat` | number | `0.0` |
| `$.profiles.water.bridge.decay` | number | `0.002` |
| `$.profiles.water.bridge.east` | number | `1.0` |
| `$.profiles.water.bridge.west` | number | `1.0` |
| `$.profiles.water.bridge.north` | number | `1.0` |
| `$.profiles.water.bridge.south` | number | `1.0` |
| `$.profiles.water.bridge.minimum` | number | `0.0` |
| `$.profiles.water.swamp` | object | — |
| `$.profiles.water.swamp.initial` | number | `60.0` |
| `$.profiles.water.swamp.capacity` | number | `110.0` |
| `$.profiles.water.swamp.permeability` | number | `0.05` |
| `$.profiles.water.swamp.generation` | number | `1.0` |
| `$.profiles.water.swamp.flat` | number | `0.0` |
| `$.profiles.water.swamp.decay` | number | `0.002` |
| `$.profiles.water.swamp.east` | number | `1.0` |
| `$.profiles.water.swamp.west` | number | `1.0` |
| `$.profiles.water.swamp.north` | number | `1.0` |
| `$.profiles.water.swamp.south` | number | `1.0` |
| `$.profiles.water.swamp.minimum` | number | `0.0` |
| `$.profiles.water.settlement` | object | — |
| `$.profiles.water.settlement.initial` | number | `100.0` |
| `$.profiles.water.settlement.capacity` | number | `400.0` |
| `$.profiles.water.settlement.permeability` | number | `1.0` |
| `$.profiles.water.settlement.generation` | number | `0.04` |
| `$.profiles.water.settlement.flat` | number | `0.0` |
| `$.profiles.water.settlement.decay` | number | `0.002` |
| `$.profiles.water.settlement.east` | number | `1.0` |
| `$.profiles.water.settlement.west` | number | `1.0` |
| `$.profiles.water.settlement.north` | number | `1.0` |
| `$.profiles.water.settlement.south` | number | `1.0` |
| `$.profiles.water.settlement.minimum` | number | `0.0` |
| `$.profiles.water.pasture` | object | — |
| `$.profiles.water.pasture.initial` | number | `14.0` |
| `$.profiles.water.pasture.capacity` | number | `100.0` |
| `$.profiles.water.pasture.permeability` | number | `1.0` |
| `$.profiles.water.pasture.generation` | number | `0.04` |
| `$.profiles.water.pasture.flat` | number | `0.0` |
| `$.profiles.water.pasture.decay` | number | `0.002` |
| `$.profiles.water.pasture.east` | number | `1.0` |
| `$.profiles.water.pasture.west` | number | `1.0` |
| `$.profiles.water.pasture.north` | number | `1.0` |
| `$.profiles.water.pasture.south` | number | `1.0` |
| `$.profiles.water.pasture.minimum` | number | `0.0` |
| `$.profiles.water.meadow` | object | — |
| `$.profiles.water.meadow.initial` | number | `14.0` |
| `$.profiles.water.meadow.capacity` | number | `100.0` |
| `$.profiles.water.meadow.permeability` | number | `1.0` |
| `$.profiles.water.meadow.generation` | number | `0.04` |
| `$.profiles.water.meadow.flat` | number | `0.0` |
| `$.profiles.water.meadow.decay` | number | `0.002` |
| `$.profiles.water.meadow.east` | number | `1.0` |
| `$.profiles.water.meadow.west` | number | `1.0` |
| `$.profiles.water.meadow.north` | number | `1.0` |
| `$.profiles.water.meadow.south` | number | `1.0` |
| `$.profiles.water.meadow.minimum` | number | `0.0` |
| `$.profiles.water.field` | object | — |
| `$.profiles.water.field.initial` | number | `14.0` |
| `$.profiles.water.field.capacity` | number | `100.0` |
| `$.profiles.water.field.permeability` | number | `1.0` |
| `$.profiles.water.field.generation` | number | `0.04` |
| `$.profiles.water.field.flat` | number | `0.0` |
| `$.profiles.water.field.decay` | number | `0.002` |
| `$.profiles.water.field.east` | number | `1.0` |
| `$.profiles.water.field.west` | number | `1.0` |
| `$.profiles.water.field.north` | number | `1.0` |
| `$.profiles.water.field.south` | number | `1.0` |
| `$.profiles.water.field.minimum` | number | `0.0` |
| `$.profiles.wood` | object | — |
| `$.profiles.wood.road` | object | — |
| `$.profiles.wood.road.initial` | number | `7.0` |
| `$.profiles.wood.road.capacity` | number | `70.0` |
| `$.profiles.wood.road.permeability` | number | `5.0` |
| `$.profiles.wood.road.generation` | number | `0.0` |
| `$.profiles.wood.road.flat` | number | `0.0` |
| `$.profiles.wood.road.decay` | number | `0.0002` |
| `$.profiles.wood.road.east` | number | `1.0` |
| `$.profiles.wood.road.west` | number | `1.0` |
| `$.profiles.wood.road.north` | number | `1.0` |
| `$.profiles.wood.road.south` | number | `1.0` |
| `$.profiles.wood.road.minimum` | number | `0.0` |
| `$.profiles.wood.forest` | object | — |
| `$.profiles.wood.forest.initial` | number | `55.0` |
| `$.profiles.wood.forest.capacity` | number | `100.0` |
| `$.profiles.wood.forest.permeability` | number | `0.4` |
| `$.profiles.wood.forest.generation` | number | `1.0` |
| `$.profiles.wood.forest.flat` | number | `0.0` |
| `$.profiles.wood.forest.decay` | number | `0.0002` |
| `$.profiles.wood.forest.east` | number | `1.0` |
| `$.profiles.wood.forest.west` | number | `1.0` |
| `$.profiles.wood.forest.north` | number | `1.0` |
| `$.profiles.wood.forest.south` | number | `1.0` |
| `$.profiles.wood.forest.minimum` | number | `0.0` |
| `$.profiles.wood.mountain` | object | — |
| `$.profiles.wood.mountain.initial` | number | `7.0` |
| `$.profiles.wood.mountain.capacity` | number | `150.0` |
| `$.profiles.wood.mountain.permeability` | number | `0.15` |
| `$.profiles.wood.mountain.generation` | number | `0.02` |
| `$.profiles.wood.mountain.flat` | number | `0.0` |
| `$.profiles.wood.mountain.decay` | number | `0.0002` |
| `$.profiles.wood.mountain.east` | number | `1.0` |
| `$.profiles.wood.mountain.west` | number | `1.0` |
| `$.profiles.wood.mountain.north` | number | `1.0` |
| `$.profiles.wood.mountain.south` | number | `1.0` |
| `$.profiles.wood.mountain.minimum` | number | `0.0` |
| `$.profiles.wood.river` | object | — |
| `$.profiles.wood.river.initial` | number | `7.0` |
| `$.profiles.wood.river.capacity` | number | `100.0` |
| `$.profiles.wood.river.permeability` | number | `0.0` |
| `$.profiles.wood.river.generation` | number | `0.0` |
| `$.profiles.wood.river.flat` | number | `0.0` |
| `$.profiles.wood.river.decay` | number | `0.0002` |
| `$.profiles.wood.river.east` | number | `1.0` |
| `$.profiles.wood.river.west` | number | `1.0` |
| `$.profiles.wood.river.north` | number | `1.0` |
| `$.profiles.wood.river.south` | number | `1.0` |
| `$.profiles.wood.river.minimum` | number | `0.0` |
| `$.profiles.wood.bridge` | object | — |
| `$.profiles.wood.bridge.initial` | number | `7.0` |
| `$.profiles.wood.bridge.capacity` | number | `70.0` |
| `$.profiles.wood.bridge.permeability` | number | `5.0` |
| `$.profiles.wood.bridge.generation` | number | `0.0` |
| `$.profiles.wood.bridge.flat` | number | `0.0` |
| `$.profiles.wood.bridge.decay` | number | `0.0002` |
| `$.profiles.wood.bridge.east` | number | `1.0` |
| `$.profiles.wood.bridge.west` | number | `1.0` |
| `$.profiles.wood.bridge.north` | number | `1.0` |
| `$.profiles.wood.bridge.south` | number | `1.0` |
| `$.profiles.wood.bridge.minimum` | number | `0.0` |
| `$.profiles.wood.swamp` | object | — |
| `$.profiles.wood.swamp.initial` | number | `7.0` |
| `$.profiles.wood.swamp.capacity` | number | `110.0` |
| `$.profiles.wood.swamp.permeability` | number | `0.05` |
| `$.profiles.wood.swamp.generation` | number | `0.10000000000000002` |
| `$.profiles.wood.swamp.flat` | number | `0.0` |
| `$.profiles.wood.swamp.decay` | number | `0.0002` |
| `$.profiles.wood.swamp.east` | number | `1.0` |
| `$.profiles.wood.swamp.west` | number | `1.0` |
| `$.profiles.wood.swamp.north` | number | `1.0` |
| `$.profiles.wood.swamp.south` | number | `1.0` |
| `$.profiles.wood.swamp.minimum` | number | `0.0` |
| `$.profiles.wood.settlement` | object | — |
| `$.profiles.wood.settlement.initial` | number | `55.0` |
| `$.profiles.wood.settlement.capacity` | number | `400.0` |
| `$.profiles.wood.settlement.permeability` | number | `1.0` |
| `$.profiles.wood.settlement.generation` | number | `0.02` |
| `$.profiles.wood.settlement.flat` | number | `0.0` |
| `$.profiles.wood.settlement.decay` | number | `0.0002` |
| `$.profiles.wood.settlement.east` | number | `1.0` |
| `$.profiles.wood.settlement.west` | number | `1.0` |
| `$.profiles.wood.settlement.north` | number | `1.0` |
| `$.profiles.wood.settlement.south` | number | `1.0` |
| `$.profiles.wood.settlement.minimum` | number | `0.0` |
| `$.profiles.wood.pasture` | object | — |
| `$.profiles.wood.pasture.initial` | number | `7.0` |
| `$.profiles.wood.pasture.capacity` | number | `100.0` |
| `$.profiles.wood.pasture.permeability` | number | `1.0` |
| `$.profiles.wood.pasture.generation` | number | `0.02` |
| `$.profiles.wood.pasture.flat` | number | `0.0` |
| `$.profiles.wood.pasture.decay` | number | `0.0002` |
| `$.profiles.wood.pasture.east` | number | `1.0` |
| `$.profiles.wood.pasture.west` | number | `1.0` |
| `$.profiles.wood.pasture.north` | number | `1.0` |
| `$.profiles.wood.pasture.south` | number | `1.0` |
| `$.profiles.wood.pasture.minimum` | number | `0.0` |
| `$.profiles.wood.meadow` | object | — |
| `$.profiles.wood.meadow.initial` | number | `7.0` |
| `$.profiles.wood.meadow.capacity` | number | `100.0` |
| `$.profiles.wood.meadow.permeability` | number | `1.0` |
| `$.profiles.wood.meadow.generation` | number | `0.02` |
| `$.profiles.wood.meadow.flat` | number | `0.0` |
| `$.profiles.wood.meadow.decay` | number | `0.0002` |
| `$.profiles.wood.meadow.east` | number | `1.0` |
| `$.profiles.wood.meadow.west` | number | `1.0` |
| `$.profiles.wood.meadow.north` | number | `1.0` |
| `$.profiles.wood.meadow.south` | number | `1.0` |
| `$.profiles.wood.meadow.minimum` | number | `0.0` |
| `$.profiles.wood.field` | object | — |
| `$.profiles.wood.field.initial` | number | `7.0` |
| `$.profiles.wood.field.capacity` | number | `100.0` |
| `$.profiles.wood.field.permeability` | number | `1.0` |
| `$.profiles.wood.field.generation` | number | `0.02` |
| `$.profiles.wood.field.flat` | number | `0.0` |
| `$.profiles.wood.field.decay` | number | `0.0002` |
| `$.profiles.wood.field.east` | number | `1.0` |
| `$.profiles.wood.field.west` | number | `1.0` |
| `$.profiles.wood.field.north` | number | `1.0` |
| `$.profiles.wood.field.south` | number | `1.0` |
| `$.profiles.wood.field.minimum` | number | `0.0` |
| `$.profiles.goods` | object | — |
| `$.profiles.goods.road` | object | — |
| `$.profiles.goods.road.initial` | number | `0.0` |
| `$.profiles.goods.road.capacity` | number | `70.0` |
| `$.profiles.goods.road.permeability` | number | `5.0` |
| `$.profiles.goods.road.generation` | number | `0.0` |
| `$.profiles.goods.road.flat` | number | `0.0` |
| `$.profiles.goods.road.decay` | number | `0.0001` |
| `$.profiles.goods.road.east` | number | `1.0` |
| `$.profiles.goods.road.west` | number | `1.0` |
| `$.profiles.goods.road.north` | number | `1.0` |
| `$.profiles.goods.road.south` | number | `1.0` |
| `$.profiles.goods.road.minimum` | number | `0.0` |
| `$.profiles.goods.forest` | object | — |
| `$.profiles.goods.forest.initial` | number | `0.0` |
| `$.profiles.goods.forest.capacity` | number | `100.0` |
| `$.profiles.goods.forest.permeability` | number | `0.4` |
| `$.profiles.goods.forest.generation` | number | `0.0` |
| `$.profiles.goods.forest.flat` | number | `0.0` |
| `$.profiles.goods.forest.decay` | number | `0.0001` |
| `$.profiles.goods.forest.east` | number | `1.0` |
| `$.profiles.goods.forest.west` | number | `1.0` |
| `$.profiles.goods.forest.north` | number | `1.0` |
| `$.profiles.goods.forest.south` | number | `1.0` |
| `$.profiles.goods.forest.minimum` | number | `0.0` |
| `$.profiles.goods.mountain` | object | — |
| `$.profiles.goods.mountain.initial` | number | `0.0` |
| `$.profiles.goods.mountain.capacity` | number | `150.0` |
| `$.profiles.goods.mountain.permeability` | number | `0.15` |
| `$.profiles.goods.mountain.generation` | number | `0.0` |
| `$.profiles.goods.mountain.flat` | number | `0.0` |
| `$.profiles.goods.mountain.decay` | number | `0.0001` |
| `$.profiles.goods.mountain.east` | number | `1.0` |
| `$.profiles.goods.mountain.west` | number | `1.0` |
| `$.profiles.goods.mountain.north` | number | `1.0` |
| `$.profiles.goods.mountain.south` | number | `1.0` |
| `$.profiles.goods.mountain.minimum` | number | `0.0` |
| `$.profiles.goods.river` | object | — |
| `$.profiles.goods.river.initial` | number | `0.0` |
| `$.profiles.goods.river.capacity` | number | `100.0` |
| `$.profiles.goods.river.permeability` | number | `0.0` |
| `$.profiles.goods.river.generation` | number | `0.0` |
| `$.profiles.goods.river.flat` | number | `0.0` |
| `$.profiles.goods.river.decay` | number | `0.0001` |
| `$.profiles.goods.river.east` | number | `1.0` |
| `$.profiles.goods.river.west` | number | `1.0` |
| `$.profiles.goods.river.north` | number | `1.0` |
| `$.profiles.goods.river.south` | number | `1.0` |
| `$.profiles.goods.river.minimum` | number | `0.0` |
| `$.profiles.goods.bridge` | object | — |
| `$.profiles.goods.bridge.initial` | number | `0.0` |
| `$.profiles.goods.bridge.capacity` | number | `70.0` |
| `$.profiles.goods.bridge.permeability` | number | `5.0` |
| `$.profiles.goods.bridge.generation` | number | `0.0` |
| `$.profiles.goods.bridge.flat` | number | `0.0` |
| `$.profiles.goods.bridge.decay` | number | `0.0001` |
| `$.profiles.goods.bridge.east` | number | `1.0` |
| `$.profiles.goods.bridge.west` | number | `1.0` |
| `$.profiles.goods.bridge.north` | number | `1.0` |
| `$.profiles.goods.bridge.south` | number | `1.0` |
| `$.profiles.goods.bridge.minimum` | number | `0.0` |
| `$.profiles.goods.swamp` | object | — |
| `$.profiles.goods.swamp.initial` | number | `0.0` |
| `$.profiles.goods.swamp.capacity` | number | `110.0` |
| `$.profiles.goods.swamp.permeability` | number | `0.05` |
| `$.profiles.goods.swamp.generation` | number | `0.0` |
| `$.profiles.goods.swamp.flat` | number | `0.0` |
| `$.profiles.goods.swamp.decay` | number | `0.0001` |
| `$.profiles.goods.swamp.east` | number | `1.0` |
| `$.profiles.goods.swamp.west` | number | `1.0` |
| `$.profiles.goods.swamp.north` | number | `1.0` |
| `$.profiles.goods.swamp.south` | number | `1.0` |
| `$.profiles.goods.swamp.minimum` | number | `0.0` |
| `$.profiles.goods.settlement` | object | — |
| `$.profiles.goods.settlement.initial` | number | `30.0` |
| `$.profiles.goods.settlement.capacity` | number | `400.0` |
| `$.profiles.goods.settlement.permeability` | number | `1.0` |
| `$.profiles.goods.settlement.generation` | number | `0.0` |
| `$.profiles.goods.settlement.flat` | number | `0.0` |
| `$.profiles.goods.settlement.decay` | number | `0.0001` |
| `$.profiles.goods.settlement.east` | number | `1.0` |
| `$.profiles.goods.settlement.west` | number | `1.0` |
| `$.profiles.goods.settlement.north` | number | `1.0` |
| `$.profiles.goods.settlement.south` | number | `1.0` |
| `$.profiles.goods.settlement.minimum` | number | `0.0` |
| `$.profiles.goods.pasture` | object | — |
| `$.profiles.goods.pasture.initial` | number | `0.0` |
| `$.profiles.goods.pasture.capacity` | number | `100.0` |
| `$.profiles.goods.pasture.permeability` | number | `1.0` |
| `$.profiles.goods.pasture.generation` | number | `0.0` |
| `$.profiles.goods.pasture.flat` | number | `0.0` |
| `$.profiles.goods.pasture.decay` | number | `0.0001` |
| `$.profiles.goods.pasture.east` | number | `1.0` |
| `$.profiles.goods.pasture.west` | number | `1.0` |
| `$.profiles.goods.pasture.north` | number | `1.0` |
| `$.profiles.goods.pasture.south` | number | `1.0` |
| `$.profiles.goods.pasture.minimum` | number | `0.0` |
| `$.profiles.goods.meadow` | object | — |
| `$.profiles.goods.meadow.initial` | number | `0.0` |
| `$.profiles.goods.meadow.capacity` | number | `100.0` |
| `$.profiles.goods.meadow.permeability` | number | `1.0` |
| `$.profiles.goods.meadow.generation` | number | `0.0` |
| `$.profiles.goods.meadow.flat` | number | `0.0` |
| `$.profiles.goods.meadow.decay` | number | `0.0001` |
| `$.profiles.goods.meadow.east` | number | `1.0` |
| `$.profiles.goods.meadow.west` | number | `1.0` |
| `$.profiles.goods.meadow.north` | number | `1.0` |
| `$.profiles.goods.meadow.south` | number | `1.0` |
| `$.profiles.goods.meadow.minimum` | number | `0.0` |
| `$.profiles.goods.field` | object | — |
| `$.profiles.goods.field.initial` | number | `0.0` |
| `$.profiles.goods.field.capacity` | number | `100.0` |
| `$.profiles.goods.field.permeability` | number | `1.0` |
| `$.profiles.goods.field.generation` | number | `0.0` |
| `$.profiles.goods.field.flat` | number | `0.0` |
| `$.profiles.goods.field.decay` | number | `0.0001` |
| `$.profiles.goods.field.east` | number | `1.0` |
| `$.profiles.goods.field.west` | number | `1.0` |
| `$.profiles.goods.field.north` | number | `1.0` |
| `$.profiles.goods.field.south` | number | `1.0` |
| `$.profiles.goods.field.minimum` | number | `0.0` |

### `Engine/Models/Resources/Data/Presets/Terrain/InfluenceDemo.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"InfluenceDemo"` |
| `$.name` | string | `"Поля впливу · демонстраційний"` |
| `$.description` | string | `"Experimental NG parameters, not an imported EL influence balance"` |
| `$.terrainIds` | array | `len=10` |
| `$.terrainIds[]` | string | `"road"`, `"forest"`, `"mountain"` |
| `$.resourceIds` | array | `len=3` |
| `$.resourceIds[]` | string | `"influence_a"`, `"influence_b"`, `"influence_neutral"` |
| `$.profiles` | object | — |
| `$.profiles.influence_a` | object | — |
| `$.profiles.influence_a.road` | object | — |
| `$.profiles.influence_a.road.capacity` | integer | `100` |
| `$.profiles.influence_a.road.permeability` | integer | `1` |
| `$.profiles.influence_a.road.generation` | integer | `0` |
| `$.profiles.influence_a.road.flat` | integer | `0` |
| `$.profiles.influence_a.road.decay` | number | `0.01` |
| `$.profiles.influence_a.road.east` | integer | `1` |
| `$.profiles.influence_a.road.west` | integer | `1` |
| `$.profiles.influence_a.road.north` | integer | `1` |
| `$.profiles.influence_a.road.south` | integer | `1` |
| `$.profiles.influence_a.road.minimum` | integer | `0` |
| `$.profiles.influence_a.road.initial` | integer | `0` |
| `$.profiles.influence_a.forest` | object | — |
| `$.profiles.influence_a.forest.capacity` | integer | `100` |
| `$.profiles.influence_a.forest.permeability` | number | `0.48` |
| `$.profiles.influence_a.forest.generation` | integer | `0` |
| `$.profiles.influence_a.forest.flat` | integer | `0` |
| `$.profiles.influence_a.forest.decay` | number | `0.01` |
| `$.profiles.influence_a.forest.east` | integer | `1` |
| `$.profiles.influence_a.forest.west` | integer | `1` |
| `$.profiles.influence_a.forest.north` | integer | `1` |
| `$.profiles.influence_a.forest.south` | integer | `1` |
| `$.profiles.influence_a.forest.minimum` | integer | `0` |
| `$.profiles.influence_a.forest.initial` | integer | `0` |
| `$.profiles.influence_a.mountain` | object | — |
| `$.profiles.influence_a.mountain.capacity` | integer | `100` |
| `$.profiles.influence_a.mountain.permeability` | number | `0.22` |
| `$.profiles.influence_a.mountain.generation` | integer | `0` |
| `$.profiles.influence_a.mountain.flat` | integer | `0` |
| `$.profiles.influence_a.mountain.decay` | number | `0.01` |
| `$.profiles.influence_a.mountain.east` | integer | `1` |
| `$.profiles.influence_a.mountain.west` | integer | `1` |
| `$.profiles.influence_a.mountain.north` | integer | `1` |
| `$.profiles.influence_a.mountain.south` | integer | `1` |
| `$.profiles.influence_a.mountain.minimum` | integer | `0` |
| `$.profiles.influence_a.mountain.initial` | integer | `0` |
| `$.profiles.influence_a.river` | object | — |
| `$.profiles.influence_a.river.capacity` | integer | `100` |
| `$.profiles.influence_a.river.permeability` | integer | `0` |
| `$.profiles.influence_a.river.generation` | integer | `0` |
| `$.profiles.influence_a.river.flat` | integer | `0` |
| `$.profiles.influence_a.river.decay` | number | `0.01` |
| `$.profiles.influence_a.river.east` | integer | `1` |
| `$.profiles.influence_a.river.west` | integer | `1` |
| `$.profiles.influence_a.river.north` | integer | `1` |
| `$.profiles.influence_a.river.south` | integer | `1` |
| `$.profiles.influence_a.river.minimum` | integer | `0` |
| `$.profiles.influence_a.river.initial` | integer | `0` |
| `$.profiles.influence_a.bridge` | object | — |
| `$.profiles.influence_a.bridge.capacity` | integer | `100` |
| `$.profiles.influence_a.bridge.permeability` | integer | `1` |
| `$.profiles.influence_a.bridge.generation` | integer | `0` |
| `$.profiles.influence_a.bridge.flat` | integer | `0` |
| `$.profiles.influence_a.bridge.decay` | number | `0.01` |
| `$.profiles.influence_a.bridge.east` | integer | `1` |
| `$.profiles.influence_a.bridge.west` | integer | `1` |
| `$.profiles.influence_a.bridge.north` | integer | `1` |
| `$.profiles.influence_a.bridge.south` | integer | `1` |
| `$.profiles.influence_a.bridge.minimum` | integer | `0` |
| `$.profiles.influence_a.bridge.initial` | integer | `0` |
| `$.profiles.influence_a.swamp` | object | — |
| `$.profiles.influence_a.swamp.capacity` | integer | `100` |
| `$.profiles.influence_a.swamp.permeability` | number | `0.2` |
| `$.profiles.influence_a.swamp.generation` | integer | `0` |
| `$.profiles.influence_a.swamp.flat` | integer | `0` |
| `$.profiles.influence_a.swamp.decay` | number | `0.01` |
| `$.profiles.influence_a.swamp.east` | integer | `1` |
| `$.profiles.influence_a.swamp.west` | integer | `1` |
| `$.profiles.influence_a.swamp.north` | integer | `1` |
| `$.profiles.influence_a.swamp.south` | integer | `1` |
| `$.profiles.influence_a.swamp.minimum` | integer | `0` |
| `$.profiles.influence_a.swamp.initial` | integer | `0` |
| `$.profiles.influence_a.settlement` | object | — |
| `$.profiles.influence_a.settlement.capacity` | integer | `100` |
| `$.profiles.influence_a.settlement.permeability` | integer | `1` |
| `$.profiles.influence_a.settlement.generation` | integer | `0` |
| `$.profiles.influence_a.settlement.flat` | integer | `0` |
| `$.profiles.influence_a.settlement.decay` | number | `0.01` |
| `$.profiles.influence_a.settlement.east` | integer | `1` |
| `$.profiles.influence_a.settlement.west` | integer | `1` |
| `$.profiles.influence_a.settlement.north` | integer | `1` |
| `$.profiles.influence_a.settlement.south` | integer | `1` |
| `$.profiles.influence_a.settlement.minimum` | integer | `0` |
| `$.profiles.influence_a.settlement.initial` | integer | `0` |
| `$.profiles.influence_a.pasture` | object | — |
| `$.profiles.influence_a.pasture.capacity` | integer | `100` |
| `$.profiles.influence_a.pasture.permeability` | number | `0.85` |
| `$.profiles.influence_a.pasture.generation` | integer | `0` |
| `$.profiles.influence_a.pasture.flat` | integer | `0` |
| `$.profiles.influence_a.pasture.decay` | number | `0.01` |
| `$.profiles.influence_a.pasture.east` | integer | `1` |
| `$.profiles.influence_a.pasture.west` | integer | `1` |
| `$.profiles.influence_a.pasture.north` | integer | `1` |
| `$.profiles.influence_a.pasture.south` | integer | `1` |
| `$.profiles.influence_a.pasture.minimum` | integer | `0` |
| `$.profiles.influence_a.pasture.initial` | integer | `0` |
| `$.profiles.influence_a.meadow` | object | — |
| `$.profiles.influence_a.meadow.capacity` | integer | `100` |
| `$.profiles.influence_a.meadow.permeability` | number | `0.8` |
| `$.profiles.influence_a.meadow.generation` | integer | `0` |
| `$.profiles.influence_a.meadow.flat` | integer | `0` |
| `$.profiles.influence_a.meadow.decay` | number | `0.01` |
| `$.profiles.influence_a.meadow.east` | integer | `1` |
| `$.profiles.influence_a.meadow.west` | integer | `1` |
| `$.profiles.influence_a.meadow.north` | integer | `1` |
| `$.profiles.influence_a.meadow.south` | integer | `1` |
| `$.profiles.influence_a.meadow.minimum` | integer | `0` |
| `$.profiles.influence_a.meadow.initial` | integer | `0` |
| `$.profiles.influence_a.field` | object | — |
| `$.profiles.influence_a.field.capacity` | integer | `100` |
| `$.profiles.influence_a.field.permeability` | number | `0.95` |
| `$.profiles.influence_a.field.generation` | integer | `0` |
| `$.profiles.influence_a.field.flat` | integer | `0` |
| `$.profiles.influence_a.field.decay` | number | `0.01` |
| `$.profiles.influence_a.field.east` | integer | `1` |
| `$.profiles.influence_a.field.west` | integer | `1` |
| `$.profiles.influence_a.field.north` | integer | `1` |
| `$.profiles.influence_a.field.south` | integer | `1` |
| `$.profiles.influence_a.field.minimum` | integer | `0` |
| `$.profiles.influence_a.field.initial` | integer | `0` |
| `$.profiles.influence_b` | object | — |
| `$.profiles.influence_b.road` | object | — |
| `$.profiles.influence_b.road.capacity` | integer | `100` |
| `$.profiles.influence_b.road.permeability` | integer | `1` |
| `$.profiles.influence_b.road.generation` | integer | `0` |
| `$.profiles.influence_b.road.flat` | integer | `0` |
| `$.profiles.influence_b.road.decay` | number | `0.01` |
| `$.profiles.influence_b.road.east` | integer | `1` |
| `$.profiles.influence_b.road.west` | integer | `1` |
| `$.profiles.influence_b.road.north` | integer | `1` |
| `$.profiles.influence_b.road.south` | integer | `1` |
| `$.profiles.influence_b.road.minimum` | integer | `0` |
| `$.profiles.influence_b.road.initial` | integer | `0` |
| `$.profiles.influence_b.forest` | object | — |
| `$.profiles.influence_b.forest.capacity` | integer | `100` |
| `$.profiles.influence_b.forest.permeability` | number | `0.48` |
| `$.profiles.influence_b.forest.generation` | integer | `0` |
| `$.profiles.influence_b.forest.flat` | integer | `0` |
| `$.profiles.influence_b.forest.decay` | number | `0.01` |
| `$.profiles.influence_b.forest.east` | integer | `1` |
| `$.profiles.influence_b.forest.west` | integer | `1` |
| `$.profiles.influence_b.forest.north` | integer | `1` |
| `$.profiles.influence_b.forest.south` | integer | `1` |
| `$.profiles.influence_b.forest.minimum` | integer | `0` |
| `$.profiles.influence_b.forest.initial` | integer | `0` |
| `$.profiles.influence_b.mountain` | object | — |
| `$.profiles.influence_b.mountain.capacity` | integer | `100` |
| `$.profiles.influence_b.mountain.permeability` | number | `0.22` |
| `$.profiles.influence_b.mountain.generation` | integer | `0` |
| `$.profiles.influence_b.mountain.flat` | integer | `0` |
| `$.profiles.influence_b.mountain.decay` | number | `0.01` |
| `$.profiles.influence_b.mountain.east` | integer | `1` |
| `$.profiles.influence_b.mountain.west` | integer | `1` |
| `$.profiles.influence_b.mountain.north` | integer | `1` |
| `$.profiles.influence_b.mountain.south` | integer | `1` |
| `$.profiles.influence_b.mountain.minimum` | integer | `0` |
| `$.profiles.influence_b.mountain.initial` | integer | `0` |
| `$.profiles.influence_b.river` | object | — |
| `$.profiles.influence_b.river.capacity` | integer | `100` |
| `$.profiles.influence_b.river.permeability` | integer | `0` |
| `$.profiles.influence_b.river.generation` | integer | `0` |
| `$.profiles.influence_b.river.flat` | integer | `0` |
| `$.profiles.influence_b.river.decay` | number | `0.01` |
| `$.profiles.influence_b.river.east` | integer | `1` |
| `$.profiles.influence_b.river.west` | integer | `1` |
| `$.profiles.influence_b.river.north` | integer | `1` |
| `$.profiles.influence_b.river.south` | integer | `1` |
| `$.profiles.influence_b.river.minimum` | integer | `0` |
| `$.profiles.influence_b.river.initial` | integer | `0` |
| `$.profiles.influence_b.bridge` | object | — |
| `$.profiles.influence_b.bridge.capacity` | integer | `100` |
| `$.profiles.influence_b.bridge.permeability` | integer | `1` |
| `$.profiles.influence_b.bridge.generation` | integer | `0` |
| `$.profiles.influence_b.bridge.flat` | integer | `0` |
| `$.profiles.influence_b.bridge.decay` | number | `0.01` |
| `$.profiles.influence_b.bridge.east` | integer | `1` |
| `$.profiles.influence_b.bridge.west` | integer | `1` |
| `$.profiles.influence_b.bridge.north` | integer | `1` |
| `$.profiles.influence_b.bridge.south` | integer | `1` |
| `$.profiles.influence_b.bridge.minimum` | integer | `0` |
| `$.profiles.influence_b.bridge.initial` | integer | `0` |
| `$.profiles.influence_b.swamp` | object | — |
| `$.profiles.influence_b.swamp.capacity` | integer | `100` |
| `$.profiles.influence_b.swamp.permeability` | number | `0.2` |
| `$.profiles.influence_b.swamp.generation` | integer | `0` |
| `$.profiles.influence_b.swamp.flat` | integer | `0` |
| `$.profiles.influence_b.swamp.decay` | number | `0.01` |
| `$.profiles.influence_b.swamp.east` | integer | `1` |
| `$.profiles.influence_b.swamp.west` | integer | `1` |
| `$.profiles.influence_b.swamp.north` | integer | `1` |
| `$.profiles.influence_b.swamp.south` | integer | `1` |
| `$.profiles.influence_b.swamp.minimum` | integer | `0` |
| `$.profiles.influence_b.swamp.initial` | integer | `0` |
| `$.profiles.influence_b.settlement` | object | — |
| `$.profiles.influence_b.settlement.capacity` | integer | `100` |
| `$.profiles.influence_b.settlement.permeability` | integer | `1` |
| `$.profiles.influence_b.settlement.generation` | integer | `0` |
| `$.profiles.influence_b.settlement.flat` | integer | `0` |
| `$.profiles.influence_b.settlement.decay` | number | `0.01` |
| `$.profiles.influence_b.settlement.east` | integer | `1` |
| `$.profiles.influence_b.settlement.west` | integer | `1` |
| `$.profiles.influence_b.settlement.north` | integer | `1` |
| `$.profiles.influence_b.settlement.south` | integer | `1` |
| `$.profiles.influence_b.settlement.minimum` | integer | `0` |
| `$.profiles.influence_b.settlement.initial` | integer | `0` |
| `$.profiles.influence_b.pasture` | object | — |
| `$.profiles.influence_b.pasture.capacity` | integer | `100` |
| `$.profiles.influence_b.pasture.permeability` | number | `0.85` |
| `$.profiles.influence_b.pasture.generation` | integer | `0` |
| `$.profiles.influence_b.pasture.flat` | integer | `0` |
| `$.profiles.influence_b.pasture.decay` | number | `0.01` |
| `$.profiles.influence_b.pasture.east` | integer | `1` |
| `$.profiles.influence_b.pasture.west` | integer | `1` |
| `$.profiles.influence_b.pasture.north` | integer | `1` |
| `$.profiles.influence_b.pasture.south` | integer | `1` |
| `$.profiles.influence_b.pasture.minimum` | integer | `0` |
| `$.profiles.influence_b.pasture.initial` | integer | `0` |
| `$.profiles.influence_b.meadow` | object | — |
| `$.profiles.influence_b.meadow.capacity` | integer | `100` |
| `$.profiles.influence_b.meadow.permeability` | number | `0.8` |
| `$.profiles.influence_b.meadow.generation` | integer | `0` |
| `$.profiles.influence_b.meadow.flat` | integer | `0` |
| `$.profiles.influence_b.meadow.decay` | number | `0.01` |
| `$.profiles.influence_b.meadow.east` | integer | `1` |
| `$.profiles.influence_b.meadow.west` | integer | `1` |
| `$.profiles.influence_b.meadow.north` | integer | `1` |
| `$.profiles.influence_b.meadow.south` | integer | `1` |
| `$.profiles.influence_b.meadow.minimum` | integer | `0` |
| `$.profiles.influence_b.meadow.initial` | integer | `0` |
| `$.profiles.influence_b.field` | object | — |
| `$.profiles.influence_b.field.capacity` | integer | `100` |
| `$.profiles.influence_b.field.permeability` | number | `0.95` |
| `$.profiles.influence_b.field.generation` | integer | `0` |
| `$.profiles.influence_b.field.flat` | integer | `0` |
| `$.profiles.influence_b.field.decay` | number | `0.01` |
| `$.profiles.influence_b.field.east` | integer | `1` |
| `$.profiles.influence_b.field.west` | integer | `1` |
| `$.profiles.influence_b.field.north` | integer | `1` |
| `$.profiles.influence_b.field.south` | integer | `1` |
| `$.profiles.influence_b.field.minimum` | integer | `0` |
| `$.profiles.influence_b.field.initial` | integer | `0` |
| `$.profiles.influence_neutral` | object | — |
| `$.profiles.influence_neutral.road` | object | — |
| `$.profiles.influence_neutral.road.capacity` | integer | `100` |
| `$.profiles.influence_neutral.road.permeability` | integer | `1` |
| `$.profiles.influence_neutral.road.generation` | number | `0.003` |
| `$.profiles.influence_neutral.road.flat` | integer | `0` |
| `$.profiles.influence_neutral.road.decay` | number | `0.01` |
| `$.profiles.influence_neutral.road.east` | integer | `1` |
| `$.profiles.influence_neutral.road.west` | integer | `1` |
| `$.profiles.influence_neutral.road.north` | integer | `1` |
| `$.profiles.influence_neutral.road.south` | integer | `1` |
| `$.profiles.influence_neutral.road.minimum` | integer | `0` |
| `$.profiles.influence_neutral.road.initial` | integer | `30` |
| `$.profiles.influence_neutral.forest` | object | — |
| `$.profiles.influence_neutral.forest.capacity` | integer | `100` |
| `$.profiles.influence_neutral.forest.permeability` | number | `0.48` |
| `$.profiles.influence_neutral.forest.generation` | number | `0.25` |
| `$.profiles.influence_neutral.forest.flat` | integer | `0` |
| `$.profiles.influence_neutral.forest.decay` | number | `0.01` |
| `$.profiles.influence_neutral.forest.east` | integer | `1` |
| `$.profiles.influence_neutral.forest.west` | integer | `1` |
| `$.profiles.influence_neutral.forest.north` | integer | `1` |
| `$.profiles.influence_neutral.forest.south` | integer | `1` |
| `$.profiles.influence_neutral.forest.minimum` | integer | `0` |
| `$.profiles.influence_neutral.forest.initial` | integer | `30` |
| `$.profiles.influence_neutral.mountain` | object | — |
| `$.profiles.influence_neutral.mountain.capacity` | integer | `100` |
| `$.profiles.influence_neutral.mountain.permeability` | number | `0.22` |
| `$.profiles.influence_neutral.mountain.generation` | number | `0.4` |
| `$.profiles.influence_neutral.mountain.flat` | integer | `0` |
| `$.profiles.influence_neutral.mountain.decay` | number | `0.01` |
| `$.profiles.influence_neutral.mountain.east` | integer | `1` |
| `$.profiles.influence_neutral.mountain.west` | integer | `1` |
| `$.profiles.influence_neutral.mountain.north` | integer | `1` |
| `$.profiles.influence_neutral.mountain.south` | integer | `1` |
| `$.profiles.influence_neutral.mountain.minimum` | integer | `0` |
| `$.profiles.influence_neutral.mountain.initial` | integer | `30` |
| `$.profiles.influence_neutral.river` | object | — |
| `$.profiles.influence_neutral.river.capacity` | integer | `100` |
| `$.profiles.influence_neutral.river.permeability` | integer | `0` |
| `$.profiles.influence_neutral.river.generation` | number | `0.01` |
| `$.profiles.influence_neutral.river.flat` | integer | `0` |
| `$.profiles.influence_neutral.river.decay` | number | `0.01` |
| `$.profiles.influence_neutral.river.east` | integer | `1` |
| `$.profiles.influence_neutral.river.west` | integer | `1` |
| `$.profiles.influence_neutral.river.north` | integer | `1` |
| `$.profiles.influence_neutral.river.south` | integer | `1` |
| `$.profiles.influence_neutral.river.minimum` | integer | `0` |
| `$.profiles.influence_neutral.river.initial` | integer | `30` |
| `$.profiles.influence_neutral.bridge` | object | — |
| `$.profiles.influence_neutral.bridge.capacity` | integer | `100` |
| `$.profiles.influence_neutral.bridge.permeability` | integer | `1` |
| `$.profiles.influence_neutral.bridge.generation` | number | `0.002` |
| `$.profiles.influence_neutral.bridge.flat` | integer | `0` |
| `$.profiles.influence_neutral.bridge.decay` | number | `0.01` |
| `$.profiles.influence_neutral.bridge.east` | integer | `1` |
| `$.profiles.influence_neutral.bridge.west` | integer | `1` |
| `$.profiles.influence_neutral.bridge.north` | integer | `1` |
| `$.profiles.influence_neutral.bridge.south` | integer | `1` |
| `$.profiles.influence_neutral.bridge.minimum` | integer | `0` |
| `$.profiles.influence_neutral.bridge.initial` | integer | `30` |
| `$.profiles.influence_neutral.swamp` | object | — |
| `$.profiles.influence_neutral.swamp.capacity` | integer | `100` |
| `$.profiles.influence_neutral.swamp.permeability` | number | `0.2` |
| `$.profiles.influence_neutral.swamp.generation` | number | `0.4` |
| `$.profiles.influence_neutral.swamp.flat` | integer | `0` |
| `$.profiles.influence_neutral.swamp.decay` | number | `0.01` |
| `$.profiles.influence_neutral.swamp.east` | integer | `1` |
| `$.profiles.influence_neutral.swamp.west` | integer | `1` |
| `$.profiles.influence_neutral.swamp.north` | integer | `1` |
| `$.profiles.influence_neutral.swamp.south` | integer | `1` |
| `$.profiles.influence_neutral.swamp.minimum` | integer | `0` |
| `$.profiles.influence_neutral.swamp.initial` | integer | `30` |
| `$.profiles.influence_neutral.settlement` | object | — |
| `$.profiles.influence_neutral.settlement.capacity` | integer | `100` |
| `$.profiles.influence_neutral.settlement.permeability` | integer | `1` |
| `$.profiles.influence_neutral.settlement.generation` | number | `0.003` |
| `$.profiles.influence_neutral.settlement.flat` | integer | `0` |
| `$.profiles.influence_neutral.settlement.decay` | number | `0.01` |
| `$.profiles.influence_neutral.settlement.east` | integer | `1` |
| `$.profiles.influence_neutral.settlement.west` | integer | `1` |
| `$.profiles.influence_neutral.settlement.north` | integer | `1` |
| `$.profiles.influence_neutral.settlement.south` | integer | `1` |
| `$.profiles.influence_neutral.settlement.minimum` | integer | `0` |
| `$.profiles.influence_neutral.settlement.initial` | integer | `30` |
| `$.profiles.influence_neutral.pasture` | object | — |
| `$.profiles.influence_neutral.pasture.capacity` | integer | `100` |
| `$.profiles.influence_neutral.pasture.permeability` | number | `0.85` |
| `$.profiles.influence_neutral.pasture.generation` | number | `0.02` |
| `$.profiles.influence_neutral.pasture.flat` | integer | `0` |
| `$.profiles.influence_neutral.pasture.decay` | number | `0.01` |
| `$.profiles.influence_neutral.pasture.east` | integer | `1` |
| `$.profiles.influence_neutral.pasture.west` | integer | `1` |
| `$.profiles.influence_neutral.pasture.north` | integer | `1` |
| `$.profiles.influence_neutral.pasture.south` | integer | `1` |
| `$.profiles.influence_neutral.pasture.minimum` | integer | `0` |
| `$.profiles.influence_neutral.pasture.initial` | integer | `30` |
| `$.profiles.influence_neutral.meadow` | object | — |
| `$.profiles.influence_neutral.meadow.capacity` | integer | `100` |
| `$.profiles.influence_neutral.meadow.permeability` | number | `0.8` |
| `$.profiles.influence_neutral.meadow.generation` | number | `0.07` |
| `$.profiles.influence_neutral.meadow.flat` | integer | `0` |
| `$.profiles.influence_neutral.meadow.decay` | number | `0.01` |
| `$.profiles.influence_neutral.meadow.east` | integer | `1` |
| `$.profiles.influence_neutral.meadow.west` | integer | `1` |
| `$.profiles.influence_neutral.meadow.north` | integer | `1` |
| `$.profiles.influence_neutral.meadow.south` | integer | `1` |
| `$.profiles.influence_neutral.meadow.minimum` | integer | `0` |
| `$.profiles.influence_neutral.meadow.initial` | integer | `30` |
| `$.profiles.influence_neutral.field` | object | — |
| `$.profiles.influence_neutral.field.capacity` | integer | `100` |
| `$.profiles.influence_neutral.field.permeability` | number | `0.95` |
| `$.profiles.influence_neutral.field.generation` | number | `0.01` |
| `$.profiles.influence_neutral.field.flat` | integer | `0` |
| `$.profiles.influence_neutral.field.decay` | number | `0.01` |
| `$.profiles.influence_neutral.field.east` | integer | `1` |
| `$.profiles.influence_neutral.field.west` | integer | `1` |
| `$.profiles.influence_neutral.field.north` | integer | `1` |
| `$.profiles.influence_neutral.field.south` | integer | `1` |
| `$.profiles.influence_neutral.field.minimum` | integer | `0` |
| `$.profiles.influence_neutral.field.initial` | integer | `30` |

### `Engine/Models/Resources/Data/Presets/Terrain/Legacy.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"Legacy"` |
| `$.name` | string | `"Resource Lab v0.4.1"` |
| `$.description` | string | `"Original abstract time unit mapped to one model hour; zero initial stocks, original eight terrain types."` |
| `$.terrainIds` | array | `len=8` |
| `$.terrainIds[]` | string | `"field"`, `"road"`, `"forest"` |
| `$.resourceIds` | array | `len=6` |
| `$.resourceIds[]` | string | `"food"`, `"wood"`, `"iron"` |
| `$.profiles` | object | — |
| `$.profiles.food` | object | — |
| `$.profiles.food.field` | object | — |
| `$.profiles.food.field.capacity` | number | `100.0` |
| `$.profiles.food.field.permeability` | number | `1.0` |
| `$.profiles.food.field.generation` | number | `0.1` |
| `$.profiles.food.field.flat` | number | `0.0` |
| `$.profiles.food.field.decay` | number | `0.002` |
| `$.profiles.food.field.east` | number | `1.0` |
| `$.profiles.food.field.west` | number | `1.0` |
| `$.profiles.food.field.north` | number | `1.0` |
| `$.profiles.food.field.south` | number | `1.0` |
| `$.profiles.food.field.minimum` | integer | `0` |
| `$.profiles.food.field.initial` | integer | `0` |
| `$.profiles.food.road` | object | — |
| `$.profiles.food.road.capacity` | number | `70.0` |
| `$.profiles.food.road.permeability` | number | `5.0` |
| `$.profiles.food.road.generation` | number | `0.02` |
| `$.profiles.food.road.flat` | number | `0.0` |
| `$.profiles.food.road.decay` | number | `0.002` |
| `$.profiles.food.road.east` | number | `1.0` |
| `$.profiles.food.road.west` | number | `1.0` |
| `$.profiles.food.road.north` | number | `1.0` |
| `$.profiles.food.road.south` | number | `1.0` |
| `$.profiles.food.road.minimum` | integer | `0` |
| `$.profiles.food.road.initial` | integer | `0` |
| `$.profiles.food.forest` | object | — |
| `$.profiles.food.forest.capacity` | number | `100.0` |
| `$.profiles.food.forest.permeability` | number | `0.4` |
| `$.profiles.food.forest.generation` | number | `0.15` |
| `$.profiles.food.forest.flat` | number | `0.0` |
| `$.profiles.food.forest.decay` | number | `0.002` |
| `$.profiles.food.forest.east` | number | `1.0` |
| `$.profiles.food.forest.west` | number | `1.0` |
| `$.profiles.food.forest.north` | number | `1.0` |
| `$.profiles.food.forest.south` | number | `1.0` |
| `$.profiles.food.forest.minimum` | integer | `0` |
| `$.profiles.food.forest.initial` | integer | `0` |
| `$.profiles.food.mountain` | object | — |
| `$.profiles.food.mountain.capacity` | number | `150.0` |
| `$.profiles.food.mountain.permeability` | number | `0.15` |
| `$.profiles.food.mountain.generation` | number | `0.02` |
| `$.profiles.food.mountain.flat` | number | `0.0` |
| `$.profiles.food.mountain.decay` | number | `0.002` |
| `$.profiles.food.mountain.east` | number | `1.0` |
| `$.profiles.food.mountain.west` | number | `1.0` |
| `$.profiles.food.mountain.north` | number | `1.0` |
| `$.profiles.food.mountain.south` | number | `1.0` |
| `$.profiles.food.mountain.minimum` | integer | `0` |
| `$.profiles.food.mountain.initial` | integer | `0` |
| `$.profiles.food.river` | object | — |
| `$.profiles.food.river.capacity` | number | `100.0` |
| `$.profiles.food.river.permeability` | number | `0.0` |
| `$.profiles.food.river.generation` | number | `0.2` |
| `$.profiles.food.river.flat` | number | `0.0` |
| `$.profiles.food.river.decay` | number | `0.002` |
| `$.profiles.food.river.east` | number | `1.0` |
| `$.profiles.food.river.west` | number | `1.0` |
| `$.profiles.food.river.north` | number | `1.0` |
| `$.profiles.food.river.south` | number | `1.0` |
| `$.profiles.food.river.minimum` | integer | `0` |
| `$.profiles.food.river.initial` | integer | `0` |
| `$.profiles.food.bridge` | object | — |
| `$.profiles.food.bridge.capacity` | number | `70.0` |
| `$.profiles.food.bridge.permeability` | number | `5.0` |
| `$.profiles.food.bridge.generation` | number | `0.02` |
| `$.profiles.food.bridge.flat` | number | `0.0` |
| `$.profiles.food.bridge.decay` | number | `0.002` |
| `$.profiles.food.bridge.east` | number | `1.0` |
| `$.profiles.food.bridge.west` | number | `1.0` |
| `$.profiles.food.bridge.north` | number | `1.0` |
| `$.profiles.food.bridge.south` | number | `1.0` |
| `$.profiles.food.bridge.minimum` | integer | `0` |
| `$.profiles.food.bridge.initial` | integer | `0` |
| `$.profiles.food.swamp` | object | — |
| `$.profiles.food.swamp.capacity` | number | `110.0` |
| `$.profiles.food.swamp.permeability` | number | `0.05` |
| `$.profiles.food.swamp.generation` | number | `0.08` |
| `$.profiles.food.swamp.flat` | number | `0.0` |
| `$.profiles.food.swamp.decay` | number | `0.002` |
| `$.profiles.food.swamp.east` | number | `1.0` |
| `$.profiles.food.swamp.west` | number | `1.0` |
| `$.profiles.food.swamp.north` | number | `1.0` |
| `$.profiles.food.swamp.south` | number | `1.0` |
| `$.profiles.food.swamp.minimum` | integer | `0` |
| `$.profiles.food.swamp.initial` | integer | `0` |
| `$.profiles.food.settlement` | object | — |
| `$.profiles.food.settlement.capacity` | number | `400.0` |
| `$.profiles.food.settlement.permeability` | number | `1.0` |
| `$.profiles.food.settlement.generation` | number | `0.02` |
| `$.profiles.food.settlement.flat` | number | `0.0` |
| `$.profiles.food.settlement.decay` | number | `0.002` |
| `$.profiles.food.settlement.east` | number | `1.0` |
| `$.profiles.food.settlement.west` | number | `1.0` |
| `$.profiles.food.settlement.north` | number | `1.0` |
| `$.profiles.food.settlement.south` | number | `1.0` |
| `$.profiles.food.settlement.minimum` | integer | `0` |
| `$.profiles.food.settlement.initial` | integer | `0` |
| `$.profiles.wood` | object | — |
| `$.profiles.wood.field` | object | — |
| `$.profiles.wood.field.capacity` | number | `100.0` |
| `$.profiles.wood.field.permeability` | number | `1.0` |
| `$.profiles.wood.field.generation` | number | `0.01` |
| `$.profiles.wood.field.flat` | number | `0.0` |
| `$.profiles.wood.field.decay` | number | `0.002` |
| `$.profiles.wood.field.east` | number | `1.0` |
| `$.profiles.wood.field.west` | number | `1.0` |
| `$.profiles.wood.field.north` | number | `1.0` |
| `$.profiles.wood.field.south` | number | `1.0` |
| `$.profiles.wood.field.minimum` | integer | `0` |
| `$.profiles.wood.field.initial` | integer | `0` |
| `$.profiles.wood.road` | object | — |
| `$.profiles.wood.road.capacity` | number | `70.0` |
| `$.profiles.wood.road.permeability` | number | `5.0` |
| `$.profiles.wood.road.generation` | number | `0.0` |
| `$.profiles.wood.road.flat` | number | `0.0` |
| `$.profiles.wood.road.decay` | number | `0.002` |
| `$.profiles.wood.road.east` | number | `1.0` |
| `$.profiles.wood.road.west` | number | `1.0` |
| `$.profiles.wood.road.north` | number | `1.0` |
| `$.profiles.wood.road.south` | number | `1.0` |
| `$.profiles.wood.road.minimum` | integer | `0` |
| `$.profiles.wood.road.initial` | integer | `0` |
| `$.profiles.wood.forest` | object | — |
| `$.profiles.wood.forest.capacity` | number | `100.0` |
| `$.profiles.wood.forest.permeability` | number | `0.4` |
| `$.profiles.wood.forest.generation` | number | `0.5` |
| `$.profiles.wood.forest.flat` | number | `0.0` |
| `$.profiles.wood.forest.decay` | number | `0.002` |
| `$.profiles.wood.forest.east` | number | `1.0` |
| `$.profiles.wood.forest.west` | number | `1.0` |
| `$.profiles.wood.forest.north` | number | `1.0` |
| `$.profiles.wood.forest.south` | number | `1.0` |
| `$.profiles.wood.forest.minimum` | integer | `0` |
| `$.profiles.wood.forest.initial` | integer | `0` |
| `$.profiles.wood.mountain` | object | — |
| `$.profiles.wood.mountain.capacity` | number | `150.0` |
| `$.profiles.wood.mountain.permeability` | number | `0.15` |
| `$.profiles.wood.mountain.generation` | number | `0.01` |
| `$.profiles.wood.mountain.flat` | number | `0.0` |
| `$.profiles.wood.mountain.decay` | number | `0.002` |
| `$.profiles.wood.mountain.east` | number | `1.0` |
| `$.profiles.wood.mountain.west` | number | `1.0` |
| `$.profiles.wood.mountain.north` | number | `1.0` |
| `$.profiles.wood.mountain.south` | number | `1.0` |
| `$.profiles.wood.mountain.minimum` | integer | `0` |
| `$.profiles.wood.mountain.initial` | integer | `0` |
| `$.profiles.wood.river` | object | — |
| `$.profiles.wood.river.capacity` | number | `100.0` |
| `$.profiles.wood.river.permeability` | number | `0.0` |
| `$.profiles.wood.river.generation` | number | `0.0` |
| `$.profiles.wood.river.flat` | number | `0.0` |
| `$.profiles.wood.river.decay` | number | `0.002` |
| `$.profiles.wood.river.east` | number | `1.0` |
| `$.profiles.wood.river.west` | number | `1.0` |
| `$.profiles.wood.river.north` | number | `1.0` |
| `$.profiles.wood.river.south` | number | `1.0` |
| `$.profiles.wood.river.minimum` | integer | `0` |
| `$.profiles.wood.river.initial` | integer | `0` |
| `$.profiles.wood.bridge` | object | — |
| `$.profiles.wood.bridge.capacity` | number | `70.0` |
| `$.profiles.wood.bridge.permeability` | number | `5.0` |
| `$.profiles.wood.bridge.generation` | number | `0.0` |
| `$.profiles.wood.bridge.flat` | number | `0.0` |
| `$.profiles.wood.bridge.decay` | number | `0.002` |
| `$.profiles.wood.bridge.east` | number | `1.0` |
| `$.profiles.wood.bridge.west` | number | `1.0` |
| `$.profiles.wood.bridge.north` | number | `1.0` |
| `$.profiles.wood.bridge.south` | number | `1.0` |
| `$.profiles.wood.bridge.minimum` | integer | `0` |
| `$.profiles.wood.bridge.initial` | integer | `0` |
| `$.profiles.wood.swamp` | object | — |
| `$.profiles.wood.swamp.capacity` | number | `110.0` |
| `$.profiles.wood.swamp.permeability` | number | `0.05` |
| `$.profiles.wood.swamp.generation` | number | `0.05` |
| `$.profiles.wood.swamp.flat` | number | `0.0` |
| `$.profiles.wood.swamp.decay` | number | `0.002` |
| `$.profiles.wood.swamp.east` | number | `1.0` |
| `$.profiles.wood.swamp.west` | number | `1.0` |
| `$.profiles.wood.swamp.north` | number | `1.0` |
| `$.profiles.wood.swamp.south` | number | `1.0` |
| `$.profiles.wood.swamp.minimum` | integer | `0` |
| `$.profiles.wood.swamp.initial` | integer | `0` |
| `$.profiles.wood.settlement` | object | — |
| `$.profiles.wood.settlement.capacity` | number | `400.0` |
| `$.profiles.wood.settlement.permeability` | number | `1.0` |
| `$.profiles.wood.settlement.generation` | number | `0.01` |
| `$.profiles.wood.settlement.flat` | number | `0.0` |
| `$.profiles.wood.settlement.decay` | number | `0.002` |
| `$.profiles.wood.settlement.east` | number | `1.0` |
| `$.profiles.wood.settlement.west` | number | `1.0` |
| `$.profiles.wood.settlement.north` | number | `1.0` |
| `$.profiles.wood.settlement.south` | number | `1.0` |
| `$.profiles.wood.settlement.minimum` | integer | `0` |
| `$.profiles.wood.settlement.initial` | integer | `0` |
| `$.profiles.iron` | object | — |
| `$.profiles.iron.field` | object | — |
| `$.profiles.iron.field.capacity` | number | `100.0` |
| `$.profiles.iron.field.permeability` | number | `1.0` |
| `$.profiles.iron.field.generation` | number | `0.0` |
| `$.profiles.iron.field.flat` | number | `0.0` |
| `$.profiles.iron.field.decay` | number | `0.002` |
| `$.profiles.iron.field.east` | number | `1.0` |
| `$.profiles.iron.field.west` | number | `1.0` |
| `$.profiles.iron.field.north` | number | `1.0` |
| `$.profiles.iron.field.south` | number | `1.0` |
| `$.profiles.iron.field.minimum` | integer | `0` |
| `$.profiles.iron.field.initial` | integer | `0` |
| `$.profiles.iron.road` | object | — |
| `$.profiles.iron.road.capacity` | number | `70.0` |
| `$.profiles.iron.road.permeability` | number | `5.0` |
| `$.profiles.iron.road.generation` | number | `0.0` |
| `$.profiles.iron.road.flat` | number | `0.0` |
| `$.profiles.iron.road.decay` | number | `0.002` |
| `$.profiles.iron.road.east` | number | `1.0` |
| `$.profiles.iron.road.west` | number | `1.0` |
| `$.profiles.iron.road.north` | number | `1.0` |
| `$.profiles.iron.road.south` | number | `1.0` |
| `$.profiles.iron.road.minimum` | integer | `0` |
| `$.profiles.iron.road.initial` | integer | `0` |
| `$.profiles.iron.forest` | object | — |
| `$.profiles.iron.forest.capacity` | number | `100.0` |
| `$.profiles.iron.forest.permeability` | number | `0.4` |
| `$.profiles.iron.forest.generation` | number | `0.0` |
| `$.profiles.iron.forest.flat` | number | `0.0` |
| `$.profiles.iron.forest.decay` | number | `0.002` |
| `$.profiles.iron.forest.east` | number | `1.0` |
| `$.profiles.iron.forest.west` | number | `1.0` |
| `$.profiles.iron.forest.north` | number | `1.0` |
| `$.profiles.iron.forest.south` | number | `1.0` |
| `$.profiles.iron.forest.minimum` | integer | `0` |
| `$.profiles.iron.forest.initial` | integer | `0` |
| `$.profiles.iron.mountain` | object | — |
| `$.profiles.iron.mountain.capacity` | number | `150.0` |
| `$.profiles.iron.mountain.permeability` | number | `0.15` |
| `$.profiles.iron.mountain.generation` | number | `0.0` |
| `$.profiles.iron.mountain.flat` | number | `0.0` |
| `$.profiles.iron.mountain.decay` | number | `0.002` |
| `$.profiles.iron.mountain.east` | number | `1.0` |
| `$.profiles.iron.mountain.west` | number | `1.0` |
| `$.profiles.iron.mountain.north` | number | `1.0` |
| `$.profiles.iron.mountain.south` | number | `1.0` |
| `$.profiles.iron.mountain.minimum` | integer | `0` |
| `$.profiles.iron.mountain.initial` | integer | `0` |
| `$.profiles.iron.river` | object | — |
| `$.profiles.iron.river.capacity` | number | `100.0` |
| `$.profiles.iron.river.permeability` | number | `0.0` |
| `$.profiles.iron.river.generation` | number | `0.0` |
| `$.profiles.iron.river.flat` | number | `0.0` |
| `$.profiles.iron.river.decay` | number | `0.002` |
| `$.profiles.iron.river.east` | number | `1.0` |
| `$.profiles.iron.river.west` | number | `1.0` |
| `$.profiles.iron.river.north` | number | `1.0` |
| `$.profiles.iron.river.south` | number | `1.0` |
| `$.profiles.iron.river.minimum` | integer | `0` |
| `$.profiles.iron.river.initial` | integer | `0` |
| `$.profiles.iron.bridge` | object | — |
| `$.profiles.iron.bridge.capacity` | number | `70.0` |
| `$.profiles.iron.bridge.permeability` | number | `5.0` |
| `$.profiles.iron.bridge.generation` | number | `0.0` |
| `$.profiles.iron.bridge.flat` | number | `0.0` |
| `$.profiles.iron.bridge.decay` | number | `0.002` |
| `$.profiles.iron.bridge.east` | number | `1.0` |
| `$.profiles.iron.bridge.west` | number | `1.0` |
| `$.profiles.iron.bridge.north` | number | `1.0` |
| `$.profiles.iron.bridge.south` | number | `1.0` |
| `$.profiles.iron.bridge.minimum` | integer | `0` |
| `$.profiles.iron.bridge.initial` | integer | `0` |
| `$.profiles.iron.swamp` | object | — |
| `$.profiles.iron.swamp.capacity` | number | `110.0` |
| `$.profiles.iron.swamp.permeability` | number | `0.05` |
| `$.profiles.iron.swamp.generation` | number | `0.0` |
| `$.profiles.iron.swamp.flat` | number | `0.0` |
| `$.profiles.iron.swamp.decay` | number | `0.002` |
| `$.profiles.iron.swamp.east` | number | `1.0` |
| `$.profiles.iron.swamp.west` | number | `1.0` |
| `$.profiles.iron.swamp.north` | number | `1.0` |
| `$.profiles.iron.swamp.south` | number | `1.0` |
| `$.profiles.iron.swamp.minimum` | integer | `0` |
| `$.profiles.iron.swamp.initial` | integer | `0` |
| `$.profiles.iron.settlement` | object | — |
| `$.profiles.iron.settlement.capacity` | number | `400.0` |
| `$.profiles.iron.settlement.permeability` | number | `1.0` |
| `$.profiles.iron.settlement.generation` | number | `0.0` |
| `$.profiles.iron.settlement.flat` | number | `0.0` |
| `$.profiles.iron.settlement.decay` | number | `0.002` |
| `$.profiles.iron.settlement.east` | number | `1.0` |
| `$.profiles.iron.settlement.west` | number | `1.0` |
| `$.profiles.iron.settlement.north` | number | `1.0` |
| `$.profiles.iron.settlement.south` | number | `1.0` |
| `$.profiles.iron.settlement.minimum` | integer | `0` |
| `$.profiles.iron.settlement.initial` | integer | `0` |
| `$.profiles.water` | object | — |
| `$.profiles.water.field` | object | — |
| `$.profiles.water.field.capacity` | number | `100.0` |
| `$.profiles.water.field.permeability` | number | `1.0` |
| `$.profiles.water.field.generation` | number | `0.02` |
| `$.profiles.water.field.flat` | number | `0.0` |
| `$.profiles.water.field.decay` | number | `0.002` |
| `$.profiles.water.field.east` | number | `1.0` |
| `$.profiles.water.field.west` | number | `1.0` |
| `$.profiles.water.field.north` | number | `1.0` |
| `$.profiles.water.field.south` | number | `1.0` |
| `$.profiles.water.field.minimum` | integer | `0` |
| `$.profiles.water.field.initial` | integer | `0` |
| `$.profiles.water.road` | object | — |
| `$.profiles.water.road.capacity` | number | `70.0` |
| `$.profiles.water.road.permeability` | number | `5.0` |
| `$.profiles.water.road.generation` | number | `0.01` |
| `$.profiles.water.road.flat` | number | `0.0` |
| `$.profiles.water.road.decay` | number | `0.002` |
| `$.profiles.water.road.east` | number | `1.0` |
| `$.profiles.water.road.west` | number | `1.0` |
| `$.profiles.water.road.north` | number | `1.0` |
| `$.profiles.water.road.south` | number | `1.0` |
| `$.profiles.water.road.minimum` | integer | `0` |
| `$.profiles.water.road.initial` | integer | `0` |
| `$.profiles.water.forest` | object | — |
| `$.profiles.water.forest.capacity` | number | `100.0` |
| `$.profiles.water.forest.permeability` | number | `0.4` |
| `$.profiles.water.forest.generation` | number | `0.03` |
| `$.profiles.water.forest.flat` | number | `0.0` |
| `$.profiles.water.forest.decay` | number | `0.002` |
| `$.profiles.water.forest.east` | number | `1.0` |
| `$.profiles.water.forest.west` | number | `1.0` |
| `$.profiles.water.forest.north` | number | `1.0` |
| `$.profiles.water.forest.south` | number | `1.0` |
| `$.profiles.water.forest.minimum` | integer | `0` |
| `$.profiles.water.forest.initial` | integer | `0` |
| `$.profiles.water.mountain` | object | — |
| `$.profiles.water.mountain.capacity` | number | `150.0` |
| `$.profiles.water.mountain.permeability` | number | `0.15` |
| `$.profiles.water.mountain.generation` | number | `0.08` |
| `$.profiles.water.mountain.flat` | number | `0.0` |
| `$.profiles.water.mountain.decay` | number | `0.002` |
| `$.profiles.water.mountain.east` | number | `1.0` |
| `$.profiles.water.mountain.west` | number | `1.0` |
| `$.profiles.water.mountain.north` | number | `1.0` |
| `$.profiles.water.mountain.south` | number | `1.0` |
| `$.profiles.water.mountain.minimum` | integer | `0` |
| `$.profiles.water.mountain.initial` | integer | `0` |
| `$.profiles.water.river` | object | — |
| `$.profiles.water.river.capacity` | number | `100.0` |
| `$.profiles.water.river.permeability` | number | `1.5` |
| `$.profiles.water.river.generation` | number | `5.0` |
| `$.profiles.water.river.flat` | number | `0.0` |
| `$.profiles.water.river.decay` | number | `0.002` |
| `$.profiles.water.river.east` | number | `1.0` |
| `$.profiles.water.river.west` | number | `1.0` |
| `$.profiles.water.river.north` | number | `1.0` |
| `$.profiles.water.river.south` | number | `1.0` |
| `$.profiles.water.river.minimum` | integer | `0` |
| `$.profiles.water.river.initial` | integer | `0` |
| `$.profiles.water.bridge` | object | — |
| `$.profiles.water.bridge.capacity` | number | `70.0` |
| `$.profiles.water.bridge.permeability` | number | `5.0` |
| `$.profiles.water.bridge.generation` | number | `0.02` |
| `$.profiles.water.bridge.flat` | number | `0.0` |
| `$.profiles.water.bridge.decay` | number | `0.002` |
| `$.profiles.water.bridge.east` | number | `1.0` |
| `$.profiles.water.bridge.west` | number | `1.0` |
| `$.profiles.water.bridge.north` | number | `1.0` |
| `$.profiles.water.bridge.south` | number | `1.0` |
| `$.profiles.water.bridge.minimum` | integer | `0` |
| `$.profiles.water.bridge.initial` | integer | `0` |
| `$.profiles.water.swamp` | object | — |
| `$.profiles.water.swamp.capacity` | number | `110.0` |
| `$.profiles.water.swamp.permeability` | number | `0.05` |
| `$.profiles.water.swamp.generation` | number | `0.5` |
| `$.profiles.water.swamp.flat` | number | `0.0` |
| `$.profiles.water.swamp.decay` | number | `0.002` |
| `$.profiles.water.swamp.east` | number | `1.0` |
| `$.profiles.water.swamp.west` | number | `1.0` |
| `$.profiles.water.swamp.north` | number | `1.0` |
| `$.profiles.water.swamp.south` | number | `1.0` |
| `$.profiles.water.swamp.minimum` | integer | `0` |
| `$.profiles.water.swamp.initial` | integer | `0` |
| `$.profiles.water.settlement` | object | — |
| `$.profiles.water.settlement.capacity` | number | `400.0` |
| `$.profiles.water.settlement.permeability` | number | `1.0` |
| `$.profiles.water.settlement.generation` | number | `0.02` |
| `$.profiles.water.settlement.flat` | number | `0.0` |
| `$.profiles.water.settlement.decay` | number | `0.002` |
| `$.profiles.water.settlement.east` | number | `1.0` |
| `$.profiles.water.settlement.west` | number | `1.0` |
| `$.profiles.water.settlement.north` | number | `1.0` |
| `$.profiles.water.settlement.south` | number | `1.0` |
| `$.profiles.water.settlement.minimum` | integer | `0` |
| `$.profiles.water.settlement.initial` | integer | `0` |
| `$.profiles.boards` | object | — |
| `$.profiles.boards.field` | object | — |
| `$.profiles.boards.field.capacity` | number | `100.0` |
| `$.profiles.boards.field.permeability` | number | `1.0` |
| `$.profiles.boards.field.generation` | number | `0.0` |
| `$.profiles.boards.field.flat` | number | `0.0` |
| `$.profiles.boards.field.decay` | number | `0.002` |
| `$.profiles.boards.field.east` | number | `1.0` |
| `$.profiles.boards.field.west` | number | `1.0` |
| `$.profiles.boards.field.north` | number | `1.0` |
| `$.profiles.boards.field.south` | number | `1.0` |
| `$.profiles.boards.field.minimum` | integer | `0` |
| `$.profiles.boards.field.initial` | integer | `0` |
| `$.profiles.boards.road` | object | — |
| `$.profiles.boards.road.capacity` | number | `70.0` |
| `$.profiles.boards.road.permeability` | number | `5.0` |
| `$.profiles.boards.road.generation` | number | `0.0` |
| `$.profiles.boards.road.flat` | number | `0.0` |
| `$.profiles.boards.road.decay` | number | `0.002` |
| `$.profiles.boards.road.east` | number | `1.0` |
| `$.profiles.boards.road.west` | number | `1.0` |
| `$.profiles.boards.road.north` | number | `1.0` |
| `$.profiles.boards.road.south` | number | `1.0` |
| `$.profiles.boards.road.minimum` | integer | `0` |
| `$.profiles.boards.road.initial` | integer | `0` |
| `$.profiles.boards.forest` | object | — |
| `$.profiles.boards.forest.capacity` | number | `100.0` |
| `$.profiles.boards.forest.permeability` | number | `0.4` |
| `$.profiles.boards.forest.generation` | number | `0.0` |
| `$.profiles.boards.forest.flat` | number | `0.0` |
| `$.profiles.boards.forest.decay` | number | `0.002` |
| `$.profiles.boards.forest.east` | number | `1.0` |
| `$.profiles.boards.forest.west` | number | `1.0` |
| `$.profiles.boards.forest.north` | number | `1.0` |
| `$.profiles.boards.forest.south` | number | `1.0` |
| `$.profiles.boards.forest.minimum` | integer | `0` |
| `$.profiles.boards.forest.initial` | integer | `0` |
| `$.profiles.boards.mountain` | object | — |
| `$.profiles.boards.mountain.capacity` | number | `150.0` |
| `$.profiles.boards.mountain.permeability` | number | `0.15` |
| `$.profiles.boards.mountain.generation` | number | `0.0` |
| `$.profiles.boards.mountain.flat` | number | `0.0` |
| `$.profiles.boards.mountain.decay` | number | `0.002` |
| `$.profiles.boards.mountain.east` | number | `1.0` |
| `$.profiles.boards.mountain.west` | number | `1.0` |
| `$.profiles.boards.mountain.north` | number | `1.0` |
| `$.profiles.boards.mountain.south` | number | `1.0` |
| `$.profiles.boards.mountain.minimum` | integer | `0` |
| `$.profiles.boards.mountain.initial` | integer | `0` |
| `$.profiles.boards.river` | object | — |
| `$.profiles.boards.river.capacity` | number | `100.0` |
| `$.profiles.boards.river.permeability` | number | `0.0` |
| `$.profiles.boards.river.generation` | number | `0.0` |
| `$.profiles.boards.river.flat` | number | `0.0` |
| `$.profiles.boards.river.decay` | number | `0.002` |
| `$.profiles.boards.river.east` | number | `1.0` |
| `$.profiles.boards.river.west` | number | `1.0` |
| `$.profiles.boards.river.north` | number | `1.0` |
| `$.profiles.boards.river.south` | number | `1.0` |
| `$.profiles.boards.river.minimum` | integer | `0` |
| `$.profiles.boards.river.initial` | integer | `0` |
| `$.profiles.boards.bridge` | object | — |
| `$.profiles.boards.bridge.capacity` | number | `70.0` |
| `$.profiles.boards.bridge.permeability` | number | `5.0` |
| `$.profiles.boards.bridge.generation` | number | `0.0` |
| `$.profiles.boards.bridge.flat` | number | `0.0` |
| `$.profiles.boards.bridge.decay` | number | `0.002` |
| `$.profiles.boards.bridge.east` | number | `1.0` |
| `$.profiles.boards.bridge.west` | number | `1.0` |
| `$.profiles.boards.bridge.north` | number | `1.0` |
| `$.profiles.boards.bridge.south` | number | `1.0` |
| `$.profiles.boards.bridge.minimum` | integer | `0` |
| `$.profiles.boards.bridge.initial` | integer | `0` |
| `$.profiles.boards.swamp` | object | — |
| `$.profiles.boards.swamp.capacity` | number | `110.0` |
| `$.profiles.boards.swamp.permeability` | number | `0.05` |
| `$.profiles.boards.swamp.generation` | number | `0.0` |
| `$.profiles.boards.swamp.flat` | number | `0.0` |
| `$.profiles.boards.swamp.decay` | number | `0.002` |
| `$.profiles.boards.swamp.east` | number | `1.0` |
| `$.profiles.boards.swamp.west` | number | `1.0` |
| `$.profiles.boards.swamp.north` | number | `1.0` |
| `$.profiles.boards.swamp.south` | number | `1.0` |
| `$.profiles.boards.swamp.minimum` | integer | `0` |
| `$.profiles.boards.swamp.initial` | integer | `0` |
| `$.profiles.boards.settlement` | object | — |
| `$.profiles.boards.settlement.capacity` | number | `400.0` |
| `$.profiles.boards.settlement.permeability` | number | `1.0` |
| `$.profiles.boards.settlement.generation` | number | `0.0` |
| `$.profiles.boards.settlement.flat` | number | `0.0` |
| `$.profiles.boards.settlement.decay` | number | `0.002` |
| `$.profiles.boards.settlement.east` | number | `1.0` |
| `$.profiles.boards.settlement.west` | number | `1.0` |
| `$.profiles.boards.settlement.north` | number | `1.0` |
| `$.profiles.boards.settlement.south` | number | `1.0` |
| `$.profiles.boards.settlement.minimum` | integer | `0` |
| `$.profiles.boards.settlement.initial` | integer | `0` |
| `$.profiles.goods` | object | — |
| `$.profiles.goods.field` | object | — |
| `$.profiles.goods.field.capacity` | number | `100.0` |
| `$.profiles.goods.field.permeability` | number | `1.0` |
| `$.profiles.goods.field.generation` | number | `0.0` |
| `$.profiles.goods.field.flat` | number | `0.0` |
| `$.profiles.goods.field.decay` | number | `0.002` |
| `$.profiles.goods.field.east` | number | `1.0` |
| `$.profiles.goods.field.west` | number | `1.0` |
| `$.profiles.goods.field.north` | number | `1.0` |
| `$.profiles.goods.field.south` | number | `1.0` |
| `$.profiles.goods.field.minimum` | integer | `0` |
| `$.profiles.goods.field.initial` | integer | `0` |
| `$.profiles.goods.road` | object | — |
| `$.profiles.goods.road.capacity` | number | `70.0` |
| `$.profiles.goods.road.permeability` | number | `5.0` |
| `$.profiles.goods.road.generation` | number | `0.0` |
| `$.profiles.goods.road.flat` | number | `0.0` |
| `$.profiles.goods.road.decay` | number | `0.002` |
| `$.profiles.goods.road.east` | number | `1.0` |
| `$.profiles.goods.road.west` | number | `1.0` |
| `$.profiles.goods.road.north` | number | `1.0` |
| `$.profiles.goods.road.south` | number | `1.0` |
| `$.profiles.goods.road.minimum` | integer | `0` |
| `$.profiles.goods.road.initial` | integer | `0` |
| `$.profiles.goods.forest` | object | — |
| `$.profiles.goods.forest.capacity` | number | `100.0` |
| `$.profiles.goods.forest.permeability` | number | `0.4` |
| `$.profiles.goods.forest.generation` | number | `0.0` |
| `$.profiles.goods.forest.flat` | number | `0.0` |
| `$.profiles.goods.forest.decay` | number | `0.002` |
| `$.profiles.goods.forest.east` | number | `1.0` |
| `$.profiles.goods.forest.west` | number | `1.0` |
| `$.profiles.goods.forest.north` | number | `1.0` |
| `$.profiles.goods.forest.south` | number | `1.0` |
| `$.profiles.goods.forest.minimum` | integer | `0` |
| `$.profiles.goods.forest.initial` | integer | `0` |
| `$.profiles.goods.mountain` | object | — |
| `$.profiles.goods.mountain.capacity` | number | `150.0` |
| `$.profiles.goods.mountain.permeability` | number | `0.15` |
| `$.profiles.goods.mountain.generation` | number | `0.0` |
| `$.profiles.goods.mountain.flat` | number | `0.0` |
| `$.profiles.goods.mountain.decay` | number | `0.002` |
| `$.profiles.goods.mountain.east` | number | `1.0` |
| `$.profiles.goods.mountain.west` | number | `1.0` |
| `$.profiles.goods.mountain.north` | number | `1.0` |
| `$.profiles.goods.mountain.south` | number | `1.0` |
| `$.profiles.goods.mountain.minimum` | integer | `0` |
| `$.profiles.goods.mountain.initial` | integer | `0` |
| `$.profiles.goods.river` | object | — |
| `$.profiles.goods.river.capacity` | number | `100.0` |
| `$.profiles.goods.river.permeability` | number | `0.0` |
| `$.profiles.goods.river.generation` | number | `0.0` |
| `$.profiles.goods.river.flat` | number | `0.0` |
| `$.profiles.goods.river.decay` | number | `0.002` |
| `$.profiles.goods.river.east` | number | `1.0` |
| `$.profiles.goods.river.west` | number | `1.0` |
| `$.profiles.goods.river.north` | number | `1.0` |
| `$.profiles.goods.river.south` | number | `1.0` |
| `$.profiles.goods.river.minimum` | integer | `0` |
| `$.profiles.goods.river.initial` | integer | `0` |
| `$.profiles.goods.bridge` | object | — |
| `$.profiles.goods.bridge.capacity` | number | `70.0` |
| `$.profiles.goods.bridge.permeability` | number | `5.0` |
| `$.profiles.goods.bridge.generation` | number | `0.0` |
| `$.profiles.goods.bridge.flat` | number | `0.0` |
| `$.profiles.goods.bridge.decay` | number | `0.002` |
| `$.profiles.goods.bridge.east` | number | `1.0` |
| `$.profiles.goods.bridge.west` | number | `1.0` |
| `$.profiles.goods.bridge.north` | number | `1.0` |
| `$.profiles.goods.bridge.south` | number | `1.0` |
| `$.profiles.goods.bridge.minimum` | integer | `0` |
| `$.profiles.goods.bridge.initial` | integer | `0` |
| `$.profiles.goods.swamp` | object | — |
| `$.profiles.goods.swamp.capacity` | number | `110.0` |
| `$.profiles.goods.swamp.permeability` | number | `0.05` |
| `$.profiles.goods.swamp.generation` | number | `0.0` |
| `$.profiles.goods.swamp.flat` | number | `0.0` |
| `$.profiles.goods.swamp.decay` | number | `0.002` |
| `$.profiles.goods.swamp.east` | number | `1.0` |
| `$.profiles.goods.swamp.west` | number | `1.0` |
| `$.profiles.goods.swamp.north` | number | `1.0` |
| `$.profiles.goods.swamp.south` | number | `1.0` |
| `$.profiles.goods.swamp.minimum` | integer | `0` |
| `$.profiles.goods.swamp.initial` | integer | `0` |
| `$.profiles.goods.settlement` | object | — |
| `$.profiles.goods.settlement.capacity` | number | `400.0` |
| `$.profiles.goods.settlement.permeability` | number | `1.0` |
| `$.profiles.goods.settlement.generation` | number | `0.0` |
| `$.profiles.goods.settlement.flat` | number | `0.0` |
| `$.profiles.goods.settlement.decay` | number | `0.002` |
| `$.profiles.goods.settlement.east` | number | `1.0` |
| `$.profiles.goods.settlement.west` | number | `1.0` |
| `$.profiles.goods.settlement.north` | number | `1.0` |
| `$.profiles.goods.settlement.south` | number | `1.0` |
| `$.profiles.goods.settlement.minimum` | integer | `0` |
| `$.profiles.goods.settlement.initial` | integer | `0` |

### `Engine/Models/Resources/Data/Presets/Terrain/NGStandard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.id` | string | `"NGStandard"` |
| `$.name` | string | `"NG Standard · усі типи"` |
| `$.description` | string | `"EntityLab07 hourly profiles; legacy iron and boards extended to meadow/pasture from field with generation and initial s` |
| `$.terrainIds` | array | `len=10` |
| `$.terrainIds[]` | string | `"road"`, `"forest"`, `"mountain"` |
| `$.resourceIds` | array | `len=6` |
| `$.resourceIds[]` | string | `"food"`, `"water"`, `"wood"` |
| `$.profiles` | object | — |
| `$.profiles.food` | object | — |
| `$.profiles.food.road` | object | — |
| `$.profiles.food.road.initial` | number | `4.0` |
| `$.profiles.food.road.capacity` | number | `70.0` |
| `$.profiles.food.road.permeability` | number | `10.0` |
| `$.profiles.food.road.generation` | number | `0.0` |
| `$.profiles.food.road.flat` | number | `0.0` |
| `$.profiles.food.road.decay` | number | `0.004` |
| `$.profiles.food.road.east` | number | `1.0` |
| `$.profiles.food.road.west` | number | `1.0` |
| `$.profiles.food.road.north` | number | `1.0` |
| `$.profiles.food.road.south` | number | `1.0` |
| `$.profiles.food.road.minimum` | number | `0.1` |
| `$.profiles.food.forest` | object | — |
| `$.profiles.food.forest.initial` | number | `10.0` |
| `$.profiles.food.forest.capacity` | number | `100.0` |
| `$.profiles.food.forest.permeability` | number | `0.4` |
| `$.profiles.food.forest.generation` | number | `0.08333333333333333` |
| `$.profiles.food.forest.flat` | number | `0.0` |
| `$.profiles.food.forest.decay` | number | `0.004` |
| `$.profiles.food.forest.east` | number | `1.0` |
| `$.profiles.food.forest.west` | number | `1.0` |
| `$.profiles.food.forest.north` | number | `1.0` |
| `$.profiles.food.forest.south` | number | `1.0` |
| `$.profiles.food.forest.minimum` | number | `0.1` |
| `$.profiles.food.mountain` | object | — |
| `$.profiles.food.mountain.initial` | number | `4.0` |
| `$.profiles.food.mountain.capacity` | number | `150.0` |
| `$.profiles.food.mountain.permeability` | number | `0.15` |
| `$.profiles.food.mountain.generation` | number | `0.014583333333333332` |
| `$.profiles.food.mountain.flat` | number | `0.0` |
| `$.profiles.food.mountain.decay` | number | `0.004` |
| `$.profiles.food.mountain.east` | number | `1.0` |
| `$.profiles.food.mountain.west` | number | `1.0` |
| `$.profiles.food.mountain.north` | number | `1.0` |
| `$.profiles.food.mountain.south` | number | `1.0` |
| `$.profiles.food.mountain.minimum` | number | `0.1` |
| `$.profiles.food.river` | object | — |
| `$.profiles.food.river.initial` | number | `8.0` |
| `$.profiles.food.river.capacity` | number | `100.0` |
| `$.profiles.food.river.permeability` | number | `0.0` |
| `$.profiles.food.river.generation` | number | `0.012499999999999999` |
| `$.profiles.food.river.flat` | number | `0.0` |
| `$.profiles.food.river.decay` | number | `0.004` |
| `$.profiles.food.river.east` | number | `1.0` |
| `$.profiles.food.river.west` | number | `1.0` |
| `$.profiles.food.river.north` | number | `1.0` |
| `$.profiles.food.river.south` | number | `1.0` |
| `$.profiles.food.river.minimum` | number | `0.1` |
| `$.profiles.food.bridge` | object | — |
| `$.profiles.food.bridge.initial` | number | `4.0` |
| `$.profiles.food.bridge.capacity` | number | `70.0` |
| `$.profiles.food.bridge.permeability` | number | `10.0` |
| `$.profiles.food.bridge.generation` | number | `0.0` |
| `$.profiles.food.bridge.flat` | number | `0.0` |
| `$.profiles.food.bridge.decay` | number | `0.004` |
| `$.profiles.food.bridge.east` | number | `1.0` |
| `$.profiles.food.bridge.west` | number | `1.0` |
| `$.profiles.food.bridge.north` | number | `1.0` |
| `$.profiles.food.bridge.south` | number | `1.0` |
| `$.profiles.food.bridge.minimum` | number | `0.1` |
| `$.profiles.food.swamp` | object | — |
| `$.profiles.food.swamp.initial` | number | `4.0` |
| `$.profiles.food.swamp.capacity` | number | `110.0` |
| `$.profiles.food.swamp.permeability` | number | `0.05` |
| `$.profiles.food.swamp.generation` | number | `0.008333333333333333` |
| `$.profiles.food.swamp.flat` | number | `0.0` |
| `$.profiles.food.swamp.decay` | number | `0.004` |
| `$.profiles.food.swamp.east` | number | `1.0` |
| `$.profiles.food.swamp.west` | number | `1.0` |
| `$.profiles.food.swamp.north` | number | `1.0` |
| `$.profiles.food.swamp.south` | number | `1.0` |
| `$.profiles.food.swamp.minimum` | number | `0.1` |
| `$.profiles.food.settlement` | object | — |
| `$.profiles.food.settlement.initial` | number | `70.0` |
| `$.profiles.food.settlement.capacity` | number | `400.0` |
| `$.profiles.food.settlement.permeability` | number | `1.0` |
| `$.profiles.food.settlement.generation` | number | `0.0` |
| `$.profiles.food.settlement.flat` | number | `0.0` |
| `$.profiles.food.settlement.decay` | number | `0.004` |
| `$.profiles.food.settlement.east` | number | `1.0` |
| `$.profiles.food.settlement.west` | number | `1.0` |
| `$.profiles.food.settlement.north` | number | `1.0` |
| `$.profiles.food.settlement.south` | number | `1.0` |
| `$.profiles.food.settlement.minimum` | number | `0.1` |
| `$.profiles.food.pasture` | object | — |
| `$.profiles.food.pasture.initial` | number | `14.0` |
| `$.profiles.food.pasture.capacity` | number | `100.0` |
| `$.profiles.food.pasture.permeability` | number | `1.0` |
| `$.profiles.food.pasture.generation` | number | `0.0` |
| `$.profiles.food.pasture.flat` | number | `0.0` |
| `$.profiles.food.pasture.decay` | number | `0.004` |
| `$.profiles.food.pasture.east` | number | `1.0` |
| `$.profiles.food.pasture.west` | number | `1.0` |
| `$.profiles.food.pasture.north` | number | `1.0` |
| `$.profiles.food.pasture.south` | number | `1.0` |
| `$.profiles.food.pasture.minimum` | number | `0.1` |
| `$.profiles.food.meadow` | object | — |
| `$.profiles.food.meadow.initial` | number | `14.0` |
| `$.profiles.food.meadow.capacity` | number | `100.0` |
| `$.profiles.food.meadow.permeability` | number | `1.0` |
| `$.profiles.food.meadow.generation` | number | `0.041666666666666664` |
| `$.profiles.food.meadow.flat` | number | `0.0` |
| `$.profiles.food.meadow.decay` | number | `0.004` |
| `$.profiles.food.meadow.east` | number | `1.0` |
| `$.profiles.food.meadow.west` | number | `1.0` |
| `$.profiles.food.meadow.north` | number | `1.0` |
| `$.profiles.food.meadow.south` | number | `1.0` |
| `$.profiles.food.meadow.minimum` | number | `0.1` |
| `$.profiles.food.field` | object | — |
| `$.profiles.food.field.initial` | number | `0.0` |
| `$.profiles.food.field.capacity` | number | `100.0` |
| `$.profiles.food.field.permeability` | number | `1.0` |
| `$.profiles.food.field.generation` | number | `0.0` |
| `$.profiles.food.field.flat` | number | `0.0` |
| `$.profiles.food.field.decay` | number | `0.004` |
| `$.profiles.food.field.east` | number | `1.0` |
| `$.profiles.food.field.west` | number | `1.0` |
| `$.profiles.food.field.north` | number | `1.0` |
| `$.profiles.food.field.south` | number | `1.0` |
| `$.profiles.food.field.minimum` | number | `0.1` |
| `$.profiles.water` | object | — |
| `$.profiles.water.road` | object | — |
| `$.profiles.water.road.initial` | number | `14.0` |
| `$.profiles.water.road.capacity` | number | `70.0` |
| `$.profiles.water.road.permeability` | number | `5.0` |
| `$.profiles.water.road.generation` | number | `0.02` |
| `$.profiles.water.road.flat` | number | `0.0` |
| `$.profiles.water.road.decay` | number | `0.002` |
| `$.profiles.water.road.east` | number | `1.0` |
| `$.profiles.water.road.west` | number | `1.0` |
| `$.profiles.water.road.north` | number | `1.0` |
| `$.profiles.water.road.south` | number | `1.0` |
| `$.profiles.water.road.minimum` | number | `0.0` |
| `$.profiles.water.forest` | object | — |
| `$.profiles.water.forest.initial` | number | `22.0` |
| `$.profiles.water.forest.capacity` | number | `100.0` |
| `$.profiles.water.forest.permeability` | number | `0.4` |
| `$.profiles.water.forest.generation` | number | `0.06` |
| `$.profiles.water.forest.flat` | number | `0.0` |
| `$.profiles.water.forest.decay` | number | `0.002` |
| `$.profiles.water.forest.east` | number | `1.0` |
| `$.profiles.water.forest.west` | number | `1.0` |
| `$.profiles.water.forest.north` | number | `1.0` |
| `$.profiles.water.forest.south` | number | `1.0` |
| `$.profiles.water.forest.minimum` | number | `0.0` |
| `$.profiles.water.mountain` | object | — |
| `$.profiles.water.mountain.initial` | number | `14.0` |
| `$.profiles.water.mountain.capacity` | number | `150.0` |
| `$.profiles.water.mountain.permeability` | number | `0.15` |
| `$.profiles.water.mountain.generation` | number | `0.16` |
| `$.profiles.water.mountain.flat` | number | `0.0` |
| `$.profiles.water.mountain.decay` | number | `0.002` |
| `$.profiles.water.mountain.east` | number | `1.0` |
| `$.profiles.water.mountain.west` | number | `1.0` |
| `$.profiles.water.mountain.north` | number | `1.0` |
| `$.profiles.water.mountain.south` | number | `1.0` |
| `$.profiles.water.mountain.minimum` | number | `0.0` |
| `$.profiles.water.river` | object | — |
| `$.profiles.water.river.initial` | number | `100.0` |
| `$.profiles.water.river.capacity` | number | `100.0` |
| `$.profiles.water.river.permeability` | number | `1.5` |
| `$.profiles.water.river.generation` | number | `10.0` |
| `$.profiles.water.river.flat` | number | `0.0` |
| `$.profiles.water.river.decay` | number | `0.002` |
| `$.profiles.water.river.east` | number | `1.0` |
| `$.profiles.water.river.west` | number | `1.0` |
| `$.profiles.water.river.north` | number | `1.0` |
| `$.profiles.water.river.south` | number | `1.0` |
| `$.profiles.water.river.minimum` | number | `0.0` |
| `$.profiles.water.bridge` | object | — |
| `$.profiles.water.bridge.initial` | number | `14.0` |
| `$.profiles.water.bridge.capacity` | number | `70.0` |
| `$.profiles.water.bridge.permeability` | number | `5.0` |
| `$.profiles.water.bridge.generation` | number | `0.04` |
| `$.profiles.water.bridge.flat` | number | `0.0` |
| `$.profiles.water.bridge.decay` | number | `0.002` |
| `$.profiles.water.bridge.east` | number | `1.0` |
| `$.profiles.water.bridge.west` | number | `1.0` |
| `$.profiles.water.bridge.north` | number | `1.0` |
| `$.profiles.water.bridge.south` | number | `1.0` |
| `$.profiles.water.bridge.minimum` | number | `0.0` |
| `$.profiles.water.swamp` | object | — |
| `$.profiles.water.swamp.initial` | number | `60.0` |
| `$.profiles.water.swamp.capacity` | number | `110.0` |
| `$.profiles.water.swamp.permeability` | number | `0.05` |
| `$.profiles.water.swamp.generation` | number | `1.0` |
| `$.profiles.water.swamp.flat` | number | `0.0` |
| `$.profiles.water.swamp.decay` | number | `0.002` |
| `$.profiles.water.swamp.east` | number | `1.0` |
| `$.profiles.water.swamp.west` | number | `1.0` |
| `$.profiles.water.swamp.north` | number | `1.0` |
| `$.profiles.water.swamp.south` | number | `1.0` |
| `$.profiles.water.swamp.minimum` | number | `0.0` |
| `$.profiles.water.settlement` | object | — |
| `$.profiles.water.settlement.initial` | number | `100.0` |
| `$.profiles.water.settlement.capacity` | number | `400.0` |
| `$.profiles.water.settlement.permeability` | number | `1.0` |
| `$.profiles.water.settlement.generation` | number | `0.04` |
| `$.profiles.water.settlement.flat` | number | `0.0` |
| `$.profiles.water.settlement.decay` | number | `0.002` |
| `$.profiles.water.settlement.east` | number | `1.0` |
| `$.profiles.water.settlement.west` | number | `1.0` |
| `$.profiles.water.settlement.north` | number | `1.0` |
| `$.profiles.water.settlement.south` | number | `1.0` |
| `$.profiles.water.settlement.minimum` | number | `0.0` |
| `$.profiles.water.pasture` | object | — |
| `$.profiles.water.pasture.initial` | number | `14.0` |
| `$.profiles.water.pasture.capacity` | number | `100.0` |
| `$.profiles.water.pasture.permeability` | number | `1.0` |
| `$.profiles.water.pasture.generation` | number | `0.04` |
| `$.profiles.water.pasture.flat` | number | `0.0` |
| `$.profiles.water.pasture.decay` | number | `0.002` |
| `$.profiles.water.pasture.east` | number | `1.0` |
| `$.profiles.water.pasture.west` | number | `1.0` |
| `$.profiles.water.pasture.north` | number | `1.0` |
| `$.profiles.water.pasture.south` | number | `1.0` |
| `$.profiles.water.pasture.minimum` | number | `0.0` |
| `$.profiles.water.meadow` | object | — |
| `$.profiles.water.meadow.initial` | number | `14.0` |
| `$.profiles.water.meadow.capacity` | number | `100.0` |
| `$.profiles.water.meadow.permeability` | number | `1.0` |
| `$.profiles.water.meadow.generation` | number | `0.04` |
| `$.profiles.water.meadow.flat` | number | `0.0` |
| `$.profiles.water.meadow.decay` | number | `0.002` |
| `$.profiles.water.meadow.east` | number | `1.0` |
| `$.profiles.water.meadow.west` | number | `1.0` |
| `$.profiles.water.meadow.north` | number | `1.0` |
| `$.profiles.water.meadow.south` | number | `1.0` |
| `$.profiles.water.meadow.minimum` | number | `0.0` |
| `$.profiles.water.field` | object | — |
| `$.profiles.water.field.initial` | number | `14.0` |
| `$.profiles.water.field.capacity` | number | `100.0` |
| `$.profiles.water.field.permeability` | number | `1.0` |
| `$.profiles.water.field.generation` | number | `0.04` |
| `$.profiles.water.field.flat` | number | `0.0` |
| `$.profiles.water.field.decay` | number | `0.002` |
| `$.profiles.water.field.east` | number | `1.0` |
| `$.profiles.water.field.west` | number | `1.0` |
| `$.profiles.water.field.north` | number | `1.0` |
| `$.profiles.water.field.south` | number | `1.0` |
| `$.profiles.water.field.minimum` | number | `0.0` |
| `$.profiles.wood` | object | — |
| `$.profiles.wood.road` | object | — |
| `$.profiles.wood.road.initial` | number | `7.0` |
| `$.profiles.wood.road.capacity` | number | `70.0` |
| `$.profiles.wood.road.permeability` | number | `5.0` |
| `$.profiles.wood.road.generation` | number | `0.0` |
| `$.profiles.wood.road.flat` | number | `0.0` |
| `$.profiles.wood.road.decay` | number | `0.0002` |
| `$.profiles.wood.road.east` | number | `1.0` |
| `$.profiles.wood.road.west` | number | `1.0` |
| `$.profiles.wood.road.north` | number | `1.0` |
| `$.profiles.wood.road.south` | number | `1.0` |
| `$.profiles.wood.road.minimum` | number | `0.0` |
| `$.profiles.wood.forest` | object | — |
| `$.profiles.wood.forest.initial` | number | `55.0` |
| `$.profiles.wood.forest.capacity` | number | `100.0` |
| `$.profiles.wood.forest.permeability` | number | `0.4` |
| `$.profiles.wood.forest.generation` | number | `1.0` |
| `$.profiles.wood.forest.flat` | number | `0.0` |
| `$.profiles.wood.forest.decay` | number | `0.0002` |
| `$.profiles.wood.forest.east` | number | `1.0` |
| `$.profiles.wood.forest.west` | number | `1.0` |
| `$.profiles.wood.forest.north` | number | `1.0` |
| `$.profiles.wood.forest.south` | number | `1.0` |
| `$.profiles.wood.forest.minimum` | number | `0.0` |
| `$.profiles.wood.mountain` | object | — |
| `$.profiles.wood.mountain.initial` | number | `7.0` |
| `$.profiles.wood.mountain.capacity` | number | `150.0` |
| `$.profiles.wood.mountain.permeability` | number | `0.15` |
| `$.profiles.wood.mountain.generation` | number | `0.02` |
| `$.profiles.wood.mountain.flat` | number | `0.0` |
| `$.profiles.wood.mountain.decay` | number | `0.0002` |
| `$.profiles.wood.mountain.east` | number | `1.0` |
| `$.profiles.wood.mountain.west` | number | `1.0` |
| `$.profiles.wood.mountain.north` | number | `1.0` |
| `$.profiles.wood.mountain.south` | number | `1.0` |
| `$.profiles.wood.mountain.minimum` | number | `0.0` |
| `$.profiles.wood.river` | object | — |
| `$.profiles.wood.river.initial` | number | `7.0` |
| `$.profiles.wood.river.capacity` | number | `100.0` |
| `$.profiles.wood.river.permeability` | number | `0.0` |
| `$.profiles.wood.river.generation` | number | `0.0` |
| `$.profiles.wood.river.flat` | number | `0.0` |
| `$.profiles.wood.river.decay` | number | `0.0002` |
| `$.profiles.wood.river.east` | number | `1.0` |
| `$.profiles.wood.river.west` | number | `1.0` |
| `$.profiles.wood.river.north` | number | `1.0` |
| `$.profiles.wood.river.south` | number | `1.0` |
| `$.profiles.wood.river.minimum` | number | `0.0` |
| `$.profiles.wood.bridge` | object | — |
| `$.profiles.wood.bridge.initial` | number | `7.0` |
| `$.profiles.wood.bridge.capacity` | number | `70.0` |
| `$.profiles.wood.bridge.permeability` | number | `5.0` |
| `$.profiles.wood.bridge.generation` | number | `0.0` |
| `$.profiles.wood.bridge.flat` | number | `0.0` |
| `$.profiles.wood.bridge.decay` | number | `0.0002` |
| `$.profiles.wood.bridge.east` | number | `1.0` |
| `$.profiles.wood.bridge.west` | number | `1.0` |
| `$.profiles.wood.bridge.north` | number | `1.0` |
| `$.profiles.wood.bridge.south` | number | `1.0` |
| `$.profiles.wood.bridge.minimum` | number | `0.0` |
| `$.profiles.wood.swamp` | object | — |
| `$.profiles.wood.swamp.initial` | number | `7.0` |
| `$.profiles.wood.swamp.capacity` | number | `110.0` |
| `$.profiles.wood.swamp.permeability` | number | `0.05` |
| `$.profiles.wood.swamp.generation` | number | `0.10000000000000002` |
| `$.profiles.wood.swamp.flat` | number | `0.0` |
| `$.profiles.wood.swamp.decay` | number | `0.0002` |
| `$.profiles.wood.swamp.east` | number | `1.0` |
| `$.profiles.wood.swamp.west` | number | `1.0` |
| `$.profiles.wood.swamp.north` | number | `1.0` |
| `$.profiles.wood.swamp.south` | number | `1.0` |
| `$.profiles.wood.swamp.minimum` | number | `0.0` |
| `$.profiles.wood.settlement` | object | — |
| `$.profiles.wood.settlement.initial` | number | `55.0` |
| `$.profiles.wood.settlement.capacity` | number | `400.0` |
| `$.profiles.wood.settlement.permeability` | number | `1.0` |
| `$.profiles.wood.settlement.generation` | number | `0.02` |
| `$.profiles.wood.settlement.flat` | number | `0.0` |
| `$.profiles.wood.settlement.decay` | number | `0.0002` |
| `$.profiles.wood.settlement.east` | number | `1.0` |
| `$.profiles.wood.settlement.west` | number | `1.0` |
| `$.profiles.wood.settlement.north` | number | `1.0` |
| `$.profiles.wood.settlement.south` | number | `1.0` |
| `$.profiles.wood.settlement.minimum` | number | `0.0` |
| `$.profiles.wood.pasture` | object | — |
| `$.profiles.wood.pasture.initial` | number | `7.0` |
| `$.profiles.wood.pasture.capacity` | number | `100.0` |
| `$.profiles.wood.pasture.permeability` | number | `1.0` |
| `$.profiles.wood.pasture.generation` | number | `0.02` |
| `$.profiles.wood.pasture.flat` | number | `0.0` |
| `$.profiles.wood.pasture.decay` | number | `0.0002` |
| `$.profiles.wood.pasture.east` | number | `1.0` |
| `$.profiles.wood.pasture.west` | number | `1.0` |
| `$.profiles.wood.pasture.north` | number | `1.0` |
| `$.profiles.wood.pasture.south` | number | `1.0` |
| `$.profiles.wood.pasture.minimum` | number | `0.0` |
| `$.profiles.wood.meadow` | object | — |
| `$.profiles.wood.meadow.initial` | number | `7.0` |
| `$.profiles.wood.meadow.capacity` | number | `100.0` |
| `$.profiles.wood.meadow.permeability` | number | `1.0` |
| `$.profiles.wood.meadow.generation` | number | `0.02` |
| `$.profiles.wood.meadow.flat` | number | `0.0` |
| `$.profiles.wood.meadow.decay` | number | `0.0002` |
| `$.profiles.wood.meadow.east` | number | `1.0` |
| `$.profiles.wood.meadow.west` | number | `1.0` |
| `$.profiles.wood.meadow.north` | number | `1.0` |
| `$.profiles.wood.meadow.south` | number | `1.0` |
| `$.profiles.wood.meadow.minimum` | number | `0.0` |
| `$.profiles.wood.field` | object | — |
| `$.profiles.wood.field.initial` | number | `7.0` |
| `$.profiles.wood.field.capacity` | number | `100.0` |
| `$.profiles.wood.field.permeability` | number | `1.0` |
| `$.profiles.wood.field.generation` | number | `0.02` |
| `$.profiles.wood.field.flat` | number | `0.0` |
| `$.profiles.wood.field.decay` | number | `0.0002` |
| `$.profiles.wood.field.east` | number | `1.0` |
| `$.profiles.wood.field.west` | number | `1.0` |
| `$.profiles.wood.field.north` | number | `1.0` |
| `$.profiles.wood.field.south` | number | `1.0` |
| `$.profiles.wood.field.minimum` | number | `0.0` |
| `$.profiles.goods` | object | — |
| `$.profiles.goods.road` | object | — |
| `$.profiles.goods.road.initial` | number | `0.0` |
| `$.profiles.goods.road.capacity` | number | `70.0` |
| `$.profiles.goods.road.permeability` | number | `5.0` |
| `$.profiles.goods.road.generation` | number | `0.0` |
| `$.profiles.goods.road.flat` | number | `0.0` |
| `$.profiles.goods.road.decay` | number | `0.0001` |
| `$.profiles.goods.road.east` | number | `1.0` |
| `$.profiles.goods.road.west` | number | `1.0` |
| `$.profiles.goods.road.north` | number | `1.0` |
| `$.profiles.goods.road.south` | number | `1.0` |
| `$.profiles.goods.road.minimum` | number | `0.0` |
| `$.profiles.goods.forest` | object | — |
| `$.profiles.goods.forest.initial` | number | `0.0` |
| `$.profiles.goods.forest.capacity` | number | `100.0` |
| `$.profiles.goods.forest.permeability` | number | `0.4` |
| `$.profiles.goods.forest.generation` | number | `0.0` |
| `$.profiles.goods.forest.flat` | number | `0.0` |
| `$.profiles.goods.forest.decay` | number | `0.0001` |
| `$.profiles.goods.forest.east` | number | `1.0` |
| `$.profiles.goods.forest.west` | number | `1.0` |
| `$.profiles.goods.forest.north` | number | `1.0` |
| `$.profiles.goods.forest.south` | number | `1.0` |
| `$.profiles.goods.forest.minimum` | number | `0.0` |
| `$.profiles.goods.mountain` | object | — |
| `$.profiles.goods.mountain.initial` | number | `0.0` |
| `$.profiles.goods.mountain.capacity` | number | `150.0` |
| `$.profiles.goods.mountain.permeability` | number | `0.15` |
| `$.profiles.goods.mountain.generation` | number | `0.0` |
| `$.profiles.goods.mountain.flat` | number | `0.0` |
| `$.profiles.goods.mountain.decay` | number | `0.0001` |
| `$.profiles.goods.mountain.east` | number | `1.0` |
| `$.profiles.goods.mountain.west` | number | `1.0` |
| `$.profiles.goods.mountain.north` | number | `1.0` |
| `$.profiles.goods.mountain.south` | number | `1.0` |
| `$.profiles.goods.mountain.minimum` | number | `0.0` |
| `$.profiles.goods.river` | object | — |
| `$.profiles.goods.river.initial` | number | `0.0` |
| `$.profiles.goods.river.capacity` | number | `100.0` |
| `$.profiles.goods.river.permeability` | number | `0.0` |
| `$.profiles.goods.river.generation` | number | `0.0` |
| `$.profiles.goods.river.flat` | number | `0.0` |
| `$.profiles.goods.river.decay` | number | `0.0001` |
| `$.profiles.goods.river.east` | number | `1.0` |
| `$.profiles.goods.river.west` | number | `1.0` |
| `$.profiles.goods.river.north` | number | `1.0` |
| `$.profiles.goods.river.south` | number | `1.0` |
| `$.profiles.goods.river.minimum` | number | `0.0` |
| `$.profiles.goods.bridge` | object | — |
| `$.profiles.goods.bridge.initial` | number | `0.0` |
| `$.profiles.goods.bridge.capacity` | number | `70.0` |
| `$.profiles.goods.bridge.permeability` | number | `5.0` |
| `$.profiles.goods.bridge.generation` | number | `0.0` |
| `$.profiles.goods.bridge.flat` | number | `0.0` |
| `$.profiles.goods.bridge.decay` | number | `0.0001` |
| `$.profiles.goods.bridge.east` | number | `1.0` |
| `$.profiles.goods.bridge.west` | number | `1.0` |
| `$.profiles.goods.bridge.north` | number | `1.0` |
| `$.profiles.goods.bridge.south` | number | `1.0` |
| `$.profiles.goods.bridge.minimum` | number | `0.0` |
| `$.profiles.goods.swamp` | object | — |
| `$.profiles.goods.swamp.initial` | number | `0.0` |
| `$.profiles.goods.swamp.capacity` | number | `110.0` |
| `$.profiles.goods.swamp.permeability` | number | `0.05` |
| `$.profiles.goods.swamp.generation` | number | `0.0` |
| `$.profiles.goods.swamp.flat` | number | `0.0` |
| `$.profiles.goods.swamp.decay` | number | `0.0001` |
| `$.profiles.goods.swamp.east` | number | `1.0` |
| `$.profiles.goods.swamp.west` | number | `1.0` |
| `$.profiles.goods.swamp.north` | number | `1.0` |
| `$.profiles.goods.swamp.south` | number | `1.0` |
| `$.profiles.goods.swamp.minimum` | number | `0.0` |
| `$.profiles.goods.settlement` | object | — |
| `$.profiles.goods.settlement.initial` | number | `30.0` |
| `$.profiles.goods.settlement.capacity` | number | `400.0` |
| `$.profiles.goods.settlement.permeability` | number | `1.0` |
| `$.profiles.goods.settlement.generation` | number | `0.0` |
| `$.profiles.goods.settlement.flat` | number | `0.0` |
| `$.profiles.goods.settlement.decay` | number | `0.0001` |
| `$.profiles.goods.settlement.east` | number | `1.0` |
| `$.profiles.goods.settlement.west` | number | `1.0` |
| `$.profiles.goods.settlement.north` | number | `1.0` |
| `$.profiles.goods.settlement.south` | number | `1.0` |
| `$.profiles.goods.settlement.minimum` | number | `0.0` |
| `$.profiles.goods.pasture` | object | — |
| `$.profiles.goods.pasture.initial` | number | `0.0` |
| `$.profiles.goods.pasture.capacity` | number | `100.0` |
| `$.profiles.goods.pasture.permeability` | number | `1.0` |
| `$.profiles.goods.pasture.generation` | number | `0.0` |
| `$.profiles.goods.pasture.flat` | number | `0.0` |
| `$.profiles.goods.pasture.decay` | number | `0.0001` |
| `$.profiles.goods.pasture.east` | number | `1.0` |
| `$.profiles.goods.pasture.west` | number | `1.0` |
| `$.profiles.goods.pasture.north` | number | `1.0` |
| `$.profiles.goods.pasture.south` | number | `1.0` |
| `$.profiles.goods.pasture.minimum` | number | `0.0` |
| `$.profiles.goods.meadow` | object | — |
| `$.profiles.goods.meadow.initial` | number | `0.0` |
| `$.profiles.goods.meadow.capacity` | number | `100.0` |
| `$.profiles.goods.meadow.permeability` | number | `1.0` |
| `$.profiles.goods.meadow.generation` | number | `0.0` |
| `$.profiles.goods.meadow.flat` | number | `0.0` |
| `$.profiles.goods.meadow.decay` | number | `0.0001` |
| `$.profiles.goods.meadow.east` | number | `1.0` |
| `$.profiles.goods.meadow.west` | number | `1.0` |
| `$.profiles.goods.meadow.north` | number | `1.0` |
| `$.profiles.goods.meadow.south` | number | `1.0` |
| `$.profiles.goods.meadow.minimum` | number | `0.0` |
| `$.profiles.goods.field` | object | — |
| `$.profiles.goods.field.initial` | number | `0.0` |
| `$.profiles.goods.field.capacity` | number | `100.0` |
| `$.profiles.goods.field.permeability` | number | `1.0` |
| `$.profiles.goods.field.generation` | number | `0.0` |
| `$.profiles.goods.field.flat` | number | `0.0` |
| `$.profiles.goods.field.decay` | number | `0.0001` |
| `$.profiles.goods.field.east` | number | `1.0` |
| `$.profiles.goods.field.west` | number | `1.0` |
| `$.profiles.goods.field.north` | number | `1.0` |
| `$.profiles.goods.field.south` | number | `1.0` |
| `$.profiles.goods.field.minimum` | number | `0.0` |
| `$.profiles.iron` | object | — |
| `$.profiles.iron.field` | object | — |
| `$.profiles.iron.field.capacity` | number | `100.0` |
| `$.profiles.iron.field.permeability` | number | `1.0` |
| `$.profiles.iron.field.generation` | number | `0.0` |
| `$.profiles.iron.field.flat` | number | `0.0` |
| `$.profiles.iron.field.decay` | number | `0.002` |
| `$.profiles.iron.field.east` | number | `1.0` |
| `$.profiles.iron.field.west` | number | `1.0` |
| `$.profiles.iron.field.north` | number | `1.0` |
| `$.profiles.iron.field.south` | number | `1.0` |
| `$.profiles.iron.field.minimum` | integer | `0` |
| `$.profiles.iron.field.initial` | integer | `0` |
| `$.profiles.iron.road` | object | — |
| `$.profiles.iron.road.capacity` | number | `70.0` |
| `$.profiles.iron.road.permeability` | number | `5.0` |
| `$.profiles.iron.road.generation` | number | `0.0` |
| `$.profiles.iron.road.flat` | number | `0.0` |
| `$.profiles.iron.road.decay` | number | `0.002` |
| `$.profiles.iron.road.east` | number | `1.0` |
| `$.profiles.iron.road.west` | number | `1.0` |
| `$.profiles.iron.road.north` | number | `1.0` |
| `$.profiles.iron.road.south` | number | `1.0` |
| `$.profiles.iron.road.minimum` | integer | `0` |
| `$.profiles.iron.road.initial` | integer | `0` |
| `$.profiles.iron.forest` | object | — |
| `$.profiles.iron.forest.capacity` | number | `100.0` |
| `$.profiles.iron.forest.permeability` | number | `0.4` |
| `$.profiles.iron.forest.generation` | number | `0.0` |
| `$.profiles.iron.forest.flat` | number | `0.0` |
| `$.profiles.iron.forest.decay` | number | `0.002` |
| `$.profiles.iron.forest.east` | number | `1.0` |
| `$.profiles.iron.forest.west` | number | `1.0` |
| `$.profiles.iron.forest.north` | number | `1.0` |
| `$.profiles.iron.forest.south` | number | `1.0` |
| `$.profiles.iron.forest.minimum` | integer | `0` |
| `$.profiles.iron.forest.initial` | integer | `0` |
| `$.profiles.iron.mountain` | object | — |
| `$.profiles.iron.mountain.capacity` | number | `150.0` |
| `$.profiles.iron.mountain.permeability` | number | `0.15` |
| `$.profiles.iron.mountain.generation` | number | `0.0` |
| `$.profiles.iron.mountain.flat` | number | `0.0` |
| `$.profiles.iron.mountain.decay` | number | `0.002` |
| `$.profiles.iron.mountain.east` | number | `1.0` |
| `$.profiles.iron.mountain.west` | number | `1.0` |
| `$.profiles.iron.mountain.north` | number | `1.0` |
| `$.profiles.iron.mountain.south` | number | `1.0` |
| `$.profiles.iron.mountain.minimum` | integer | `0` |
| `$.profiles.iron.mountain.initial` | integer | `0` |
| `$.profiles.iron.river` | object | — |
| `$.profiles.iron.river.capacity` | number | `100.0` |
| `$.profiles.iron.river.permeability` | number | `0.0` |
| `$.profiles.iron.river.generation` | number | `0.0` |
| `$.profiles.iron.river.flat` | number | `0.0` |
| `$.profiles.iron.river.decay` | number | `0.002` |
| `$.profiles.iron.river.east` | number | `1.0` |
| `$.profiles.iron.river.west` | number | `1.0` |
| `$.profiles.iron.river.north` | number | `1.0` |
| `$.profiles.iron.river.south` | number | `1.0` |
| `$.profiles.iron.river.minimum` | integer | `0` |
| `$.profiles.iron.river.initial` | integer | `0` |
| `$.profiles.iron.bridge` | object | — |
| `$.profiles.iron.bridge.capacity` | number | `70.0` |
| `$.profiles.iron.bridge.permeability` | number | `5.0` |
| `$.profiles.iron.bridge.generation` | number | `0.0` |
| `$.profiles.iron.bridge.flat` | number | `0.0` |
| `$.profiles.iron.bridge.decay` | number | `0.002` |
| `$.profiles.iron.bridge.east` | number | `1.0` |
| `$.profiles.iron.bridge.west` | number | `1.0` |
| `$.profiles.iron.bridge.north` | number | `1.0` |
| `$.profiles.iron.bridge.south` | number | `1.0` |
| `$.profiles.iron.bridge.minimum` | integer | `0` |
| `$.profiles.iron.bridge.initial` | integer | `0` |
| `$.profiles.iron.swamp` | object | — |
| `$.profiles.iron.swamp.capacity` | number | `110.0` |
| `$.profiles.iron.swamp.permeability` | number | `0.05` |
| `$.profiles.iron.swamp.generation` | number | `0.0` |
| `$.profiles.iron.swamp.flat` | number | `0.0` |
| `$.profiles.iron.swamp.decay` | number | `0.002` |
| `$.profiles.iron.swamp.east` | number | `1.0` |
| `$.profiles.iron.swamp.west` | number | `1.0` |
| `$.profiles.iron.swamp.north` | number | `1.0` |
| `$.profiles.iron.swamp.south` | number | `1.0` |
| `$.profiles.iron.swamp.minimum` | integer | `0` |
| `$.profiles.iron.swamp.initial` | integer | `0` |
| `$.profiles.iron.settlement` | object | — |
| `$.profiles.iron.settlement.capacity` | number | `400.0` |
| `$.profiles.iron.settlement.permeability` | number | `1.0` |
| `$.profiles.iron.settlement.generation` | number | `0.0` |
| `$.profiles.iron.settlement.flat` | number | `0.0` |
| `$.profiles.iron.settlement.decay` | number | `0.002` |
| `$.profiles.iron.settlement.east` | number | `1.0` |
| `$.profiles.iron.settlement.west` | number | `1.0` |
| `$.profiles.iron.settlement.north` | number | `1.0` |
| `$.profiles.iron.settlement.south` | number | `1.0` |
| `$.profiles.iron.settlement.minimum` | integer | `0` |
| `$.profiles.iron.settlement.initial` | integer | `0` |
| `$.profiles.iron.pasture` | object | — |
| `$.profiles.iron.pasture.capacity` | number | `100.0` |
| `$.profiles.iron.pasture.permeability` | number | `1.0` |
| `$.profiles.iron.pasture.generation` | integer | `0` |
| `$.profiles.iron.pasture.flat` | number | `0.0` |
| `$.profiles.iron.pasture.decay` | number | `0.002` |
| `$.profiles.iron.pasture.east` | number | `1.0` |
| `$.profiles.iron.pasture.west` | number | `1.0` |
| `$.profiles.iron.pasture.north` | number | `1.0` |
| `$.profiles.iron.pasture.south` | number | `1.0` |
| `$.profiles.iron.pasture.minimum` | integer | `0` |
| `$.profiles.iron.pasture.initial` | integer | `0` |
| `$.profiles.iron.meadow` | object | — |
| `$.profiles.iron.meadow.capacity` | number | `100.0` |
| `$.profiles.iron.meadow.permeability` | number | `1.0` |
| `$.profiles.iron.meadow.generation` | integer | `0` |
| `$.profiles.iron.meadow.flat` | number | `0.0` |
| `$.profiles.iron.meadow.decay` | number | `0.002` |
| `$.profiles.iron.meadow.east` | number | `1.0` |
| `$.profiles.iron.meadow.west` | number | `1.0` |
| `$.profiles.iron.meadow.north` | number | `1.0` |
| `$.profiles.iron.meadow.south` | number | `1.0` |
| `$.profiles.iron.meadow.minimum` | integer | `0` |
| `$.profiles.iron.meadow.initial` | integer | `0` |
| `$.profiles.boards` | object | — |
| `$.profiles.boards.field` | object | — |
| `$.profiles.boards.field.capacity` | number | `100.0` |
| `$.profiles.boards.field.permeability` | number | `1.0` |
| `$.profiles.boards.field.generation` | number | `0.0` |
| `$.profiles.boards.field.flat` | number | `0.0` |
| `$.profiles.boards.field.decay` | number | `0.002` |
| `$.profiles.boards.field.east` | number | `1.0` |
| `$.profiles.boards.field.west` | number | `1.0` |
| `$.profiles.boards.field.north` | number | `1.0` |
| `$.profiles.boards.field.south` | number | `1.0` |
| `$.profiles.boards.field.minimum` | integer | `0` |
| `$.profiles.boards.field.initial` | integer | `0` |
| `$.profiles.boards.road` | object | — |
| `$.profiles.boards.road.capacity` | number | `70.0` |
| `$.profiles.boards.road.permeability` | number | `5.0` |
| `$.profiles.boards.road.generation` | number | `0.0` |
| `$.profiles.boards.road.flat` | number | `0.0` |
| `$.profiles.boards.road.decay` | number | `0.002` |
| `$.profiles.boards.road.east` | number | `1.0` |
| `$.profiles.boards.road.west` | number | `1.0` |
| `$.profiles.boards.road.north` | number | `1.0` |
| `$.profiles.boards.road.south` | number | `1.0` |
| `$.profiles.boards.road.minimum` | integer | `0` |
| `$.profiles.boards.road.initial` | integer | `0` |
| `$.profiles.boards.forest` | object | — |
| `$.profiles.boards.forest.capacity` | number | `100.0` |
| `$.profiles.boards.forest.permeability` | number | `0.4` |
| `$.profiles.boards.forest.generation` | number | `0.0` |
| `$.profiles.boards.forest.flat` | number | `0.0` |
| `$.profiles.boards.forest.decay` | number | `0.002` |
| `$.profiles.boards.forest.east` | number | `1.0` |
| `$.profiles.boards.forest.west` | number | `1.0` |
| `$.profiles.boards.forest.north` | number | `1.0` |
| `$.profiles.boards.forest.south` | number | `1.0` |
| `$.profiles.boards.forest.minimum` | integer | `0` |
| `$.profiles.boards.forest.initial` | integer | `0` |
| `$.profiles.boards.mountain` | object | — |
| `$.profiles.boards.mountain.capacity` | number | `150.0` |
| `$.profiles.boards.mountain.permeability` | number | `0.15` |
| `$.profiles.boards.mountain.generation` | number | `0.0` |
| `$.profiles.boards.mountain.flat` | number | `0.0` |
| `$.profiles.boards.mountain.decay` | number | `0.002` |
| `$.profiles.boards.mountain.east` | number | `1.0` |
| `$.profiles.boards.mountain.west` | number | `1.0` |
| `$.profiles.boards.mountain.north` | number | `1.0` |
| `$.profiles.boards.mountain.south` | number | `1.0` |
| `$.profiles.boards.mountain.minimum` | integer | `0` |
| `$.profiles.boards.mountain.initial` | integer | `0` |
| `$.profiles.boards.river` | object | — |
| `$.profiles.boards.river.capacity` | number | `100.0` |
| `$.profiles.boards.river.permeability` | number | `0.0` |
| `$.profiles.boards.river.generation` | number | `0.0` |
| `$.profiles.boards.river.flat` | number | `0.0` |
| `$.profiles.boards.river.decay` | number | `0.002` |
| `$.profiles.boards.river.east` | number | `1.0` |
| `$.profiles.boards.river.west` | number | `1.0` |
| `$.profiles.boards.river.north` | number | `1.0` |
| `$.profiles.boards.river.south` | number | `1.0` |
| `$.profiles.boards.river.minimum` | integer | `0` |
| `$.profiles.boards.river.initial` | integer | `0` |
| `$.profiles.boards.bridge` | object | — |
| `$.profiles.boards.bridge.capacity` | number | `70.0` |
| `$.profiles.boards.bridge.permeability` | number | `5.0` |
| `$.profiles.boards.bridge.generation` | number | `0.0` |
| `$.profiles.boards.bridge.flat` | number | `0.0` |
| `$.profiles.boards.bridge.decay` | number | `0.002` |
| `$.profiles.boards.bridge.east` | number | `1.0` |
| `$.profiles.boards.bridge.west` | number | `1.0` |
| `$.profiles.boards.bridge.north` | number | `1.0` |
| `$.profiles.boards.bridge.south` | number | `1.0` |
| `$.profiles.boards.bridge.minimum` | integer | `0` |
| `$.profiles.boards.bridge.initial` | integer | `0` |
| `$.profiles.boards.swamp` | object | — |
| `$.profiles.boards.swamp.capacity` | number | `110.0` |
| `$.profiles.boards.swamp.permeability` | number | `0.05` |
| `$.profiles.boards.swamp.generation` | number | `0.0` |
| `$.profiles.boards.swamp.flat` | number | `0.0` |
| `$.profiles.boards.swamp.decay` | number | `0.002` |
| `$.profiles.boards.swamp.east` | number | `1.0` |
| `$.profiles.boards.swamp.west` | number | `1.0` |
| `$.profiles.boards.swamp.north` | number | `1.0` |
| `$.profiles.boards.swamp.south` | number | `1.0` |
| `$.profiles.boards.swamp.minimum` | integer | `0` |
| `$.profiles.boards.swamp.initial` | integer | `0` |
| `$.profiles.boards.settlement` | object | — |
| `$.profiles.boards.settlement.capacity` | number | `400.0` |
| `$.profiles.boards.settlement.permeability` | number | `1.0` |
| `$.profiles.boards.settlement.generation` | number | `0.0` |
| `$.profiles.boards.settlement.flat` | number | `0.0` |
| `$.profiles.boards.settlement.decay` | number | `0.002` |
| `$.profiles.boards.settlement.east` | number | `1.0` |
| `$.profiles.boards.settlement.west` | number | `1.0` |
| `$.profiles.boards.settlement.north` | number | `1.0` |
| `$.profiles.boards.settlement.south` | number | `1.0` |
| `$.profiles.boards.settlement.minimum` | integer | `0` |
| `$.profiles.boards.settlement.initial` | integer | `0` |
| `$.profiles.boards.pasture` | object | — |
| `$.profiles.boards.pasture.capacity` | number | `100.0` |
| `$.profiles.boards.pasture.permeability` | number | `1.0` |
| `$.profiles.boards.pasture.generation` | integer | `0` |
| `$.profiles.boards.pasture.flat` | number | `0.0` |
| `$.profiles.boards.pasture.decay` | number | `0.002` |
| `$.profiles.boards.pasture.east` | number | `1.0` |
| `$.profiles.boards.pasture.west` | number | `1.0` |
| `$.profiles.boards.pasture.north` | number | `1.0` |
| `$.profiles.boards.pasture.south` | number | `1.0` |
| `$.profiles.boards.pasture.minimum` | integer | `0` |
| `$.profiles.boards.pasture.initial` | integer | `0` |
| `$.profiles.boards.meadow` | object | — |
| `$.profiles.boards.meadow.capacity` | number | `100.0` |
| `$.profiles.boards.meadow.permeability` | number | `1.0` |
| `$.profiles.boards.meadow.generation` | integer | `0` |
| `$.profiles.boards.meadow.flat` | number | `0.0` |
| `$.profiles.boards.meadow.decay` | number | `0.002` |
| `$.profiles.boards.meadow.east` | number | `1.0` |
| `$.profiles.boards.meadow.west` | number | `1.0` |
| `$.profiles.boards.meadow.north` | number | `1.0` |
| `$.profiles.boards.meadow.south` | number | `1.0` |
| `$.profiles.boards.meadow.minimum` | integer | `0` |
| `$.profiles.boards.meadow.initial` | integer | `0` |

### `Engine/Models/Resources/Docs/source_manifest.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.legacyArchive` | string | `"ResourceLab_v0.4.1_STEP00.1_source.zip"` |
| `$.legacySha256` | string | `"a31e87ad229a7f314b8a8200d1f210815705c727e210658a5de0dcd7f8ebe14b"` |
| `$.legacyKernelSha256` | string | `"5c312b050892fcbfbb7227b67930833d62e7af1d56751bd5f424ec7d8bb87b35"` |
| `$.entityArchive` | string | `"EntityLab_07_source.zip"` |
| `$.entitySha256` | string | `"e3257a1d7611d8ad5e55a98798bd21440f31843f0b00b0d63311849172208e87"` |
| `$.entityKernelSha256` | string | `"83fbdc6ca9c675b8d2080d54c6a0ea77fee8be558ce1db2624200dfd5c70514a"` |
| `$.timeNormalization` | object | — |
| `$.timeNormalization.legacyOldTimeUnitHours` | integer | `1` |
| `$.timeNormalization.entityOldTimeUnitHours` | integer | `6` |
| `$.terrainAliases` | object | — |
| `$.terrainAliases.Marsh` | string | `"swamp"` |
| `$.terrainAliases.Town` | string | `"settlement"` |
| `$.resourceAliases` | object | — |
| `$.resourceAliases.Legacy Зерно` | string | `"food"` |
| `$.resourceAliases.Entity Food` | string | `"food"` |

### `Engine/Models/Resources/Tests/Fixtures/EntityLabFields.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.Food` | object | — |
| `$.Food.name` | string | `"Їжа"` |
| `$.Food.color` | string | `"#e5bb65"` |
| `$.Food.model` | integer | `1` |
| `$.Food.mobility` | number | `0.24` |
| `$.Food.alpha` | integer | `1` |
| `$.Food.beta` | number | `0.7` |
| `$.Food.diagonals` | boolean | `true` |
| `$.Food.prevent_corner_cut` | boolean | `true` |
| `$.Food.saturating` | boolean | `true` |
| `$.Water` | object | — |
| `$.Water.name` | string | `"Вода"` |
| `$.Water.color` | string | `"#6fbcd6"` |
| `$.Water.model` | integer | `3` |
| `$.Water.mobility` | number | `1.44` |
| `$.Water.alpha` | integer | `1` |
| `$.Water.beta` | number | `0.7` |
| `$.Water.diagonals` | boolean | `true` |
| `$.Water.prevent_corner_cut` | boolean | `true` |
| `$.Water.saturating` | boolean | `true` |
| `$.Wood` | object | — |
| `$.Wood.name` | string | `"Деревина"` |
| `$.Wood.color` | string | `"#9ec081"` |
| `$.Wood.model` | integer | `3` |
| `$.Wood.mobility` | number | `1.44` |
| `$.Wood.alpha` | integer | `1` |
| `$.Wood.beta` | number | `0.7` |
| `$.Wood.diagonals` | boolean | `true` |
| `$.Wood.prevent_corner_cut` | boolean | `true` |
| `$.Wood.saturating` | boolean | `true` |
| `$.Goods` | object | — |
| `$.Goods.name` | string | `"Вироби"` |
| `$.Goods.color` | string | `"#ca9bdc"` |
| `$.Goods.model` | integer | `3` |
| `$.Goods.mobility` | number | `1.44` |
| `$.Goods.alpha` | integer | `1` |
| `$.Goods.beta` | number | `0.7` |
| `$.Goods.diagonals` | boolean | `true` |
| `$.Goods.prevent_corner_cut` | boolean | `true` |
| `$.Goods.saturating` | boolean | `true` |

### `Engine/Models/Resources/Tests/Fixtures/EntityLabTerrain.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.Road` | object | — |
| `$.Road.name` | string | `"Дорога"` |
| `$.Road.color` | string | `"#cdbb8e"` |
| `$.Road.passable` | boolean | `true` |
| `$.Road.moveCost` | number | `0.55` |
| `$.Road.visionObstruction` | integer | `0` |
| `$.Road.resources` | object | — |
| `$.Road.resources.Food` | object | — |
| `$.Road.resources.Food.initial` | integer | `4` |
| `$.Road.resources.Food.capacity` | integer | `70` |
| `$.Road.resources.Food.p` | integer | `10` |
| `$.Road.resources.Food.generation` | number | `0.0` |
| `$.Road.resources.Food.flat` | integer | `0` |
| `$.Road.resources.Food.decay` | number | `0.024` |
| `$.Road.resources.Food.east` | integer | `1` |
| `$.Road.resources.Food.west` | integer | `1` |
| `$.Road.resources.Food.north` | integer | `1` |
| `$.Road.resources.Food.south` | integer | `1` |
| `$.Road.resources.Food.minimum` | number | `0.1` |
| `$.Road.resources.Water` | object | — |
| `$.Road.resources.Water.initial` | integer | `14` |
| `$.Road.resources.Water.capacity` | integer | `70` |
| `$.Road.resources.Water.p` | integer | `5` |
| `$.Road.resources.Water.generation` | number | `0.12` |
| `$.Road.resources.Water.flat` | integer | `0` |
| `$.Road.resources.Water.decay` | number | `0.012` |
| `$.Road.resources.Water.east` | integer | `1` |
| `$.Road.resources.Water.west` | integer | `1` |
| `$.Road.resources.Water.north` | integer | `1` |
| `$.Road.resources.Water.south` | integer | `1` |
| `$.Road.resources.Water.minimum` | integer | `0` |
| `$.Road.resources.Wood` | object | — |
| `$.Road.resources.Wood.initial` | integer | `7` |
| `$.Road.resources.Wood.capacity` | integer | `70` |
| `$.Road.resources.Wood.p` | integer | `5` |
| `$.Road.resources.Wood.generation` | integer | `0` |
| `$.Road.resources.Wood.flat` | integer | `0` |
| `$.Road.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Road.resources.Wood.east` | integer | `1` |
| `$.Road.resources.Wood.west` | integer | `1` |
| `$.Road.resources.Wood.north` | integer | `1` |
| `$.Road.resources.Wood.south` | integer | `1` |
| `$.Road.resources.Wood.minimum` | integer | `0` |
| `$.Road.resources.Goods` | object | — |
| `$.Road.resources.Goods.initial` | integer | `0` |
| `$.Road.resources.Goods.capacity` | integer | `70` |
| `$.Road.resources.Goods.p` | integer | `5` |
| `$.Road.resources.Goods.generation` | integer | `0` |
| `$.Road.resources.Goods.flat` | integer | `0` |
| `$.Road.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Road.resources.Goods.east` | integer | `1` |
| `$.Road.resources.Goods.west` | integer | `1` |
| `$.Road.resources.Goods.north` | integer | `1` |
| `$.Road.resources.Goods.south` | integer | `1` |
| `$.Road.resources.Goods.minimum` | integer | `0` |
| `$.Road.influencePermeability` | integer | `1` |
| `$.Road.neutralInfluence` | number | `0.003` |
| `$.Forest` | object | — |
| `$.Forest.name` | string | `"Ліс"` |
| `$.Forest.color` | string | `"#597655"` |
| `$.Forest.passable` | boolean | `true` |
| `$.Forest.moveCost` | number | `1.65` |
| `$.Forest.visionObstruction` | number | `1.1` |
| `$.Forest.resources` | object | — |
| `$.Forest.resources.Food` | object | — |
| `$.Forest.resources.Food.initial` | integer | `10` |
| `$.Forest.resources.Food.capacity` | integer | `100` |
| `$.Forest.resources.Food.p` | number | `0.4` |
| `$.Forest.resources.Food.generation` | number | `0.5` |
| `$.Forest.resources.Food.flat` | integer | `0` |
| `$.Forest.resources.Food.decay` | number | `0.024` |
| `$.Forest.resources.Food.east` | integer | `1` |
| `$.Forest.resources.Food.west` | integer | `1` |
| `$.Forest.resources.Food.north` | integer | `1` |
| `$.Forest.resources.Food.south` | integer | `1` |
| `$.Forest.resources.Food.minimum` | number | `0.1` |
| `$.Forest.resources.Water` | object | — |
| `$.Forest.resources.Water.initial` | integer | `22` |
| `$.Forest.resources.Water.capacity` | integer | `100` |
| `$.Forest.resources.Water.p` | number | `0.4` |
| `$.Forest.resources.Water.generation` | number | `0.36` |
| `$.Forest.resources.Water.flat` | integer | `0` |
| `$.Forest.resources.Water.decay` | number | `0.012` |
| `$.Forest.resources.Water.east` | integer | `1` |
| `$.Forest.resources.Water.west` | integer | `1` |
| `$.Forest.resources.Water.north` | integer | `1` |
| `$.Forest.resources.Water.south` | integer | `1` |
| `$.Forest.resources.Water.minimum` | integer | `0` |
| `$.Forest.resources.Wood` | object | — |
| `$.Forest.resources.Wood.initial` | integer | `55` |
| `$.Forest.resources.Wood.capacity` | integer | `100` |
| `$.Forest.resources.Wood.p` | number | `0.4` |
| `$.Forest.resources.Wood.generation` | number | `6.0` |
| `$.Forest.resources.Wood.flat` | integer | `0` |
| `$.Forest.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Forest.resources.Wood.east` | integer | `1` |
| `$.Forest.resources.Wood.west` | integer | `1` |
| `$.Forest.resources.Wood.north` | integer | `1` |
| `$.Forest.resources.Wood.south` | integer | `1` |
| `$.Forest.resources.Wood.minimum` | integer | `0` |
| `$.Forest.resources.Goods` | object | — |
| `$.Forest.resources.Goods.initial` | integer | `0` |
| `$.Forest.resources.Goods.capacity` | integer | `100` |
| `$.Forest.resources.Goods.p` | number | `0.4` |
| `$.Forest.resources.Goods.generation` | integer | `0` |
| `$.Forest.resources.Goods.flat` | integer | `0` |
| `$.Forest.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Forest.resources.Goods.east` | integer | `1` |
| `$.Forest.resources.Goods.west` | integer | `1` |
| `$.Forest.resources.Goods.north` | integer | `1` |
| `$.Forest.resources.Goods.south` | integer | `1` |
| `$.Forest.resources.Goods.minimum` | integer | `0` |
| `$.Forest.influencePermeability` | number | `0.48` |
| `$.Forest.neutralInfluence` | number | `0.25` |
| `$.Mountain` | object | — |
| `$.Mountain.name` | string | `"Гори"` |
| `$.Mountain.color` | string | `"#929084"` |
| `$.Mountain.passable` | boolean | `true` |
| `$.Mountain.moveCost` | number | `3.8` |
| `$.Mountain.visionObstruction` | number | `2.8` |
| `$.Mountain.resources` | object | — |
| `$.Mountain.resources.Food` | object | — |
| `$.Mountain.resources.Food.initial` | integer | `4` |
| `$.Mountain.resources.Food.capacity` | integer | `150` |
| `$.Mountain.resources.Food.p` | number | `0.15` |
| `$.Mountain.resources.Food.generation` | number | `0.0875` |
| `$.Mountain.resources.Food.flat` | integer | `0` |
| `$.Mountain.resources.Food.decay` | number | `0.024` |
| `$.Mountain.resources.Food.east` | integer | `1` |
| `$.Mountain.resources.Food.west` | integer | `1` |
| `$.Mountain.resources.Food.north` | integer | `1` |
| `$.Mountain.resources.Food.south` | integer | `1` |
| `$.Mountain.resources.Food.minimum` | number | `0.1` |
| `$.Mountain.resources.Water` | object | — |
| `$.Mountain.resources.Water.initial` | integer | `14` |
| `$.Mountain.resources.Water.capacity` | integer | `150` |
| `$.Mountain.resources.Water.p` | number | `0.15` |
| `$.Mountain.resources.Water.generation` | number | `0.96` |
| `$.Mountain.resources.Water.flat` | integer | `0` |
| `$.Mountain.resources.Water.decay` | number | `0.012` |
| `$.Mountain.resources.Water.east` | integer | `1` |
| `$.Mountain.resources.Water.west` | integer | `1` |
| `$.Mountain.resources.Water.north` | integer | `1` |
| `$.Mountain.resources.Water.south` | integer | `1` |
| `$.Mountain.resources.Water.minimum` | integer | `0` |
| `$.Mountain.resources.Wood` | object | — |
| `$.Mountain.resources.Wood.initial` | integer | `7` |
| `$.Mountain.resources.Wood.capacity` | integer | `150` |
| `$.Mountain.resources.Wood.p` | number | `0.15` |
| `$.Mountain.resources.Wood.generation` | number | `0.12` |
| `$.Mountain.resources.Wood.flat` | integer | `0` |
| `$.Mountain.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Mountain.resources.Wood.east` | integer | `1` |
| `$.Mountain.resources.Wood.west` | integer | `1` |
| `$.Mountain.resources.Wood.north` | integer | `1` |
| `$.Mountain.resources.Wood.south` | integer | `1` |
| `$.Mountain.resources.Wood.minimum` | integer | `0` |
| `$.Mountain.resources.Goods` | object | — |
| `$.Mountain.resources.Goods.initial` | integer | `0` |
| `$.Mountain.resources.Goods.capacity` | integer | `150` |
| `$.Mountain.resources.Goods.p` | number | `0.15` |
| `$.Mountain.resources.Goods.generation` | integer | `0` |
| `$.Mountain.resources.Goods.flat` | integer | `0` |
| `$.Mountain.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Mountain.resources.Goods.east` | integer | `1` |
| `$.Mountain.resources.Goods.west` | integer | `1` |
| `$.Mountain.resources.Goods.north` | integer | `1` |
| `$.Mountain.resources.Goods.south` | integer | `1` |
| `$.Mountain.resources.Goods.minimum` | integer | `0` |
| `$.Mountain.influencePermeability` | number | `0.22` |
| `$.Mountain.neutralInfluence` | number | `0.4` |
| `$.River` | object | — |
| `$.River.name` | string | `"Річка"` |
| `$.River.color` | string | `"#658e98"` |
| `$.River.passable` | boolean | `false` |
| `$.River.moveCost` | integer | `1` |
| `$.River.visionObstruction` | integer | `0` |
| `$.River.resources` | object | — |
| `$.River.resources.Food` | object | — |
| `$.River.resources.Food.initial` | integer | `8` |
| `$.River.resources.Food.capacity` | integer | `100` |
| `$.River.resources.Food.p` | integer | `0` |
| `$.River.resources.Food.generation` | number | `0.075` |
| `$.River.resources.Food.flat` | integer | `0` |
| `$.River.resources.Food.decay` | number | `0.024` |
| `$.River.resources.Food.east` | integer | `1` |
| `$.River.resources.Food.west` | integer | `1` |
| `$.River.resources.Food.north` | integer | `1` |
| `$.River.resources.Food.south` | integer | `1` |
| `$.River.resources.Food.minimum` | number | `0.1` |
| `$.River.resources.Water` | object | — |
| `$.River.resources.Water.initial` | integer | `100` |
| `$.River.resources.Water.capacity` | integer | `100` |
| `$.River.resources.Water.p` | number | `1.5` |
| `$.River.resources.Water.generation` | integer | `60` |
| `$.River.resources.Water.flat` | integer | `0` |
| `$.River.resources.Water.decay` | number | `0.012` |
| `$.River.resources.Water.east` | integer | `1` |
| `$.River.resources.Water.west` | integer | `1` |
| `$.River.resources.Water.north` | integer | `1` |
| `$.River.resources.Water.south` | integer | `1` |
| `$.River.resources.Water.minimum` | integer | `0` |
| `$.River.resources.Wood` | object | — |
| `$.River.resources.Wood.initial` | integer | `7` |
| `$.River.resources.Wood.capacity` | integer | `100` |
| `$.River.resources.Wood.p` | integer | `0` |
| `$.River.resources.Wood.generation` | integer | `0` |
| `$.River.resources.Wood.flat` | integer | `0` |
| `$.River.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.River.resources.Wood.east` | integer | `1` |
| `$.River.resources.Wood.west` | integer | `1` |
| `$.River.resources.Wood.north` | integer | `1` |
| `$.River.resources.Wood.south` | integer | `1` |
| `$.River.resources.Wood.minimum` | integer | `0` |
| `$.River.resources.Goods` | object | — |
| `$.River.resources.Goods.initial` | integer | `0` |
| `$.River.resources.Goods.capacity` | integer | `100` |
| `$.River.resources.Goods.p` | integer | `0` |
| `$.River.resources.Goods.generation` | integer | `0` |
| `$.River.resources.Goods.flat` | integer | `0` |
| `$.River.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.River.resources.Goods.east` | integer | `1` |
| `$.River.resources.Goods.west` | integer | `1` |
| `$.River.resources.Goods.north` | integer | `1` |
| `$.River.resources.Goods.south` | integer | `1` |
| `$.River.resources.Goods.minimum` | integer | `0` |
| `$.River.influencePermeability` | integer | `0` |
| `$.River.neutralInfluence` | number | `0.01` |
| `$.Bridge` | object | — |
| `$.Bridge.name` | string | `"Міст"` |
| `$.Bridge.color` | string | `"#d9bc88"` |
| `$.Bridge.passable` | boolean | `true` |
| `$.Bridge.moveCost` | number | `0.55` |
| `$.Bridge.visionObstruction` | integer | `0` |
| `$.Bridge.resources` | object | — |
| `$.Bridge.resources.Food` | object | — |
| `$.Bridge.resources.Food.initial` | integer | `4` |
| `$.Bridge.resources.Food.capacity` | integer | `70` |
| `$.Bridge.resources.Food.p` | integer | `10` |
| `$.Bridge.resources.Food.generation` | number | `0.0` |
| `$.Bridge.resources.Food.flat` | integer | `0` |
| `$.Bridge.resources.Food.decay` | number | `0.024` |
| `$.Bridge.resources.Food.east` | integer | `1` |
| `$.Bridge.resources.Food.west` | integer | `1` |
| `$.Bridge.resources.Food.north` | integer | `1` |
| `$.Bridge.resources.Food.south` | integer | `1` |
| `$.Bridge.resources.Food.minimum` | number | `0.1` |
| `$.Bridge.resources.Water` | object | — |
| `$.Bridge.resources.Water.initial` | integer | `14` |
| `$.Bridge.resources.Water.capacity` | integer | `70` |
| `$.Bridge.resources.Water.p` | integer | `5` |
| `$.Bridge.resources.Water.generation` | number | `0.24` |
| `$.Bridge.resources.Water.flat` | integer | `0` |
| `$.Bridge.resources.Water.decay` | number | `0.012` |
| `$.Bridge.resources.Water.east` | integer | `1` |
| `$.Bridge.resources.Water.west` | integer | `1` |
| `$.Bridge.resources.Water.north` | integer | `1` |
| `$.Bridge.resources.Water.south` | integer | `1` |
| `$.Bridge.resources.Water.minimum` | integer | `0` |
| `$.Bridge.resources.Wood` | object | — |
| `$.Bridge.resources.Wood.initial` | integer | `7` |
| `$.Bridge.resources.Wood.capacity` | integer | `70` |
| `$.Bridge.resources.Wood.p` | integer | `5` |
| `$.Bridge.resources.Wood.generation` | integer | `0` |
| `$.Bridge.resources.Wood.flat` | integer | `0` |
| `$.Bridge.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Bridge.resources.Wood.east` | integer | `1` |
| `$.Bridge.resources.Wood.west` | integer | `1` |
| `$.Bridge.resources.Wood.north` | integer | `1` |
| `$.Bridge.resources.Wood.south` | integer | `1` |
| `$.Bridge.resources.Wood.minimum` | integer | `0` |
| `$.Bridge.resources.Goods` | object | — |
| `$.Bridge.resources.Goods.initial` | integer | `0` |
| `$.Bridge.resources.Goods.capacity` | integer | `70` |
| `$.Bridge.resources.Goods.p` | integer | `5` |
| `$.Bridge.resources.Goods.generation` | integer | `0` |
| `$.Bridge.resources.Goods.flat` | integer | `0` |
| `$.Bridge.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Bridge.resources.Goods.east` | integer | `1` |
| `$.Bridge.resources.Goods.west` | integer | `1` |
| `$.Bridge.resources.Goods.north` | integer | `1` |
| `$.Bridge.resources.Goods.south` | integer | `1` |
| `$.Bridge.resources.Goods.minimum` | integer | `0` |
| `$.Bridge.influencePermeability` | integer | `1` |
| `$.Bridge.neutralInfluence` | number | `0.002` |
| `$.Marsh` | object | — |
| `$.Marsh.name` | string | `"Болото"` |
| `$.Marsh.color` | string | `"#71887a"` |
| `$.Marsh.passable` | boolean | `true` |
| `$.Marsh.moveCost` | integer | `3` |
| `$.Marsh.visionObstruction` | integer | `0` |
| `$.Marsh.resources` | object | — |
| `$.Marsh.resources.Food` | object | — |
| `$.Marsh.resources.Food.initial` | integer | `4` |
| `$.Marsh.resources.Food.capacity` | integer | `110` |
| `$.Marsh.resources.Food.p` | number | `0.05` |
| `$.Marsh.resources.Food.generation` | number | `0.05` |
| `$.Marsh.resources.Food.flat` | integer | `0` |
| `$.Marsh.resources.Food.decay` | number | `0.024` |
| `$.Marsh.resources.Food.east` | integer | `1` |
| `$.Marsh.resources.Food.west` | integer | `1` |
| `$.Marsh.resources.Food.north` | integer | `1` |
| `$.Marsh.resources.Food.south` | integer | `1` |
| `$.Marsh.resources.Food.minimum` | number | `0.1` |
| `$.Marsh.resources.Water` | object | — |
| `$.Marsh.resources.Water.initial` | integer | `60` |
| `$.Marsh.resources.Water.capacity` | integer | `110` |
| `$.Marsh.resources.Water.p` | number | `0.05` |
| `$.Marsh.resources.Water.generation` | number | `6.0` |
| `$.Marsh.resources.Water.flat` | integer | `0` |
| `$.Marsh.resources.Water.decay` | number | `0.012` |
| `$.Marsh.resources.Water.east` | integer | `1` |
| `$.Marsh.resources.Water.west` | integer | `1` |
| `$.Marsh.resources.Water.north` | integer | `1` |
| `$.Marsh.resources.Water.south` | integer | `1` |
| `$.Marsh.resources.Water.minimum` | integer | `0` |
| `$.Marsh.resources.Wood` | object | — |
| `$.Marsh.resources.Wood.initial` | integer | `7` |
| `$.Marsh.resources.Wood.capacity` | integer | `110` |
| `$.Marsh.resources.Wood.p` | number | `0.05` |
| `$.Marsh.resources.Wood.generation` | number | `0.6000000000000001` |
| `$.Marsh.resources.Wood.flat` | integer | `0` |
| `$.Marsh.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Marsh.resources.Wood.east` | integer | `1` |
| `$.Marsh.resources.Wood.west` | integer | `1` |
| `$.Marsh.resources.Wood.north` | integer | `1` |
| `$.Marsh.resources.Wood.south` | integer | `1` |
| `$.Marsh.resources.Wood.minimum` | integer | `0` |
| `$.Marsh.resources.Goods` | object | — |
| `$.Marsh.resources.Goods.initial` | integer | `0` |
| `$.Marsh.resources.Goods.capacity` | integer | `110` |
| `$.Marsh.resources.Goods.p` | number | `0.05` |
| `$.Marsh.resources.Goods.generation` | integer | `0` |
| `$.Marsh.resources.Goods.flat` | integer | `0` |
| `$.Marsh.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Marsh.resources.Goods.east` | integer | `1` |
| `$.Marsh.resources.Goods.west` | integer | `1` |
| `$.Marsh.resources.Goods.north` | integer | `1` |
| `$.Marsh.resources.Goods.south` | integer | `1` |
| `$.Marsh.resources.Goods.minimum` | integer | `0` |
| `$.Marsh.influencePermeability` | number | `0.2` |
| `$.Marsh.neutralInfluence` | number | `0.4` |
| `$.Town` | object | — |
| `$.Town.name` | string | `"Поселення"` |
| `$.Town.color` | string | `"#ae8669"` |
| `$.Town.passable` | boolean | `true` |
| `$.Town.moveCost` | number | `0.8` |
| `$.Town.visionObstruction` | integer | `0` |
| `$.Town.resources` | object | — |
| `$.Town.resources.Food` | object | — |
| `$.Town.resources.Food.initial` | integer | `70` |
| `$.Town.resources.Food.capacity` | integer | `400` |
| `$.Town.resources.Food.p` | integer | `1` |
| `$.Town.resources.Food.generation` | number | `0.0` |
| `$.Town.resources.Food.flat` | integer | `0` |
| `$.Town.resources.Food.decay` | number | `0.024` |
| `$.Town.resources.Food.east` | integer | `1` |
| `$.Town.resources.Food.west` | integer | `1` |
| `$.Town.resources.Food.north` | integer | `1` |
| `$.Town.resources.Food.south` | integer | `1` |
| `$.Town.resources.Food.minimum` | number | `0.1` |
| `$.Town.resources.Water` | object | — |
| `$.Town.resources.Water.initial` | integer | `100` |
| `$.Town.resources.Water.capacity` | integer | `400` |
| `$.Town.resources.Water.p` | integer | `1` |
| `$.Town.resources.Water.generation` | number | `0.24` |
| `$.Town.resources.Water.flat` | integer | `0` |
| `$.Town.resources.Water.decay` | number | `0.012` |
| `$.Town.resources.Water.east` | integer | `1` |
| `$.Town.resources.Water.west` | integer | `1` |
| `$.Town.resources.Water.north` | integer | `1` |
| `$.Town.resources.Water.south` | integer | `1` |
| `$.Town.resources.Water.minimum` | integer | `0` |
| `$.Town.resources.Wood` | object | — |
| `$.Town.resources.Wood.initial` | integer | `55` |
| `$.Town.resources.Wood.capacity` | integer | `400` |
| `$.Town.resources.Wood.p` | integer | `1` |
| `$.Town.resources.Wood.generation` | number | `0.12` |
| `$.Town.resources.Wood.flat` | integer | `0` |
| `$.Town.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Town.resources.Wood.east` | integer | `1` |
| `$.Town.resources.Wood.west` | integer | `1` |
| `$.Town.resources.Wood.north` | integer | `1` |
| `$.Town.resources.Wood.south` | integer | `1` |
| `$.Town.resources.Wood.minimum` | integer | `0` |
| `$.Town.resources.Goods` | object | — |
| `$.Town.resources.Goods.initial` | integer | `30` |
| `$.Town.resources.Goods.capacity` | integer | `400` |
| `$.Town.resources.Goods.p` | integer | `1` |
| `$.Town.resources.Goods.generation` | integer | `0` |
| `$.Town.resources.Goods.flat` | integer | `0` |
| `$.Town.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Town.resources.Goods.east` | integer | `1` |
| `$.Town.resources.Goods.west` | integer | `1` |
| `$.Town.resources.Goods.north` | integer | `1` |
| `$.Town.resources.Goods.south` | integer | `1` |
| `$.Town.resources.Goods.minimum` | integer | `0` |
| `$.Town.influencePermeability` | integer | `1` |
| `$.Town.neutralInfluence` | number | `0.003` |
| `$.Pasture` | object | — |
| `$.Pasture.name` | string | `"Пасовище"` |
| `$.Pasture.color` | string | `"#9eac72"` |
| `$.Pasture.passable` | boolean | `true` |
| `$.Pasture.moveCost` | integer | `1` |
| `$.Pasture.visionObstruction` | integer | `0` |
| `$.Pasture.resources` | object | — |
| `$.Pasture.resources.Food` | object | — |
| `$.Pasture.resources.Food.initial` | integer | `14` |
| `$.Pasture.resources.Food.capacity` | integer | `100` |
| `$.Pasture.resources.Food.p` | integer | `1` |
| `$.Pasture.resources.Food.generation` | integer | `0` |
| `$.Pasture.resources.Food.flat` | integer | `0` |
| `$.Pasture.resources.Food.decay` | number | `0.024` |
| `$.Pasture.resources.Food.east` | integer | `1` |
| `$.Pasture.resources.Food.west` | integer | `1` |
| `$.Pasture.resources.Food.north` | integer | `1` |
| `$.Pasture.resources.Food.south` | integer | `1` |
| `$.Pasture.resources.Food.minimum` | number | `0.1` |
| `$.Pasture.resources.Water` | object | — |
| `$.Pasture.resources.Water.initial` | integer | `14` |
| `$.Pasture.resources.Water.capacity` | integer | `100` |
| `$.Pasture.resources.Water.p` | integer | `1` |
| `$.Pasture.resources.Water.generation` | number | `0.24` |
| `$.Pasture.resources.Water.flat` | integer | `0` |
| `$.Pasture.resources.Water.decay` | number | `0.012` |
| `$.Pasture.resources.Water.east` | integer | `1` |
| `$.Pasture.resources.Water.west` | integer | `1` |
| `$.Pasture.resources.Water.north` | integer | `1` |
| `$.Pasture.resources.Water.south` | integer | `1` |
| `$.Pasture.resources.Water.minimum` | integer | `0` |
| `$.Pasture.resources.Wood` | object | — |
| `$.Pasture.resources.Wood.initial` | integer | `7` |
| `$.Pasture.resources.Wood.capacity` | integer | `100` |
| `$.Pasture.resources.Wood.p` | integer | `1` |
| `$.Pasture.resources.Wood.generation` | number | `0.12` |
| `$.Pasture.resources.Wood.flat` | integer | `0` |
| `$.Pasture.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Pasture.resources.Wood.east` | integer | `1` |
| `$.Pasture.resources.Wood.west` | integer | `1` |
| `$.Pasture.resources.Wood.north` | integer | `1` |
| `$.Pasture.resources.Wood.south` | integer | `1` |
| `$.Pasture.resources.Wood.minimum` | integer | `0` |
| `$.Pasture.resources.Goods` | object | — |
| `$.Pasture.resources.Goods.initial` | integer | `0` |
| `$.Pasture.resources.Goods.capacity` | integer | `100` |
| `$.Pasture.resources.Goods.p` | integer | `1` |
| `$.Pasture.resources.Goods.generation` | integer | `0` |
| `$.Pasture.resources.Goods.flat` | integer | `0` |
| `$.Pasture.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Pasture.resources.Goods.east` | integer | `1` |
| `$.Pasture.resources.Goods.west` | integer | `1` |
| `$.Pasture.resources.Goods.north` | integer | `1` |
| `$.Pasture.resources.Goods.south` | integer | `1` |
| `$.Pasture.resources.Goods.minimum` | integer | `0` |
| `$.Pasture.influencePermeability` | number | `0.85` |
| `$.Pasture.neutralInfluence` | number | `0.02` |
| `$.Meadow` | object | — |
| `$.Meadow.name` | string | `"Лука"` |
| `$.Meadow.color` | string | `"#82a579"` |
| `$.Meadow.passable` | boolean | `true` |
| `$.Meadow.moveCost` | integer | `1` |
| `$.Meadow.visionObstruction` | integer | `0` |
| `$.Meadow.resources` | object | — |
| `$.Meadow.resources.Food` | object | — |
| `$.Meadow.resources.Food.initial` | integer | `14` |
| `$.Meadow.resources.Food.capacity` | integer | `100` |
| `$.Meadow.resources.Food.p` | integer | `1` |
| `$.Meadow.resources.Food.generation` | number | `0.25` |
| `$.Meadow.resources.Food.flat` | integer | `0` |
| `$.Meadow.resources.Food.decay` | number | `0.024` |
| `$.Meadow.resources.Food.east` | integer | `1` |
| `$.Meadow.resources.Food.west` | integer | `1` |
| `$.Meadow.resources.Food.north` | integer | `1` |
| `$.Meadow.resources.Food.south` | integer | `1` |
| `$.Meadow.resources.Food.minimum` | number | `0.1` |
| `$.Meadow.resources.Water` | object | — |
| `$.Meadow.resources.Water.initial` | integer | `14` |
| `$.Meadow.resources.Water.capacity` | integer | `100` |
| `$.Meadow.resources.Water.p` | integer | `1` |
| `$.Meadow.resources.Water.generation` | number | `0.24` |
| `$.Meadow.resources.Water.flat` | integer | `0` |
| `$.Meadow.resources.Water.decay` | number | `0.012` |
| `$.Meadow.resources.Water.east` | integer | `1` |
| `$.Meadow.resources.Water.west` | integer | `1` |
| `$.Meadow.resources.Water.north` | integer | `1` |
| `$.Meadow.resources.Water.south` | integer | `1` |
| `$.Meadow.resources.Water.minimum` | integer | `0` |
| `$.Meadow.resources.Wood` | object | — |
| `$.Meadow.resources.Wood.initial` | integer | `7` |
| `$.Meadow.resources.Wood.capacity` | integer | `100` |
| `$.Meadow.resources.Wood.p` | integer | `1` |
| `$.Meadow.resources.Wood.generation` | number | `0.12` |
| `$.Meadow.resources.Wood.flat` | integer | `0` |
| `$.Meadow.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Meadow.resources.Wood.east` | integer | `1` |
| `$.Meadow.resources.Wood.west` | integer | `1` |
| `$.Meadow.resources.Wood.north` | integer | `1` |
| `$.Meadow.resources.Wood.south` | integer | `1` |
| `$.Meadow.resources.Wood.minimum` | integer | `0` |
| `$.Meadow.resources.Goods` | object | — |
| `$.Meadow.resources.Goods.initial` | integer | `0` |
| `$.Meadow.resources.Goods.capacity` | integer | `100` |
| `$.Meadow.resources.Goods.p` | integer | `1` |
| `$.Meadow.resources.Goods.generation` | integer | `0` |
| `$.Meadow.resources.Goods.flat` | integer | `0` |
| `$.Meadow.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Meadow.resources.Goods.east` | integer | `1` |
| `$.Meadow.resources.Goods.west` | integer | `1` |
| `$.Meadow.resources.Goods.north` | integer | `1` |
| `$.Meadow.resources.Goods.south` | integer | `1` |
| `$.Meadow.resources.Goods.minimum` | integer | `0` |
| `$.Meadow.influencePermeability` | number | `0.8` |
| `$.Meadow.neutralInfluence` | number | `0.07` |
| `$.Field` | object | — |
| `$.Field.name` | string | `"Поле господарства"` |
| `$.Field.color` | string | `"#bd8749"` |
| `$.Field.passable` | boolean | `true` |
| `$.Field.moveCost` | integer | `1` |
| `$.Field.visionObstruction` | integer | `0` |
| `$.Field.resources` | object | — |
| `$.Field.resources.Food` | object | — |
| `$.Field.resources.Food.initial` | integer | `0` |
| `$.Field.resources.Food.capacity` | integer | `100` |
| `$.Field.resources.Food.p` | integer | `1` |
| `$.Field.resources.Food.generation` | integer | `0` |
| `$.Field.resources.Food.flat` | integer | `0` |
| `$.Field.resources.Food.decay` | number | `0.024` |
| `$.Field.resources.Food.east` | integer | `1` |
| `$.Field.resources.Food.west` | integer | `1` |
| `$.Field.resources.Food.north` | integer | `1` |
| `$.Field.resources.Food.south` | integer | `1` |
| `$.Field.resources.Food.minimum` | number | `0.1` |
| `$.Field.resources.Water` | object | — |
| `$.Field.resources.Water.initial` | integer | `14` |
| `$.Field.resources.Water.capacity` | integer | `100` |
| `$.Field.resources.Water.p` | integer | `1` |
| `$.Field.resources.Water.generation` | number | `0.24` |
| `$.Field.resources.Water.flat` | integer | `0` |
| `$.Field.resources.Water.decay` | number | `0.012` |
| `$.Field.resources.Water.east` | integer | `1` |
| `$.Field.resources.Water.west` | integer | `1` |
| `$.Field.resources.Water.north` | integer | `1` |
| `$.Field.resources.Water.south` | integer | `1` |
| `$.Field.resources.Water.minimum` | integer | `0` |
| `$.Field.resources.Wood` | object | — |
| `$.Field.resources.Wood.initial` | integer | `7` |
| `$.Field.resources.Wood.capacity` | integer | `100` |
| `$.Field.resources.Wood.p` | integer | `1` |
| `$.Field.resources.Wood.generation` | number | `0.12` |
| `$.Field.resources.Wood.flat` | integer | `0` |
| `$.Field.resources.Wood.decay` | number | `0.0012000000000000001` |
| `$.Field.resources.Wood.east` | integer | `1` |
| `$.Field.resources.Wood.west` | integer | `1` |
| `$.Field.resources.Wood.north` | integer | `1` |
| `$.Field.resources.Wood.south` | integer | `1` |
| `$.Field.resources.Wood.minimum` | integer | `0` |
| `$.Field.resources.Goods` | object | — |
| `$.Field.resources.Goods.initial` | integer | `0` |
| `$.Field.resources.Goods.capacity` | integer | `100` |
| `$.Field.resources.Goods.p` | integer | `1` |
| `$.Field.resources.Goods.generation` | integer | `0` |
| `$.Field.resources.Goods.flat` | integer | `0` |
| `$.Field.resources.Goods.decay` | number | `0.0006000000000000001` |
| `$.Field.resources.Goods.east` | integer | `1` |
| `$.Field.resources.Goods.west` | integer | `1` |
| `$.Field.resources.Goods.north` | integer | `1` |
| `$.Field.resources.Goods.south` | integer | `1` |
| `$.Field.resources.Goods.minimum` | integer | `0` |
| `$.Field.influencePermeability` | number | `0.95` |
| `$.Field.neutralInfluence` | number | `0.01` |

### `Engine/Models/Resources/Tests/Fixtures/LegacyTerrain.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | object | — |
| `$.schema_version` | integer | `1` |
| `$.new_type_defaults` | object | — |
| `$.new_type_defaults.color` | string | `"#759080"` |
| `$.new_type_defaults.properties` | object | — |
| `$.new_type_defaults.properties.capacity` | integer | `100` |
| `$.new_type_defaults.properties.p` | integer | `1` |
| `$.new_type_defaults.properties.generation` | integer | `0` |
| `$.new_type_defaults.properties.flat` | number | `0.0` |
| `$.new_type_defaults.properties.decay` | number | `0.002` |
| `$.new_type_defaults.properties.east` | number | `1.0` |
| `$.new_type_defaults.properties.west` | number | `1.0` |
| `$.new_type_defaults.properties.north` | number | `1.0` |
| `$.new_type_defaults.properties.south` | number | `1.0` |
| `$.terrain_types` | array | `len=8` |
| `$.terrain_types[]` | object | — |
| `$.terrain_types[].id` | string | `"field"`, `"road"`, `"forest"` |
| `$.terrain_types[].name` | string | `"Поле"`, `"Дорога"`, `"Ліс"` |
| `$.terrain_types[].color` | string | `"#647F65"`, `"#B09A72"`, `"#365C49"` |
| `$.terrain_types[].properties` | object | — |
| `$.terrain_types[].properties.capacity` | number | `100.0`, `70.0`, `150.0` |
| `$.terrain_types[].properties.p` | number | `1.0`, `5.0`, `0.4` |
| `$.terrain_types[].properties.generation` | integer | `0` |
| `$.terrain_types[].properties.flat` | number | `0.0` |
| `$.terrain_types[].properties.decay` | number | `0.002` |
| `$.terrain_types[].properties.east` | number | `1.0` |
| `$.terrain_types[].properties.west` | number | `1.0` |
| `$.terrain_types[].properties.north` | number | `1.0` |
| `$.terrain_types[].properties.south` | number | `1.0` |
| `$.terrain_types[].resources` | object | — |
| `$.terrain_types[].resources.Зерно` | object | — |
| `$.terrain_types[].resources.Зерно.generation` | number | `0.1`, `0.02`, `0.15` |
| `$.terrain_types[].resources.Деревина` | object | — |
| `$.terrain_types[].resources.Деревина.generation` | number | `0.01`, `0.5`, `0.05` |
| `$.terrain_types[].resources.Залізо` | object | — |
| `$.terrain_types[].resources.Вода` | object | — |
| `$.terrain_types[].resources.Вода.generation` | number | `0.02`, `0.01`, `0.03` |
| `$.terrain_types[].resources.Дошки` | object | — |
| `$.terrain_types[].resources.Вироби` | object | — |
| `$.terrain_types[].resources.Вода.p` | number | `1.5` |

### `Engine/Models/Resources/Tests/Fixtures/oracle_vectors.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | array | `len=120` |
| `$[]` | object | — |
| `$[].name` | string | `"Legacy-A-0"`, `"Legacy-A-1"`, `"Legacy-A-2"` |
| `$[].world` | object | — |
| `$[].world.width` | integer | `4` |
| `$[].world.height` | integer | `3` |
| `$[].world.cellMeters` | integer | `250` |
| `$[].world.startHour` | integer | `0` |
| `$[].world.stepHours` | integer/number | `1`, `3`, `0.25` |
| `$[].world.terrainIds` | array | `len=12`, `len=12` |
| `$[].world.terrainIds[]` | string | `"mountain"`, `"bridge"`, `"road"` |
| `$[].world.terrains` | array | `len=8`, `len=8` |
| `$[].world.terrains[]` | object | — |
| `$[].world.terrains[].id` | string | `"field"`, `"road"`, `"forest"` |
| `$[].world.terrains[].name` | string | `"Поле"`, `"Дорога"`, `"Ліс"` |
| `$[].world.terrains[].color` | string | `"#647F65"`, `"#B09A72"`, `"#365C49"` |
| `$[].world.resources` | array | `len=1`, `len=1` |
| `$[].world.resources[]` | object | — |
| `$[].world.resources[].id` | string | `"food"`, `"iron"`, `"water"` |
| `$[].world.resources[].name` | string | `"Їжа / зерно"`, `"Залізо"`, `"Вода"` |
| `$[].world.resources[].unit` | string | `"од."` |
| `$[].world.resources[].color` | string | `"#e5bb65"`, `"#B4BEC8"`, `"#6fbcd6"` |
| `$[].world.layers` | array | `len=1`, `len=1` |
| `$[].world.layers[]` | object | — |
| `$[].world.layers[].resourceId` | string | `"food"`, `"iron"`, `"water"` |
| `$[].world.layers[].physics` | object | — |
| `$[].world.layers[].physics.diffusion` | boolean | `true` |
| `$[].world.layers[].physics.generate` | boolean | `true` |
| `$[].world.layers[].physics.retention` | boolean | `false`, `true` |
| `$[].world.layers[].physics.absorption` | boolean | `true` |
| `$[].world.layers[].physics.spoilage` | boolean | `true` |
| `$[].world.layers[].physics.directional` | boolean | `true` |
| `$[].world.layers[].physics.diagonals` | boolean | `false`, `true` |
| `$[].world.layers[].physics.preventCornerCut` | boolean | `true` |
| `$[].world.layers[].physics.consumption` | boolean | `true` |
| `$[].world.layers[].physics.production` | boolean | `true` |
| `$[].world.layers[].physics.model` | string | `"A"`, `"B"`, `"C"` |
| `$[].world.layers[].physics.generationModel` | string | `"Constant"`, `"Saturating"` |
| `$[].world.layers[].physics.mobility` | number | `0.12`, `0.24`, `0.04` |
| `$[].world.layers[].physics.alpha` | number | `1.0`, `1.8`, `0.6` |
| `$[].world.layers[].physics.beta` | number | `0.9164515011199499`, `0.3049364356900628`, `0.7650506045194935` |
| `$[].world.layers[].physics.formula` | string | `"k * h * pow(ds, alpha)"` |
| `$[].world.layers[].physics.storage` | boolean | `true` |
| `$[].world.layers[].physics.transfers` | boolean | `true` |
| `$[].world.layers[].terrainProfiles` | object | — |
| `$[].world.layers[].terrainProfiles.field` | object | — |
| `$[].world.layers[].terrainProfiles.field.capacity` | number | `100.0` |
| `$[].world.layers[].terrainProfiles.field.permeability` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.field.generation` | number | `0.1`, `0.0`, `0.02` |
| `$[].world.layers[].terrainProfiles.field.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.field.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.field.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.field.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.field.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.field.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.field.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.field.initial` | integer/number | `0`, `0.0`, `14.0` |
| `$[].world.layers[].terrainProfiles.road` | object | — |
| `$[].world.layers[].terrainProfiles.road.capacity` | number | `70.0` |
| `$[].world.layers[].terrainProfiles.road.permeability` | number | `5.0`, `10.0` |
| `$[].world.layers[].terrainProfiles.road.generation` | number | `0.02`, `0.0`, `0.01` |
| `$[].world.layers[].terrainProfiles.road.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.road.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.road.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.road.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.road.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.road.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.road.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.road.initial` | integer/number | `0`, `0.0`, `14.0` |
| `$[].world.layers[].terrainProfiles.forest` | object | — |
| `$[].world.layers[].terrainProfiles.forest.capacity` | number | `100.0` |
| `$[].world.layers[].terrainProfiles.forest.permeability` | number | `0.4` |
| `$[].world.layers[].terrainProfiles.forest.generation` | number | `0.15`, `0.0`, `0.03` |
| `$[].world.layers[].terrainProfiles.forest.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.forest.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.forest.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.forest.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.forest.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.forest.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.forest.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.forest.initial` | integer/number | `0`, `0.0`, `22.0` |
| `$[].world.layers[].terrainProfiles.mountain` | object | — |
| `$[].world.layers[].terrainProfiles.mountain.capacity` | number | `150.0` |
| `$[].world.layers[].terrainProfiles.mountain.permeability` | number | `0.15` |
| `$[].world.layers[].terrainProfiles.mountain.generation` | number | `0.02`, `0.0`, `0.08` |
| `$[].world.layers[].terrainProfiles.mountain.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.mountain.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.mountain.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.mountain.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.mountain.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.mountain.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.mountain.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.mountain.initial` | integer/number | `0`, `0.0`, `14.0` |
| `$[].world.layers[].terrainProfiles.river` | object | — |
| `$[].world.layers[].terrainProfiles.river.capacity` | number | `100.0` |
| `$[].world.layers[].terrainProfiles.river.permeability` | number | `0.0`, `1.5` |
| `$[].world.layers[].terrainProfiles.river.generation` | number | `0.2`, `0.0`, `5.0` |
| `$[].world.layers[].terrainProfiles.river.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.river.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.river.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.river.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.river.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.river.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.river.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.river.initial` | integer/number | `0`, `0.0`, `100.0` |
| `$[].world.layers[].terrainProfiles.bridge` | object | — |
| `$[].world.layers[].terrainProfiles.bridge.capacity` | number | `70.0` |
| `$[].world.layers[].terrainProfiles.bridge.permeability` | number | `5.0`, `10.0` |
| `$[].world.layers[].terrainProfiles.bridge.generation` | number | `0.02`, `0.0`, `0.04` |
| `$[].world.layers[].terrainProfiles.bridge.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.bridge.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.bridge.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.bridge.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.bridge.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.bridge.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.bridge.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.bridge.initial` | integer/number | `0`, `0.0`, `14.0` |
| `$[].world.layers[].terrainProfiles.swamp` | object | — |
| `$[].world.layers[].terrainProfiles.swamp.capacity` | number | `110.0` |
| `$[].world.layers[].terrainProfiles.swamp.permeability` | number | `0.05` |
| `$[].world.layers[].terrainProfiles.swamp.generation` | number | `0.08`, `0.0`, `0.5` |
| `$[].world.layers[].terrainProfiles.swamp.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.swamp.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.swamp.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.swamp.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.swamp.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.swamp.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.swamp.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.swamp.initial` | integer/number | `0`, `0.0`, `60.0` |
| `$[].world.layers[].terrainProfiles.settlement` | object | — |
| `$[].world.layers[].terrainProfiles.settlement.capacity` | number | `400.0` |
| `$[].world.layers[].terrainProfiles.settlement.permeability` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.settlement.generation` | number | `0.02`, `0.0`, `0.01` |
| `$[].world.layers[].terrainProfiles.settlement.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.settlement.decay` | number | `0.002`, `0.0001`, `0.004` |
| `$[].world.layers[].terrainProfiles.settlement.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.settlement.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.settlement.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.settlement.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.settlement.minimum` | integer/number | `0`, `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.settlement.initial` | integer/number | `0`, `30.0`, `100.0` |
| `$[].world.initialStocks` | object | — |
| `$[].world.initialStocks.food` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.food[]` | number | `139.3171757450049`, `96.18351758095159`, `64.95483753221806` |
| `$[].expected` | object | — |
| `$[].expected.food` | array | `len=12`, `len=12` |
| `$[].expected.food[]` | number | `139.2706420046746`, `92.02920078352368`, `74.32546008162848` |
| `$[].world.initialStocks.iron` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.iron[]` | number | `75.56499415675194`, `52.594423960565685`, `46.23448820089908` |
| `$[].expected.iron` | array | `len=12`, `len=12` |
| `$[].expected.iron[]` | number | `46.05018295940056`, `56.74203149412267`, `56.68413113468457` |
| `$[].world.initialStocks.water` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.water[]` | number | `124.48856603982664`, `89.48144995866501`, `30.28402904350343` |
| `$[].expected.water` | array | `len=12`, `len=12` |
| `$[].expected.water[]` | number | `121.74214382359013`, `68.99397568943971`, `65.6524179526273` |
| `$[].world.initialStocks.wood` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.wood[]` | number | `163.6071540446232`, `123.26441936625545`, `89.55841146672432` |
| `$[].expected.wood` | array | `len=12`, `len=12` |
| `$[].expected.wood[]` | number | `164.93980172974594`, `121.02438784289181`, `91.98802144070692` |
| `$[].world.initialStocks.boards` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.boards[]` | number | `117.97115771833694`, `271.8259807316941`, `149.29142241575613` |
| `$[].expected.boards` | array | `len=12`, `len=12` |
| `$[].expected.boards[]` | number | `99.67741662032965`, `252.44217911150588`, `138.05429267968825` |
| `$[].world.initialStocks.goods` | array | `len=12`, `len=12` |
| `$[].world.initialStocks.goods[]` | number | `28.210294828712346`, `0.5562131035854567`, `37.103405137962035` |
| `$[].expected.goods` | array | `len=12`, `len=12` |
| `$[].expected.goods[]` | number | `16.130257692676793`, `13.753409543883045`, `35.870905204717815` |
| `$[].world.layers[].terrainProfiles.pasture` | object | — |
| `$[].world.layers[].terrainProfiles.pasture.initial` | number | `0.0`, `14.0`, `7.0` |
| `$[].world.layers[].terrainProfiles.pasture.capacity` | number | `100.0` |
| `$[].world.layers[].terrainProfiles.pasture.permeability` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.pasture.generation` | number | `0.0`, `0.04`, `0.02` |
| `$[].world.layers[].terrainProfiles.pasture.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.pasture.decay` | number | `0.0001`, `0.002`, `0.004` |
| `$[].world.layers[].terrainProfiles.pasture.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.pasture.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.pasture.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.pasture.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.pasture.minimum` | number | `0.0`, `0.1` |
| `$[].world.layers[].terrainProfiles.meadow` | object | — |
| `$[].world.layers[].terrainProfiles.meadow.initial` | number | `0.0`, `14.0`, `7.0` |
| `$[].world.layers[].terrainProfiles.meadow.capacity` | number | `100.0` |
| `$[].world.layers[].terrainProfiles.meadow.permeability` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.meadow.generation` | number | `0.0`, `0.04`, `0.041666666666666664` |
| `$[].world.layers[].terrainProfiles.meadow.flat` | number | `0.0` |
| `$[].world.layers[].terrainProfiles.meadow.decay` | number | `0.0001`, `0.002`, `0.004` |
| `$[].world.layers[].terrainProfiles.meadow.east` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.meadow.west` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.meadow.north` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.meadow.south` | number | `1.0` |
| `$[].world.layers[].terrainProfiles.meadow.minimum` | number | `0.0`, `0.1` |

### `Engine/Models/WorldObjects/Data/Standard.json`
| JSON path | Фактичні JSON типи | Приклади / розміри |
| --- | --- | --- |
| `$` | array | `len=3` |
| `$[]` | object | — |
| `$[].id` | string | `"city"`, `"village"`, `"estate"` |
| `$[].developsLand` | boolean | `false`, `true` |
| `$[].generatesInfluence` | boolean | `false`, `true` |
| `$[].receivesRent` | boolean | `false`, `true` |
| `$[].preferredExports` | array | `len=1`, `len=2` |
| `$[].preferredExports[]` | string | `"goods"`, `"food"`, `"wood"` |
| `$[].purchases` | array | `len=2`, `len=2` |
| `$[].purchases[]` | string | `"food"`, `"wood"`, `"goods"` |
| `$[].consumptionPerPersonDay` | object | — |
| `$[].consumptionPerPersonDay.goods` | number | `0.025` |
| `$[].fixedDemandPerDay` | object | — |
| `$[].demandPerDependentFamilyDay` | object | — |
| `$[].production` | array | `len=1`, `len=0` |
| `$[].production[]` | object | — |
| `$[].production[].id` | string | `"craft"` |
| `$[].production[].inputsPerPersonDay` | object | — |
| `$[].production[].inputsPerPersonDay.wood` | number | `0.12` |
| `$[].production[].outputsPerPersonDay` | object | — |
| `$[].production[].outputsPerPersonDay.goods` | number | `0.24` |
| `$[].production[].scaleByNutrition` | boolean | `true` |
| `$[].fixedDemandPerDay.goods` | integer | `2` |
| `$[].demandPerDependentFamilyDay.goods` | number | `0.12` |

## 8. Покажчик C#-декларацій і внутрішніх змінних

Для кожного C#-файлу наведені фактичні декларації типів, методів, властивостей і полів із номером рядка джерела. Позиційні record-параметри є полями контракту; їх типи та default вказані без перефразування. Внутрішні поля описані в розділі 9. Локальні змінні та аргументи належать конкретному методу: покажчик наводить їх декларації там, де вони явно розпізнаються лексично; повна семантика вкладених lambda, deconstruction, pattern/out та інференсу `var` вимагає компілятора. Це не Roslyn-рефлексія і не гарантія повного індексу кожної тимчасової змінної. Не використовувати покажчик як заміну вихідному коду.

### `Apps/Headless/Program.cs`
Точка входу / перевірки: див. реєстр файлів.

Namespace: `(top-level / global)`; SHA-256: `33ef869926f2a4b7c736d8e8183d311d318a1a65c266752ef45e40b51ca2f3a3`

Top-level програма або декларації без модифікаторів; локальні оголошення нижче.

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 12 | `int` | `i` | `int i=Array.IndexOf(args,key)` |
| 13 | `string?` | `explicitRoot` | `string? explicitRoot=Arg("--root")` |
| 13 | `var` | `start` | `var start in new[]` |
| 13 | `var` | `d` | `var d=new DirectoryInfo(start)` |
| 16 | `string` | `root` | `string root=FindRoot(),data=Path.Combine(root,"Engine","Models","Resources","Data"),outDir=Path.GetFullPath(Arg` |
| 17 | `double` | `duration` | `double duration=double.Parse(Arg("--hours")??"720",CultureInfo.InvariantCulture),sample=double.Parse(Arg("--sample-` |
| 18 | `string?` | `resume` | `string? resume=Arg("--resume")` |
| 18 | `var` | `g` | `var g=Files.Read<GenerationSettings>(Arg("--config")??Path.Combine(root,"Content","Campaigns","EconomyTes` |
| 18 | `var` | `e` | `var e=Files.Read<EconomySettings>(Path.Combine(root,"Engine","Models","Economy","Data",Files.SafeName(Pat` |
| 20 | `var` | `totals` | `var totals=new StreamWriter(Path.Combine(outDir,"history.csv"))` |
| 20 | `var` | `siteHistory` | `var siteHistory=new StreamWriter(Path.Combine(outDir,"sites.csv"))` |
| 20 | `var` | `eventLog` | `var eventLog=new StreamWriter(Path.Combine(outDir,"events.jsonl"))` |
| 22 | `long` | `cursor` | `long cursor=0` |
| 22 | `var` | `history` | `var history=new List<object>()` |
| 23 | `var` | `e` | `var e in world.Economy.Events(cursor))` |
| 24 | `double` | `hour` | `double hour=world.Simulator.Hour` |
| 24 | `var` | `sites` | `var sites=world.Objects.Sites()` |
| 24 | `var` | `fields` | `var fields=world.Objects.Fields()` |
| 24 | `var` | `trips` | `var trips=world.Economy.Caravans()` |
| 24 | `var` | `food` | `var food=world.Resources.GetSummary("food")` |
| 24 | `var` | `wood` | `var wood=world.Resources.GetSummary("wood")` |
| 24 | `var` | `goods` | `var goods=world.Resources.GetSummary("goods")` |
| 24 | `var` | `demos` | `var demos=world.Objects.Demographics()` |
| 24 | `long` | `pop` | `long pop=sites.Sum(s=>(long)s.Population)` |
| 25 | `var` | `s` | `var s in sites)` |
| 25 | `var` | `m` | `var m=world.Economy.GetMarket(s.Id,"food")!` |
| 25 | `var` | `g` | `var g=world.Economy.GetMarket(s.Id,"goods")!` |
| 27 | `double` | `end` | `double end=world.Simulator.Hour+duration` |
| 29 | `var` | `rs` | `var rs=world.Resources` |
| 29 | `var` | `currentSites` | `var currentSites=world.Objects.Sites()` |
| 29 | `var` | `caravanState` | `var caravanState=world.Economy.Caravans().Select(c=>new` |
| 30 | `var` | `info` | `var info=new` |

</details>

### `Engine/Contracts/WorldModule.cs`
спільний контракт та серіалізація

Namespace: `World.Contracts`; SHA-256: `1502b9e8136258530300249b96eacffc183a6ba19c1bc70f927bbd374ddfa080`

```csharp
// L3
public interface IWorldModule
// L5
string Id {get;}
// L6
int Version {get;}
// L7
IReadOnlyList<string> Dependencies {get;}
// L8
double? NextHour {get;}
// L9
void Tick(double hour);
// L10
JsonElement Capture();
// L11
void Restore(JsonElement state);
// L13
public record ModuleSave(string Id,int Version,JsonElement State);
// L14
public record WorldSave(int Schema,double Hour,ModuleSave[] Modules);
// L15
public static class StateJson
// L17
public static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=false,Converters={new System.Text.Json.Serialization.JsonStringEnumConverter()}};
// L18
public static JsonElement Pack<T>(T value)
// L19
public static T Unpack<T>(JsonElement value)
// L20
public static T Copy<T>(T value)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 19 | `var` | `result` | `var result=value.Deserialize<T>(Options)` |

</details>

### `Engine/Interactions/EconomicInteractions.cs`
цикл міжмодульних економічних операцій

Namespace: `World.Interactions`; SHA-256: `e84cc75eb16b5a121c5f5e7b55e299e1aa5d7aad96934587c6409407f1461a7c`

```csharp
// L9
public sealed partial class EconomicInteractions:IWorldModule
// L11
private readonly Func<IResourceModel> resource;
// L12
private readonly IObjectModel objects;
// L12
private readonly IEconomyModel economy;
// L12
private readonly IKnowledgeModel knowledge;
// L12
private readonly int seed;
// L12
private readonly IRoutingModel routing;
// L13
private IResourceModel R
// L13
private EconomySettings S= new();
// L13
private double next=1;
// L14
public EconomicInteractions(Func<IResourceModel> resource,IObjectModel objects,IEconomyModel economy,IKnowledgeModel knowledge,IRoutingModel routing,int seed)
// L15
public string Id
// L15
public int Version
// L15
public IReadOnlyList<string> Dependencies
// L15
public double? NextHour
// L16
private string Food
// L17
private static string SeedStore(int cell)
// L18
private static string InfluenceId(string owner)
// L19
public void Initialize()
// L20
public void Tick(double hour)
// L30
public JsonElement Capture()
// L30
public void Restore(JsonElement value)
// L31
private double Dist(int a,int b)
// L32
private LandPolicy Land
// L33
private int DesiredFields(Site v)
// L34
private int FamilyPeople(Site v,int index)
// L35
private void Log(double h,string kind,string subject,string detail,double q=0,decimal money=0)
// L36
private void FinishDevelopment(double hour)
// L38
private void ReconcileLand(double hour)
// L47
private (Site Estate,double Weight)[] RentRecipients(int cell,Site[] estates)
// L48
private void Sow(int cell,string village,double hour)
// L53
private void Harvest(double hour)
// L56
private double ConsumeFood(Site site,int cell,double need)
// L57
private void ConsumeAndProduce(double hour)
// L66
private double Demand(Site site,string resource,Site[] sites)
// L67
private void ReviewPopulation(double hour)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 13 | `IResourceModel` | `R` | `IResourceModel R=>resource()` |
| 13 | `double` | `next` | `double next=1` |
| 15 | `string` | `Id` | `string Id=>"world.economic-interactions"` |
| 15 | `int` | `Version` | `int Version=>1` |
| 16 | `string` | `Food` | `string Food=>S.FoodResource` |
| 35 | `double` | `q` | `double q=0,decimal money=0)=>economy.Record(h,kind,subject,detail,q,money)` |
| 35 | `decimal` | `money` | `decimal money=0)=>economy.Record(h,kind,subject,detail,q,money)` |
| 36 | `var` | `map` | `var map=R.GetTerrainIds()` |
| 36 | `var` | `d` | `var d in objects.Pending().Where(x=>x.DueHour<=hour).OrderBy(d=>d.DueHour).ThenBy(d=>d.Cell))` |
| 38 | `var` | `villages` | `var villages=objects.Sites().Where(s=>objects.Definition(s.Id).DevelopsLand).ToArray()` |
| 39 | `var` | `v` | `var v in villages)` |
| 39 | `var` | `fields` | `var fields=objects.Fields().Where(f=>f.VillageId==v.Id).OrderByDescending(f=>Dist(f.Cell,v.Cell)).ThenByDescen` |
| 39 | `var` | `pending` | `var pending=objects.Pending().Where(f=>f.VillageId==v.Id).OrderByDescending(f=>Dist(f.Cell,v.Cell)).ThenByDesce` |
| 39 | `int` | `excess` | `int excess=fields.Count+pending.Count-DesiredFields(v)` |
| 40 | `var` | `p` | `var p in pending.Take(Math.Max(0,excess)))` |
| 41 | `var` | `f` | `var f in fields.Take(Math.Max(0,excess)))` |
| 41 | `var` | `store` | `var store=SeedStore(f.Cell)` |
| 41 | `double` | `stock` | `double stock=R.GetStored(store,S.SeedResource)` |
| 43 | `var` | `occupied` | `var occupied=objects.Fields().Select(f=>f.Cell).Concat(objects.Pending().Select(f=>f.Cell)).Concat(objects.Sites` |
| 43 | `var` | `map` | `var map=R.GetTerrainIds()` |
| 43 | `var` | `needed` | `var needed=villages.ToDictionary(v=>v.Id,v=>Math.Max(0,DesiredFields(v)-objects.Fields().Count(f=>f.VillageId=` |
| 44 | `var` | `candidates` | `var candidates=objects.LandCandidates(R.Width,R.Height,map,Land,villages.Where(v=>needed[v.Id]>0).ToArray())` |
| 45 | `var` | `c` | `var c in candidates)` |
| 45 | `double` | `reserve` | `double reserve=objects.Get(c.VillageId).Population*S.FoodPerPersonDay*S.DevelopmentReserveDays` |
| 45 | `double` | `due` | `double due=hour+objects.DevelopmentDuration(c.Distance,Land)` |
| 45 | `var` | `task` | `var task=new Development(c.Cell,c.VillageId,hour,due,S.DevelopmentFoodCost)` |
| 47 | `var` | `owners` | `var owners=estates.Where(e=>e.OwnerId!=null).GroupBy(e=>e.OwnerId!,StringComparer.Ordinal).Select(g=>(Estate:g` |
| 48 | `string` | `store` | `string store=SeedStore(cell),r=S.SeedResource` |
| 48 | `double` | `required` | `double required=S.HarvestPerField*S.SeedFraction` |
| 50 | `double` | `shortage` | `double shortage=Math.Max(0,required-R.GetStored(store,r))` |
| 50 | `double` | `reserve` | `double reserve=objects.Get(village).Population*S.FoodPerPersonDay*S.DevelopmentReserveDays` |
| 52 | `double` | `actual` | `double actual=Math.Min(required,R.GetStored(store,r))` |
| 53 | `var` | `estates` | `var estates=objects.Sites().Where(s=>objects.Definition(s.Id).ReceivesRent).ToArray()` |
| 53 | `var` | `f` | `var f in objects.Fields().Where(f=>f.NextHarvestHour<=hour))` |
| 53 | `string` | `seed` | `string seed=SeedStore(f.Cell)` |
| 53 | `var` | `plan` | `var plan=economy.CalculateHarvest(f.SownSeed)` |
| 53 | `double` | `gross` | `double gross=plan.Gross` |
| 53 | `double` | `rent` | `double rent=0` |
| 54 | `var` | `owner` | `var owner in RentRecipients(f.Cell,estates))` |
| 54 | `double` | `wanted` | `double wanted=plan.Rent*owner.Weight` |
| 54 | `double` | `q` | `double q=S.RentResource==S.HarvestResource?R.Collect(f.Cell,owner.Estate.Id,S.RentResource,wanted,"Resource` |
| 56 | `double` | `fed` | `double fed=R.TakeField(cell,Food,need,"Population consumption: "+site.Id)` |
| 57 | `var` | `sites` | `var sites=objects.Sites()` |
| 57 | `var` | `fields` | `var fields=objects.Fields().GroupBy(f=>f.VillageId).ToDictionary(g=>g.Key,g=>g.OrderBy(f=>f.Cell).ToArray())` |
| 58 | `var` | `v` | `var v in sites)` |
| 58 | `double` | `need` | `double need=v.Population*S.FoodPerPersonDay/24,received=0` |
| 58 | `var` | `ff` | `var ff=fields.GetValueOrDefault(v.Id,[])` |
| 58 | `int` | `assigned` | `int assigned=0` |
| 58 | `int` | `i` | `int i=0` |
| 58 | `int` | `n` | `int n=FamilyPeople(v,i)` |
| 58 | `double` | `fneed` | `double fneed=n*S.FoodPerPersonDay/24` |
| 58 | `double` | `reserve` | `double reserve=n*S.FoodPerPersonDay*S.HouseholdReserveDays` |
| 61 | `var` | `r` | `var r in S.TradeResources)R.Collect(v.Cell,v.Id,r,R.Stock(v.Cell,r),"Local accumulation")` |
| 62 | `var` | `definition` | `var definition=objects.Definition(v.Id)` |
| 63 | `var` | `r` | `var r in definition.ConsumptionPerPersonDay.Keys.Concat(definition.FixedDemandPerDay.Keys).Concat(definiti` |
| 64 | `var` | `recipe` | `var recipe in definition.Production)` |
| 64 | `var` | `plan` | `var plan=economy.PlanProduction(v.Population,recipe.ScaleByNutrition&&need>0?received/need:1,recipe.InputsPe` |
| 64 | `var` | `input` | `var input in plan.Inputs.Where(x=>x.Amount>0))R.WithdrawStored(v.Id,input.ResourceId,input.Amount,"Production` |
| 64 | `var` | `output` | `var output in plan.Outputs.Where(x=>x.Amount>0))R.DepositStored(v.Id,output.ResourceId,output.Amount,"Productio` |
| 66 | `var` | `d` | `var d=objects.Definition(site.Id)` |
| 66 | `double` | `demand` | `double demand=site.Population*d.ConsumptionPerPersonDay.GetValueOrDefault(resource)+d.FixedDemandPerDay.GetValueO` |
| 66 | `double` | `perFamily` | `double perFamily=d.DemandPerDependentFamilyDay.GetValueOrDefault(resource)` |
| 66 | `var` | `estates` | `var estates=sites.Where(s=>objects.Definition(s.Id).ReceivesRent).ToArray()` |
| 66 | `double` | `share` | `double share=0` |
| 66 | `var` | `f` | `var f in objects.Fields())share+=RentRecipients(f.Cell,estates).Where(r=>r.Estate.Id==site.Id).Sum(r=>r.We` |
| 67 | `var` | `policy` | `var policy=new DemographicPolicy(S.HungerGraceDays,S.HungerDeathPerDay,S.GrowthAfterFedDays,S.GrowthPerYear)` |
| 67 | `var` | `site` | `var site in objects.Sites())` |
| 67 | `var` | `c` | `var c=objects.ReviewPopulation(site.Id,policy)` |

</details>

### `Engine/Interactions/ResourceAccess.cs`
допоміжні обмежені запасом/місткістю операції через API

Namespace: `World.Interactions`; SHA-256: `4052e1b122468a910ce4143c87a6161800df84adbe12c32fdd0289670f5c2ed3`

```csharp
// L3
internal static class ResourceAccess
// L5
public static double Stock(this IResourceModel r,int cell,string resource)
// L6
public static double Room(this IResourceModel r,string store,string resource)
// L7
public static double TakeField(this IResourceModel r,int cell,string resource,double desired,string reason)
// L8
public static double TakeStore(this IResourceModel r,string store,string resource,double desired,string reason)
// L9
public static double Collect(this IResourceModel r,int cell,string store,string resource,double desired,string reason)
// L10
public static double Move(this IResourceModel r,string from,string to,string resource,double desired,string reason)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `double` | `q` | `double q=Math.Min(Math.Max(0,desired),r.Stock(cell,resource))` |
| 8 | `double` | `q` | `double q=Math.Min(Math.Max(0,desired),r.GetStored(store,resource))` |
| 9 | `double` | `q` | `double q=Math.Min(Math.Max(0,desired),Math.Min(r.Stock(cell,resource),r.Room(store,resource)))` |
| 10 | `double` | `q` | `double q=Math.Min(Math.Max(0,desired),Math.Min(r.GetStored(from,resource),r.Room(to,resource)))` |

</details>

### `Engine/Interactions/Trade.cs`
координація котирувань, повідомлень, відправлення, руху й угод

Namespace: `World.Interactions`; SHA-256: `5f7878fdd310d49f0d428eed8b11183b8f756545fa9f65d372dabd92128a85be`

```csharp
// L6
public sealed partial class EconomicInteractions
// L8
private record Candidate(string Destination,RoutePlan Route,TradeLine[] Lines,decimal Cash,decimal Fee,double Score);
// L9
private record Claim(Caravan Caravan,TradeLine Line,double Quantity,double Price);
// L10
private static decimal Coin(double x)
// L11
private double DailyDemand(Site site,string r,Site[] sites)
// L12
private void ReviewMarkets(double hour)
// L13
private MarketQuote Quote(Site site,string r)
// L14
private MarketReport Report(Site site,double hour)
// L15
private void SendReports(double hour)
// L16
private double ExpectedInbound(string site,string r)
// L17
private Candidate? Plan(Site home,MarketReport remote)
// L18
private void Dispatch(double hour)
// L22
private string Target(Caravan c)
// L23
private void StartLeg(Caravan c,double hour)
// L25
private double Roll(Caravan c)
// L26
private void ApplyRisk(Caravan c,RouteEdge e,double hour)
// L27
private void AdvanceCaravans(double hour)
// L32
private void Reject(double hour,Caravan c,TradeLine l,string reason)
// L33
private void RecordTrade(double hour,Claim claim,Site site,double q,decimal price)
// L34
private void ExecuteBatch(Site site,Caravan[] visitors,double hour)
// L43
private void FinishTrip(Caravan c,double hour)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 11 | `var` | `d` | `var d=objects.Definition(site.Id)` |
| 12 | `var` | `sites` | `var sites=objects.Sites()` |
| 12 | `var` | `site` | `var site in sites)foreach(var r in S.TradeResources)` |
| 12 | `var` | `r` | `var r in S.TradeResources)` |
| 12 | `double` | `daily` | `double daily=DailyDemand(site,r,sites)` |
| 12 | `var` | `d` | `var d=objects.Definition(site.Id)` |
| 12 | `double` | `reserve` | `double reserve=d.Production.Any(p=>p.OutputsPerPersonDay.ContainsKey(r))?0:daily*S.ReserveMarketDays` |
| 13 | `var` | `d` | `var d=objects.Definition(site.Id)` |
| 15 | `var` | `sites` | `var sites=objects.Sites()` |
| 15 | `var` | `reports` | `var reports=sites.ToDictionary(s=>s.Id,s=>Report(s,hour))` |
| 15 | `var` | `from` | `var from in sites)foreach(var to in sites.Where(t=>t.Id!=from.Id))` |
| 15 | `var` | `to` | `var to in sites.Where(t=>t.Id!=from.Id))` |
| 15 | `var` | `path` | `var path=routing.FindRoute(from.Id,to.Id,S.RouteRiskWeightHours)` |
| 15 | `double` | `delay` | `double delay=Math.Max(1,path.DistanceCells*S.InfoHoursPerCell)` |
| 17 | `var` | `path` | `var path=routing.FindRoute(home.Id,remote.SiteId,S.RouteRiskWeightHours)` |
| 17 | `var` | `plan` | `var plan=economy.PlanTrade(new(remote.SiteId,path.Hours,path.Fee,path.Risk,economy.Money(home.Id),S.TradeRes` |
| 18 | `var` | `home` | `var home in objects.Sites().Where(s=>s.Population>0&&s.CaravanSlots>0))` |
| 18 | `var` | `candidates` | `var candidates=knowledge.Known(home.Id).Select(k=>Plan(home,k.Report)).OfType<Candidate>().OrderByDescending(c=>c.` |
| 18 | `var` | `c` | `var c=candidates[0]` |
| 18 | `string` | `id` | `string id=economy.AllocateCaravanId()` |
| 19 | `string` | `payee` | `string payee=objects.Sites().Where(s=>s.Kind==SiteKind.Village&&s.Population>0&&s.Id!=home.Id).OrderBy(s=>Dist(s` |
| 20 | `var` | `line` | `var line in c.Lines.Where(l=>l.Sell))R.Move(home.Id,id,line.ResourceId,line.Quantity,"Load sale cargo")` |
| 21 | `var` | `trip` | `var trip=new Caravan(id,home.Id,[home.Id,c.Destination,home.Id],TripPhase.Outbound,home.Id,null,null,hour,ho` |
| 23 | `var` | `plan` | `var plan=routing.FindRoute(c.Node,Target(c),S.RouteRiskWeightHours)` |
| 24 | `var` | `edge` | `var edge=routing.GetRoute(plan.Edges[0])` |
| 24 | `string` | `destination` | `string destination=edge.A==c.Node?edge.B:edge.A` |
| 25 | `uint` | `x` | `uint x=(uint)seed^((uint)c.LegIndex*0x9e3779b9u)` |
| 26 | `double` | `lost` | `double lost=0` |
| 26 | `var` | `r` | `var r in S.TradeResources)` |
| 26 | `double` | `q` | `double q=R.GetStored(c.Id,r)*S.CargoLossFraction` |
| 27 | `var` | `visits` | `var visits=new List<Caravan>()` |
| 27 | `var` | `due` | `var due=economy.Caravans().Where(c=>c.DueHour<=hour).OrderBy(c=>c.DueHour).ThenBy(c=>c.Id,StringComparer.Or` |
| 27 | `var` | `item` | `var item in due)` |
| 27 | `var` | `c` | `var c=item` |
| 27 | `var` | `edge` | `var edge=routing.GetRoute(c.ActiveEdge)` |
| 31 | `var` | `group` | `var group in visits.GroupBy(c=>(c.Node,c.DueHour)).OrderBy(g=>g.Key.DueHour).ThenBy(g=>g.Key.Node,StringCompar` |
| 31 | `var` | `site` | `var site=objects.Get(group.Key.Node)` |
| 31 | `var` | `list` | `var list=group.ToArray()` |
| 31 | `var` | `observed` | `var observed=Report(site,hour)` |
| 31 | `var` | `c` | `var c in list)StartLeg(c with` |
| 33 | `var` | `l` | `var l=claim.Line` |
| 33 | `var` | `c` | `var c=claim.Caravan` |
| 33 | `var` | `m` | `var m=economy.GetMarket(site.Id,l.ResourceId)!` |
| 34 | `var` | `sales` | `var sales=new List<Claim>()` |
| 34 | `var` | `buys` | `var buys=new List<Claim>()` |
| 34 | `var` | `quotes` | `var quotes=S.TradeResources.ToDictionary(r=>r,r=>Quote(site,r))` |
| 35 | `var` | `c` | `var c in visitors)foreach(var l in c.Lines.Where(l=>l.Sell))` |
| 35 | `var` | `l` | `var l in c.Lines.Where(l=>l.Sell))` |
| 35 | `var` | `q` | `var q=quotes[l.ResourceId]` |
| 35 | `double` | `amount` | `double amount=Math.Min(l.Quantity,R.GetStored(c.Id,l.ResourceId))` |
| 37 | `var` | `adjusted` | `var adjusted=new List<Claim>()` |
| 37 | `var` | `g` | `var g in sales.GroupBy(c=>c.Line.ResourceId))` |
| 37 | `double` | `cap` | `double cap=quotes[g.Key].Want,total=g.Sum(c=>c.Quantity),fraction=Math.Min(1,cap/total)` |
| 37 | `double` | `cost` | `double cost=adjusted.Sum(c=>c.Quantity*c.Price)` |
| 37 | `double` | `funding` | `double funding=cost<=0?0:Math.Min(1,(double)economy.Money(site.Id)/cost)` |
| 38 | `var` | `c` | `var c in adjusted)` |
| 38 | `string` | `r` | `string r=c.Line.ResourceId` |
| 38 | `double` | `q` | `double q=Math.Min(c.Quantity*funding,Math.Min(R.GetStored(c.Caravan.Id,r),R.Room(site.Id,r)))` |
| 38 | `decimal` | `pay` | `decimal pay=Math.Min(economy.Money(site.Id),Coin(q*c.Price))` |
| 39 | `var` | `c` | `var c in visitors)` |
| 39 | `var` | `requests` | `var requests=new List<Claim>()` |
| 39 | `var` | `l` | `var l in c.Lines.Where(l=>!l.Sell))` |
| 39 | `var` | `q` | `var q=quotes[l.ResourceId]` |
| 40 | `double` | `room` | `double room=Math.Max(0,S.CaravanCapacity-S.TradeResources.Sum(r=>R.GetStored(c.Id,r))),amount=requests.Sum(x=>x` |
| 40 | `double` | `f` | `double f=amount<=0\|\|price<=0?0:Math.Min(1,Math.Min(room/amount,(double)economy.Money(c.Id)/price))` |
| 40 | `var` | `x` | `var x in requests)Reject(hour,c,x.Line,"No free cargo space or money")` |
| 41 | `var` | `g` | `var g in buys.GroupBy(c=>c.Line.ResourceId))` |
| 41 | `double` | `total` | `double total=g.Sum(c=>c.Quantity)` |
| 41 | `double` | `cap` | `double cap=quotes[g.Key].Offer,f=Math.Min(1,cap/total)` |
| 41 | `var` | `c` | `var c in g)` |
| 41 | `string` | `r` | `string r=g.Key` |
| 41 | `double` | `q` | `double q=Math.Min(c.Quantity*f,Math.Min(R.GetStored(site.Id,r),R.Room(c.Caravan.Id,r)))` |
| 41 | `decimal` | `pay` | `decimal pay=Math.Min(economy.Money(c.Caravan.Id),Coin(q*c.Price))` |
| 43 | `var` | `home` | `var home=objects.Get(c.HomeId)` |
| 43 | `var` | `r` | `var r in S.TradeResources)` |
| 43 | `double` | `excess` | `double excess=R.GetStored(c.Id,r)` |
| 43 | `decimal` | `money` | `decimal money=economy.Money(c.Id)` |

</details>

### `Engine/Models/Economy/API/Economy.cs`
DTO, налаштування й інтерфейс Economy

Namespace: `Economy.API`; SHA-256: `0208141dad5058fd4716a64544d8c73a8ed58c871ddd708c46ae80ef5d71cfde`

```csharp
// L2
public sealed record EconomySettings
// L4
public string DevelopmentSourceTerrain {get;init;}="meadow";
// L5
public string DevelopmentTargetTerrain {get;init;}="field";
// L6
public string FoodResource {get;init;}="food";
// L7
public string HarvestResource {get;init;}="food";
// L8
public string SeedResource {get;init;}="food";
// L9
public string ObjectCatalog {get;init;}="Standard.json";
// L10
public double PriceBufferDays {get;init;}=.1;
// L11
public double ObservedSalesDemandWeight {get;init;}=.25;
// L12
public double MinimumDailyDemand {get;init;}=.001;
// L13
public Dictionary<string,double> ResourceBasePriceMultipliers {get;init;}=new(){{"goods",5}};
// L14
public int HouseholdPeople {get;init;}=4;
// L15
public int VillageRadiusCells {get;init;}=10;
// L16
public double DevelopmentFoodCost {get;init;}=1;
// L17
public double DevelopmentHoursPerCell {get;init;}=12;
// L18
public double DevelopmentReserveDays {get;init;}=0;
// L19
public double HarvestHours {get;init;}=168;
// L20
public double HarvestPerField {get;init;}=56;
// L21
public double RentFraction {get;init;}=.25;
// L22
public double SeedFraction {get;init;}=.25;
// L23
public double FoodPerPersonDay {get;init;}=1;
// L24
public double HouseholdReserveDays {get;init;}=7;
// L25
public double BasePrice {get;init;}=1;
// L26
public double PriceTargetDays {get;init;}=12;
// L27
public double ReserveMarketDays {get;init;}=2;
// L28
public double PriceAlpha {get;init;}=.65;
// L29
public double PriceSmoothing {get;init;}=.35;
// L30
public double MinPrice {get;init;}=.05;
// L31
public double MaxPrice {get;init;}=12;
// L32
public double AskMultiplier {get;init;}=1.08;
// L33
public double BidMultiplier {get;init;}=.92;
// L34
public int MarketReviewHours {get;init;}=24;
// L35
public int MarketReportHours {get;init;}=24;
// L36
public double InfoHoursPerCell {get;init;}=.6;
// L37
public double CaravanCapacity {get;init;}=360;
// L38
public double RouteRiskWeightHours {get;init;}=48;
// L39
public double CargoLossFraction {get;init;}=.35;
// L40
public int TradeReviewHours {get;init;}=6;
// L41
public int RouteRetryHours {get;init;}=6;
// L42
public double HungerGraceDays {get;init;}=7;
// L43
public double HungerDeathPerDay {get;init;}=.02;
// L44
public double GrowthAfterFedDays {get;init;}=30;
// L45
public double GrowthPerYear {get;init;}=.01;
// L46
public double MinimumTradeQuantity {get;init;}=.01;
// L47
public int EventLimit {get;init;}=20000;
// L48
public string[] TradeResources {get;init;}=["food","wood","goods"];
// L49
public string RentResource {get;init;}="food";
// L50
public void Validate()
// L56
public record Wallet(string Id,decimal Coins);
// L57
public record Market(string SiteId,string ResourceId,double Ask,double Bid,double DailyDemand,double Reserve,double SoldSinceReview=0,double Volume=0,double LastVolume=0);
// L58
public record MarketQuote(string ResourceId,double Ask,double Bid,double Offer,double Want,decimal Budget,double Stock);
// L59
public record MarketReport(string SiteId,double ObservedHour,MarketQuote[] Quotes);
// L60
public record TradeLine(string ResourceId,bool Sell,double Quantity,double Limit);
// L61
public enum TripPhase { Outbound,Returning }
// L62
public record Caravan(string Id,string HomeId,string[] Itinerary,TripPhase Phase,string Node,string? ActiveEdge,string? LegTo,double LegStarted,double DueHour,int LegIndex,TradeLine[] Lines,MarketReport? Visited=null);
// L63
public record EconomicEvent(long Sequence,double Hour,string Kind,string Subject,string Detail,double Quantity=0,decimal Coins=0);
// L64
public record EconomyState(EconomySettings Settings,Wallet[] Wallets,Market[] Markets,Caravan[] Caravans,EconomicEvent[] Events,long Sequence,long NextCaravan,decimal InitialMoney);
// L65
public record HarvestResult(double Sown,double Gross,double SeedReserve,double Rent);
// L66
public record TradePlanInput(string Destination,double Hours,double Fee,double Risk,decimal Cash,MarketQuote[] Own,MarketQuote[] Remote,Dictionary<string,double> ExpectedInbound,double FoodDailyDemand);
// L67
public record TradePlan(string Destination,TradeLine[] Lines,decimal Cash,decimal Fee,double Score);
// L68
public record ProductionAmount(string ResourceId,double Amount);
// L69
public record ProductionPlan(ProductionAmount[] Inputs,ProductionAmount[] Outputs);
// L70
public record RentWeight(string EstateId,double Influence);
// L71
public interface IEconomyModel
// L73
EconomySettings Settings {get;}
// L74
Market ReviewMarket(string site,string resource,double stock,double daily,double reserve);
// L75
MarketQuote QuoteMarket(string site,string resource,double stock,double room,bool preferredExport,bool mayBuy);
// L76
TradePlan? PlanTrade(TradePlanInput input);
// L77
HarvestResult CalculateHarvest(double availableSeed);
// L78
RentWeight[] NormalizeRent(RentWeight[] owners,double neutral);
// L79
ProductionPlan PlanProduction(int population,double nutrition,Dictionary<string,double> inputRates,Dictionary<string,double> outputRates,Dictionary<string,double> stocks,Dictionary<string,double> room);
// L81
decimal Money(string id);
// L81
decimal TotalMoney {get;}
// L81
decimal InitialMoney {get;}
// L82
Wallet[] Wallets();
// L82
void OpenWallet(string id);
// L82
void CloseWallet(string id);
// L82
void TransferMoney(string from,string to,decimal amount);
// L83
Market? GetMarket(string site,string resource);
// L83
void SetMarket(Market market);
// L83
Market[] Markets();
// L84
Caravan[] Caravans();
// L84
string AllocateCaravanId();
// L84
void PutCaravan(Caravan caravan);
// L84
void RemoveCaravan(string id);
// L85
EconomicEvent[] Events(long after=0);
// L85
void Record(double hour,string kind,string subject,string detail,double quantity=0,decimal coins=0);
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 51 | `double[]` | `nonnegative` | `double[] nonnegative=[DevelopmentFoodCost,DevelopmentReserveDays,RentFraction,SeedFraction,HouseholdReserveDays,Observed` |
| 52 | `double[]` | `positive` | `double[] positive=[DevelopmentHoursPerCell,HarvestHours,HarvestPerField,FoodPerPersonDay,BasePrice,PriceBufferDays,Mi` |
| 57 | `double` | `SoldSinceReview` | `double SoldSinceReview=0,double Volume=0,double LastVolume=0)` |
| 57 | `double` | `Volume` | `double Volume=0,double LastVolume=0)` |
| 57 | `double` | `LastVolume` | `double LastVolume=0)` |
| 62 | `MarketReport?` | `Visited` | `MarketReport? Visited=null)` |
| 63 | `double` | `Quantity` | `double Quantity=0,decimal Coins=0)` |
| 63 | `decimal` | `Coins` | `decimal Coins=0)` |
| 85 | `long` | `after` | `long after=0)` |
| 85 | `double` | `quantity` | `double quantity=0,decimal coins=0)` |
| 85 | `decimal` | `coins` | `decimal coins=0)` |

</details>

### `Engine/Models/Economy/Core/EconomyModel.cs`
власник фінансових та торговельних даних, фасад розрахунків

Namespace: `Economy.Core`; SHA-256: `0921eb8419e5c6695ab040c3f53405d84ae15228c31fe53d696d74a40f83847f`

```csharp
// L5
public sealed class EconomyModel:IEconomyModel,IWorldModule
// L7
private EconomySettings settings;
// L8
private Dictionary<string,decimal> wallets;
// L9
private Dictionary<(string,string),Market> markets=new();
// L10
private Dictionary<string,Caravan> caravans=new();
// L11
private List<EconomicEvent> events=[];
// L11
private long sequence,nextCaravan;
// L12
public EconomyModel(EconomySettings settings,IEnumerable<Wallet> funds)
// L13
public string Id
// L13
public int Version
// L13
public IReadOnlyList<string> Dependencies
// L13
public double? NextHour
// L13
public void Tick(double hour)
// L14
public EconomySettings Settings
// L14
public decimal InitialMoney{get;private set;}
// L14
public decimal TotalMoney
// L15
public decimal Money(string id)
// L15
public Wallet[] Wallets()
// L16
public void OpenWallet(string id)
// L16
public void CloseWallet(string id)
// L17
public void TransferMoney(string from,string to,decimal amount)
// L18
public Market ReviewMarket(string site,string resource,double stock,double daily,double reserve)
// L19
public MarketQuote QuoteMarket(string site,string resource,double stock,double room,bool preferredExport,bool mayBuy)
// L20
public TradePlan? PlanTrade(TradePlanInput input)
// L21
public HarvestResult CalculateHarvest(double availableSeed)
// L22
public RentWeight[] NormalizeRent(RentWeight[] owners,double neutral)
// L23
public ProductionPlan PlanProduction(int population,double nutrition,Dictionary<string,double> inputs,Dictionary<string,double> outputs,Dictionary<string,double> stocks,Dictionary<string,double> room)
// L24
public Market? GetMarket(string site,string resource)
// L24
public void SetMarket(Market m)
// L25
public Market[] Markets()
// L26
public Caravan[] Caravans()
// L26
public string AllocateCaravanId()
// L26
public void PutCaravan(Caravan c)
// L26
public void RemoveCaravan(string id)
// L27
public EconomicEvent[] Events(long after=0)
// L27
public void Record(double hour,string kind,string subject,string detail,double quantity=0,decimal coins=0)
// L28
public JsonElement Capture()
// L29
public void Restore(JsonElement state)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 13 | `string` | `Id` | `string Id=>"economy"` |
| 13 | `int` | `Version` | `int Version=>2` |
| 14 | `decimal` | `TotalMoney` | `decimal TotalMoney=>wallets.Values.Sum()` |
| 17 | `decimal` | `next` | `decimal next=wallets[to]+amount` |
| 18 | `var` | `m` | `var m=LegacyPricing.Review(settings,site,resource,stock,Math.Max(settings.MinimumDailyDemand,daily),GetMa` |
| 19 | `var` | `m` | `var m=GetMarket(site,resource)??throw new InvalidOperationException("Market missing")` |
| 19 | `double` | `reserve` | `double reserve=preferredExport?m.Reserve:Math.Max(m.Reserve,m.DailyDemand*settings.PriceTargetDays)` |
| 19 | `double` | `offer` | `double offer=Math.Max(0,stock-reserve)` |
| 19 | `double` | `want` | `double want=mayBuy?Math.Max(0,Math.Min(room,m.DailyDemand*settings.PriceTargetDays-stock)):0` |
| 22 | `double` | `total` | `double total=neutral+owners.Sum(x=>x.Influence)` |
| 27 | `long` | `after` | `long after=0)=>events.Where(x=>x.Sequence>after).ToArray()` |
| 27 | `double` | `quantity` | `double quantity=0,decimal coins=0)` |
| 27 | `decimal` | `coins` | `decimal coins=0)` |
| 29 | `var` | `s` | `var s=StateJson.Unpack<EconomyState>(state)` |

</details>

### `Engine/Models/Economy/Core/LegacyPricing.cs`
старе ціноутворення Entity Lab, згладжування

Namespace: `Economy.Core`; SHA-256: `26b3e0eb005cc8afc488a70d3ee3177aa2bf8e142411c4542e101ee1c2f6f044`

```csharp
// L3
public static class LegacyPricing
// L6
public static Market Review(EconomySettings s,string site,string resource,double stock,double daily,Market? previous,double reserve)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `double` | `demand` | `double demand=Math.Max(1e-9,daily+(previous?.SoldSinceReview??0)*s.ObservedSalesDemandWeight)` |
| 8 | `double` | `p` | `double p=s.BasePrice*(s.ResourceBasePriceMultipliers.GetValueOrDefault(resource,1))*Math.Pow((s.PriceTargetD` |
| 9 | `double` | `k` | `double k=previous is null?1:s.PriceSmoothing` |

</details>

### `Engine/Models/Economy/Core/Production.cs`
розрахунок урожаю з насіння, обмежений рецепт

Namespace: `Economy.Core`; SHA-256: `7b9857579b8e32e454f1aba8458bc0fe55610a42058aa3c0738611b92a0fd2dc`

```csharp
// L3
internal static class Production
// L4
public static HarvestResult Harvest(EconomySettings s,double available)
// L5
public static ProductionPlan Plan(int population,double nutrition,Dictionary<string,double> inputs,Dictionary<string,double> outputs,Dictionary<string,double> stocks,Dictionary<string,double> room)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 4 | `double` | `required` | `double required=s.HarvestPerField*s.SeedFraction,sown=Math.Min(required,available)` |
| 4 | `double` | `gross` | `double gross=s.HarvestPerField*sown/required` |
| 5 | `double` | `scale` | `double scale=population*Math.Clamp(nutrition,0,1)/24d` |
| 5 | `var` | `x` | `var x in inputs.Where(x=>x.Value>0))scale=Math.Min(scale,stocks.GetValueOrDefault(x.Key)/x.Value)` |
| 5 | `var` | `x` | `var x in outputs.Where(x=>x.Value>0))scale=Math.Min(scale,room.GetValueOrDefault(x.Key)/x.Value)` |

</details>

### `Engine/Models/Economy/Core/TradePlanner.cs`
план продажу/закупівлі за котируваннями, бюджетом, ризиком

Namespace: `Economy.Core`; SHA-256: `cc8e26585660c10a3ff02cf5542095445d93b9d518edc2ea00ef051545f925f0`

```csharp
// L3
internal static class TradePlanner
// L4
private static decimal Coin(double x)
// L5
public static TradePlan? Plan(EconomySettings S,TradePlanInput input)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 5 | `decimal` | `fee` | `decimal fee=Coin(input.Fee*2),cash=input.Cash` |
| 6 | `var` | `own` | `var own=input.Own.ToDictionary(q=>q.ResourceId)` |
| 6 | `var` | `other` | `var other=input.Remote.ToDictionary(q=>q.ResourceId)` |
| 7 | `double` | `room` | `double room=S.CaravanCapacity,remoteBudget=(double)input.Remote.Select(q=>q.Budget).DefaultIfEmpty(0).Min(),sal` |
| 7 | `var` | `lines` | `var lines=new List<TradeLine>()` |
| 8 | `var` | `r` | `var r in S.TradeResources.OrderByDescending(r=>other[r].Bid-own[r].Ask))` |
| 8 | `var` | `a` | `var a=own[r]` |
| 8 | `var` | `b` | `var b=other[r]` |
| 8 | `double` | `q` | `double q=Math.Min(room,Math.Min(a.Offer,Math.Min(b.Want,remoteBudget/b.Bid)))` |
| 10 | `double` | `buyRoom` | `double buyRoom=S.CaravanCapacity,available=(double)(cash-fee)+saleRevenue` |
| 10 | `double` | `daily` | `double daily=input.FoodDailyDemand,foodDays=daily<=0?double.PositiveInfinity:own[S.FoodResource].Stock/daily` |
| 10 | `bool` | `urgent` | `bool urgent=foodDays<S.ReserveMarketDays` |
| 11 | `var` | `r` | `var r in S.TradeResources.OrderByDescending(r=>r==S.FoodResource&&urgent?double.MaxValue:own[r].Bid-other[` |
| 11 | `var` | `a` | `var a=own[r]` |
| 11 | `var` | `b` | `var b=other[r]` |
| 11 | `double` | `want` | `double want=Math.Max(0,a.Want-input.ExpectedInbound.GetValueOrDefault(r))` |
| 11 | `double` | `q` | `double q=Math.Min(buyRoom,Math.Min(want,Math.Min(b.Offer,available/b.Ask)))` |
| 12 | `double` | `expectedLoss` | `double expectedLoss=input.Risk*S.CargoLossFraction*(saleValue+buyValue)` |
| 12 | `double` | `score` | `double score=(value-(double)fee-expectedLoss)/(2*input.Hours)` |
| 14 | `double` | `maxCost` | `double maxCost=lines.Where(l=>!l.Sell).Sum(l=>l.Quantity*l.Limit)` |
| 14 | `decimal` | `carried` | `decimal carried=Math.Min(cash-fee,Coin(Math.Max(buyCost,maxCost)))` |

</details>

### `Engine/Models/Knowledge/API/Knowledge.cs`
DTO повідомлень і знань, API

Namespace: `Knowledge.API`; SHA-256: `c9b1d3565ce357888ae163a4628fcb623c9bf8bdbbb8ef7df450f2ac4a6fdf2e`

```csharp
// L3
public record MarketMessage(string RecipientId,MarketReport Report,double DeliveryHour,long Sequence);
// L4
public record KnownMarket(string ObserverId,MarketReport Report,double ReceivedHour);
// L5
public record KnowledgeState(MarketMessage[] Pending,KnownMarket[] Known,long Sequence);
// L6
public interface IKnowledgeModel
// L8
void Send(string recipient,MarketReport report,double deliveryHour);
// L9
void Receive(string recipient,MarketReport report,double receivedHour);
// L10
KnownMarket[] Known(string observer);
// L11
MarketMessage[] Pending();
```

### `Engine/Models/Knowledge/Core/KnowledgeModel.cs`
відкладена доставка і заміна застарілої інформації

Namespace: `Knowledge.Core`; SHA-256: `4fdb4e2c630b02d4428e1ff84c354eec16fec97a11e05a4e41d1bae79a8d9db6`

```csharp
// L6
public sealed class KnowledgeModel:IKnowledgeModel,IWorldModule
// L8
private List<MarketMessage> messages=[];
// L8
private Dictionary<(string,string),KnownMarket> known=new();
// L8
private long sequence;
// L9
public string Id
// L9
public int Version
// L9
public IReadOnlyList<string> Dependencies
// L10
public double? NextHour
// L11
public void Tick(double hour)
// L12
public void Send(string recipient,MarketReport report,double deliveryHour)
// L13
public void Receive(string recipient,MarketReport report,double receivedHour)
// L14
public KnownMarket[] Known(string observer)
// L14
public MarketMessage[] Pending()
// L15
public JsonElement Capture()
// L16
public void Restore(JsonElement state)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 9 | `string` | `Id` | `string Id=>"knowledge"` |
| 9 | `int` | `Version` | `int Version=>1` |
| 11 | `var` | `m` | `var m in messages.Where(x=>x.DeliveryHour==hour).OrderBy(x=>x.Sequence).ToArray())` |
| 13 | `var` | `key` | `var key=(recipient,report.SiteId)` |
| 16 | `var` | `s` | `var s=StateJson.Unpack<KnowledgeState>(state)` |

</details>

### `Engine/Models/Resources/API/Contracts.cs`
повний контракт Resources, DTO, enum

Namespace: `Resources.API`; SHA-256: `91a1d1e3bbd321e22a33776a26faa3b3f3b77e89048827f2ef4e196878e1ed94`

```csharp
// L4
public enum DiffusionModel { A, B, C, Blend, Custom }
// L5
public enum GenerationModel { Constant, Saturating }
// L6
public enum Property { Capacity, Permeability, Generation, Flat, Decay, East, West, North, South, Minimum }
// L7
public enum Mechanic { Diffusion, Generation, Retention, Absorption, Spoilage, Directional, Diagonals, PreventCornerCut, Consumption, Production, Storage, Transfers }
// L8
public enum ModifierOperation { Multiply, Add, Replace }
// L9
public record TerrainType(string Id, string Name, string Color);
// L10
public record ResourceType(string Id, string Name, string Unit, string Color);
// L11
public record CellProfile(double Capacity=100, double Permeability=1, double Generation=0, double Flat=0, double Decay=0, double East=1, double West=1, double North=1, double South=1, double Minimum=0, double Initial=0);
// L13
public record Physics(bool Diffusion=true, bool Generate=true, bool Retention=true, bool Absorption=true, bool Spoilage=true, bool Directional=true, bool Diagonals=true, bool PreventCornerCut=true, bool Consumption=true, bool Production=true, DiffusionModel Model=DiffusionModel.Blend, GenerationModel GenerationModel=global::Resources.API.GenerationModel.Constant, double Mobility=.12, double Alpha=1, double Beta=.7, string? Formula=null, bool Storage=true, bool Transfers=true);
// L18
public record LayerDefinition(string ResourceId, Physics Physics, Dictionary<string,CellProfile> TerrainProfiles);
// L19
public record WorldDefinition(int Width, int Height, double CellMeters, double StartHour, double StepHours, string[] TerrainIds, TerrainType[] Terrains, ResourceType[] Resources, LayerDefinition[] Layers, Dictionary<string,double[]>? InitialStocks=null);
// L22
public record CellResource(int Cell,string ResourceId);
// L23
public record CellOverride(int Cell, string ResourceId, Property Property, double Value);
// L25
public record Modifier(string Id, string ResourceId, int[]? Cells, Property Property, ModifierOperation Operation, double Value, double StartHour, double? EndHour, int Priority=0);
// L27
public record Quantity(string ResourceId, double Amount);
// L29
public record StoragePort(string ResourceId, double Capacity, double IntakePerHour=0, double ReleasePerHour=0);
// L30
public record ObjectDefinition(string Id, string Name, Quantity[] Inputs, Quantity[] Outputs, StoragePort[]? Storage=null);
// L31
public record StoredStock(string ObjectId,string ResourceId,double Amount);
// L32
public record TransferRule(string Id,int From,int To,string ResourceId,double RatePerHour,bool Enabled=true);
// L33
public record ObjectState(string Id, string TypeId, int Cell, bool Enabled=true, double Efficiency=1);
// L34
public record EdgeOverride(int From, int To, string ResourceId, double Multiplier);
// L35
public record InfluenceGroup(string Id, double Capacity, string[] ResourceIds);
// L36
public record ResourceBalance(double Initial, double ExternalIn=0, double ExternalOut=0, double Generated=0, double Consumed=0, double Lost=0, double Displaced=0);
// L38
public record ResourceEvent(long Sequence, double Hour, string Kind, string ResourceId, int? Cell, double Amount, string Reason);
// L39
public record FlowSample(int From,int To,double Amount);
// L40
public record AdvanceReport(double Hour,ResourceEvent[] CriticalEvents);
// L41
public record CellState(int Cell, string TerrainId, string ResourceId, double Stock, CellProfile Base, CellProfile Effective, Physics Physics, double CurrentGenerationRate);
// L42
public record LayerSummary(string ResourceId, double Stock, ResourceBalance Balance, double Residual, double IsolatedStock=0);
// L43
public record Snapshot(WorldDefinition Definition, double Hour, double NextStepHour, Dictionary<string,double[]> Stocks, Dictionary<string,ResourceBalance> Balances, CellOverride[] Overrides, Modifier[] Modifiers, ObjectDefinition[] ObjectTypes, ObjectState[] Objects, EdgeOverride[] Edges, InfluenceGroup[] InfluenceGroups, ResourceEvent[] Events, long Sequence, Dictionary<string,double>? EventThresholds=null, StoredStock[]? Storage=null, TransferRule[]? Transfers=null, CellResource[]? DisabledGeneration=null);
// L48
public interface IResourceModel
// L50
event Action<ResourceEvent>? CriticalEvent;
// L51
double Hour {get;}
// L52
double NextUpdateHour {get;}
// L53
int Width {get;}
// L54
int Height {get;}
// L55
double StepHours {get;}
// L56
TerrainType[] GetTerrains();
// L57
ResourceType[] GetResources();
// L58
string[] GetTerrainIds();
// L59
LayerDefinition[] GetProfiles();
// L60
ObjectDefinition[] GetObjectTypes();
// L61
ObjectState[] GetObjects();
// L62
Modifier[] GetModifiers();
// L63
InfluenceGroup[] GetInfluenceGroups();
// L64
CellState GetCell(int cell, string resourceId);
// L65
double[] GetStocks(string resourceId);
// L66
FlowSample[] GetLastFlows(string resourceId,int maximum=2000);
// L67
LayerSummary GetSummary(string resourceId);
// L68
ResourceEvent[] ReadEvents(long afterSequence);
// L69
void AdvanceTo(double hour);
// L70
AdvanceReport AdvanceUntilCriticalOr(double hour);
// L71
void AddResource(int cell,string resourceId,double amount,string reason);
// L72
void SetResourceStock(int cell,string resourceId,double amount,string reason);
// L73
void RemoveResource(int cell,string resourceId,double amount,string reason);
// L74
void TransferResource(int from,int to,string resourceId,double amount,string reason);
// L75
void SetCellType(int cell,string terrainId);
// L76
void SetCellProperty(int cell,string resourceId,Property property,double value);
// L77
void ClearCellProperty(int cell,string resourceId,Property property);
// L78
void AddModifier(Modifier modifier);
// L79
void RemoveModifier(string id);
// L80
void SetPhysics(string resourceId,Physics physics);
// L81
void SetMechanicEnabled(Mechanic mechanic,bool enabled,string? resourceId=null);
// L82
void ApplyProfiles(LayerDefinition[] profiles);
// L83
void RegisterObjectType(ObjectDefinition definition);
// L84
void ApplyObjectTypes(ObjectDefinition[] definitions);
// L85
void CreateObject(ObjectState state);
// L86
void SetObjectEnabled(string id,bool enabled);
// L87
void SetObjectEfficiency(string id,double efficiency);
// L88
void RemoveObject(string id);
// L89
void SetEdge(EdgeOverride edge);
// L90
void SetGenerationEnabled(int cell,string resourceId,bool enabled);
// L91
double GetStored(string objectId,string resourceId);
// L92
double GetStorageCapacity(string objectId,string resourceId);
// L94
void DepositStored(string objectId,string resourceId,double amount,string reason);
// L95
void WithdrawStored(string objectId,string resourceId,double amount,string reason);
// L96
void TransferStored(string fromObjectId,string toObjectId,string resourceId,double amount,string reason);
// L97
void CollectIntoStore(int fromCell,string objectId,string resourceId,double amount,string reason);
// L98
void ReleaseStoredToCell(string objectId,int toCell,string resourceId,double amount,string reason);
// L99
void StoreResource(string objectId,string resourceId,double amount);
// L100
void ReleaseResource(string objectId,string resourceId,double amount);
// L101
void SetTransfer(TransferRule rule);
// L102
void RemoveTransfer(string id);
// L103
void AddInfluenceGroup(InfluenceGroup group);
// L104
void RemoveInfluenceGroup(string id);
// L105
void SetLowStockEvent(string resourceId,double? threshold);
// L106
Snapshot CaptureState();
// L107
IResourceModel Fork();
// L110
public interface IResourceModelFactory
// L112
IResourceModel Create(WorldDefinition definition);
// L113
IResourceModel Restore(Snapshot state);
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 11 | `double` | `Capacity` | `double Capacity=100, double Permeability=1, double Generation=0, double Flat=0,` |
| 11 | `double` | `Permeability` | `double Permeability=1, double Generation=0, double Flat=0,` |
| 11 | `double` | `Generation` | `double Generation=0, double Flat=0,` |
| 11 | `double` | `Flat` | `double Flat=0,` |
| 12 | `double` | `Decay` | `double Decay=0, double East=1, double West=1, double North=1, double South=1, double Minimum=0, double Initial=0` |
| 12 | `double` | `East` | `double East=1, double West=1, double North=1, double South=1, double Minimum=0, double Initial=0)` |
| 12 | `double` | `West` | `double West=1, double North=1, double South=1, double Minimum=0, double Initial=0)` |
| 12 | `double` | `North` | `double North=1, double South=1, double Minimum=0, double Initial=0)` |
| 12 | `double` | `South` | `double South=1, double Minimum=0, double Initial=0)` |
| 12 | `double` | `Minimum` | `double Minimum=0, double Initial=0)` |
| 12 | `double` | `Initial` | `double Initial=0)` |
| 13 | `bool` | `Diffusion` | `bool Diffusion=true, bool Generate=true, bool Retention=true, bool Absorption=true,` |
| 13 | `bool` | `Generate` | `bool Generate=true, bool Retention=true, bool Absorption=true,` |
| 13 | `bool` | `Retention` | `bool Retention=true, bool Absorption=true,` |
| 13 | `bool` | `Absorption` | `bool Absorption=true,` |
| 14 | `bool` | `Spoilage` | `bool Spoilage=true, bool Directional=true, bool Diagonals=true, bool PreventCornerCut=true,` |
| 14 | `bool` | `Directional` | `bool Directional=true, bool Diagonals=true, bool PreventCornerCut=true,` |
| 14 | `bool` | `Diagonals` | `bool Diagonals=true, bool PreventCornerCut=true,` |
| 14 | `bool` | `PreventCornerCut` | `bool PreventCornerCut=true,` |
| 15 | `bool` | `Consumption` | `bool Consumption=true, bool Production=true, DiffusionModel Model=DiffusionModel.Blend,` |
| 15 | `bool` | `Production` | `bool Production=true, DiffusionModel Model=DiffusionModel.Blend,` |
| 16 | `double` | `Mobility` | `double Mobility=.12, double Alpha=1, double Beta=.7,` |
| 16 | `double` | `Alpha` | `double Alpha=1, double Beta=.7,` |
| 16 | `double` | `Beta` | `double Beta=.7,` |
| 17 | `string?` | `Formula` | `string? Formula=null, bool Storage=true, bool Transfers=true)` |
| 17 | `bool` | `Storage` | `bool Storage=true, bool Transfers=true)` |
| 17 | `bool` | `Transfers` | `bool Transfers=true)` |
| 26 | `int` | `Priority` | `int Priority=0)` |
| 29 | `double` | `IntakePerHour` | `double IntakePerHour=0, double ReleasePerHour=0)` |
| 29 | `double` | `ReleasePerHour` | `double ReleasePerHour=0)` |
| 32 | `bool` | `Enabled` | `bool Enabled=true)` |
| 33 | `bool` | `Enabled` | `bool Enabled=true, double Efficiency=1)` |
| 33 | `double` | `Efficiency` | `double Efficiency=1)` |
| 36 | `double` | `ExternalIn` | `double ExternalIn=0, double ExternalOut=0, double Generated=0,` |
| 36 | `double` | `ExternalOut` | `double ExternalOut=0, double Generated=0,` |
| 36 | `double` | `Generated` | `double Generated=0,` |
| 37 | `double` | `Consumed` | `double Consumed=0, double Lost=0, double Displaced=0)` |
| 37 | `double` | `Lost` | `double Lost=0, double Displaced=0)` |
| 37 | `double` | `Displaced` | `double Displaced=0)` |
| 42 | `double` | `IsolatedStock` | `double IsolatedStock=0)` |
| 66 | `int` | `maximum` | `int maximum=2000)` |
| 81 | `string?` | `resourceId` | `string? resourceId=null)` |

</details>

### `Engine/Models/Resources/Benchmarks/Program.cs`
Точка входу / перевірки: див. реєстр файлів.

Namespace: `(top-level / global)`; SHA-256: `72ec3944f0aeab54d44e420718d9b3ae486830ad688a4c5aa1f66de45a93eb12`

Top-level програма або декларації без модифікаторів; локальні оголошення нижче.

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `string` | `data` | `string data=Files.FindData(args.Length>0?args[0]:null)` |
| 8 | `string` | `output` | `string output=args.Length>1?args[1]:"benchmarks.csv"` |
| 9 | `int` | `iterations` | `int iterations=args.Length>2?int.Parse(args[2]):10` |
| 11 | `var` | `t` | `var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain","Legacy"))` |
| 12 | `var` | `p` | `var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics","Legacy"))` |
| 13 | `string[]` | `selected` | `string[] selected=["food","water","wood"]` |
| 16 | `var` | `writer` | `var writer=new StreamWriter(output)` |
| 17 | `int` | `side` | `int side in new[]` |
| 19 | `var` | `map` | `var map=MapGenerator.Generate(side,side,1327,t.TerrainIds.Select(id=>new GenerationRule(id,1)).ToArray(),16` |
| 20 | `var` | `stocks` | `var stocks=selected.ToDictionary(id=>id,id=>Enumerable.Range(0,side*side).Select(i=> (double)((i*17L+id.Length` |
| 21 | `var` | `d` | `var d=Files.CreateWorld(data,t,p,side,side,250,1,map) with` |
| 22 | `IResourceModel` | `m` | `IResourceModel m=new ResourceModelFactory().Create(d)` |
| 23 | `var` | `times` | `var times=new double[iterations]` |
| 23 | `long` | `before` | `long before=GC.GetAllocatedBytesForCurrentThread()` |
| 24 | `int` | `i` | `int i=0` |
| 24 | `long` | `start` | `long start=Stopwatch.GetTimestamp()` |
| 25 | `long` | `allocated` | `long allocated=GC.GetAllocatedBytesForCurrentThread()-before` |
| 26 | `double` | `residual` | `double residual=selected.Max(r=>Math.Abs(m.GetSummary(r).Residual))` |
| 27 | `string` | `row` | `string row=FormattableString.Invariant($"` |

</details>

### `Engine/Models/Resources/Core/Commands.cs`
команди ресурсного API

Namespace: `Resources.Core`; SHA-256: `526060f03b57e454b0a8f41fb7ec54b7a59a149fd6efa03e38224d7799a994b4`

```csharp
// L3
internal sealed partial class ResourceModel
// L5
public void AddResource(int cell,string id,double q,string reason)
// L6
public void SetResourceStock(int cell,string id,double amount,string reason)
// L7
public void RemoveResource(int cell,string id,double q,string reason)
// L8
public void TransferResource(int from,int to,string id,double q,string reason)
// L9
public void SetCellType(int cell,string id)
// L10
public void SetCellProperty(int cell,string id,Property property,double v)
// L11
public void ClearCellProperty(int cell,string id,Property p)
// L12
public void AddModifier(Modifier m)
// L13
public void RemoveModifier(string id)
// L14
public void SetPhysics(string id,Physics p)
// L15
public void SetMechanicEnabled(Mechanic mechanic,bool enabled,string? resourceId=null)
// L16
public void ApplyProfiles(LayerDefinition[] p)
// L17
public void RegisterObjectType(ObjectDefinition d)
// L18
public void ApplyObjectTypes(ObjectDefinition[] definitions)
// L19
public void CreateObject(ObjectState o)
// L20
public void SetObjectEnabled(string id,bool enabled)
// L21
public void SetObjectEfficiency(string id,double efficiency)
// L22
public void RemoveObject(string id)
// L23
public void SetGenerationEnabled(int cell,string resourceId,bool enabled)
// L24
public double GetStored(string objectId,string resourceId)
// L25
private StoragePort Port(string objectId,string resourceId)
// L26
public void StoreResource(string objectId,string resourceId,double amount)
// L27
public void ReleaseResource(string objectId,string resourceId,double amount)
// L28
public void SetTransfer(TransferRule t)
// L29
public void RemoveTransfer(string id)
// L30
public void SetEdge(EdgeOverride e)
// L31
public void AddInfluenceGroup(InfluenceGroup g)
// L32
public void RemoveInfluenceGroup(string id)
// L33
private void CapInfluenceAt(int cell,string id)
// L34
public void SetLowStockEvent(string id,double? t)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 5 | `long` | `before` | `long before=sequence` |
| 5 | `var` | `a` | `var a=stocks[id]` |
| 6 | `double` | `current` | `double current=stocks[id][cell]` |
| 7 | `long` | `before` | `long before=sequence` |
| 7 | `var` | `a` | `var a=stocks[id]` |
| 7 | `double` | `old` | `double old=a[cell]` |
| 8 | `long` | `before` | `long before=sequence` |
| 8 | `var` | `a` | `var a=stocks[id]` |
| 8 | `double` | `old` | `double old=a[from]` |
| 9 | `string` | `prior` | `string prior=world.TerrainIds[cell]` |
| 9 | `var` | `l` | `var l in world.Layers)ValidateEffective(l)` |
| 10 | `var` | `key` | `var key=(cell,id,property)` |
| 10 | `bool` | `had` | `bool had=overrides.TryGetValue(key,out double prior)` |
| 11 | `var` | `key` | `var key=(cell,id,p)` |
| 12 | `int` | `i` | `int i in m.Cells)Cell(i)` |
| 13 | `var` | `old` | `var old=modifiers.FirstOrDefault(m=>m.Id==id)` |
| 15 | `string?` | `resourceId` | `string? resourceId=null)` |
| 16 | `var` | `old` | `var old=world` |
| 16 | `var` | `l` | `var l in world.Layers)ValidateEffective(l)` |
| 17 | `var` | `q` | `var q in d.Inputs.Concat(d.Outputs))` |
| 17 | `var` | `p` | `var p in d.Storage??[])` |
| 18 | `var` | `old` | `var old=new Dictionary<string,ObjectDefinition>(types)` |
| 18 | `var` | `nextStorage` | `var nextStorage=new Dictionary<(string,string),double>()` |
| 18 | `var` | `d` | `var d in definitions)RegisterObjectType(d)` |
| 18 | `var` | `o` | `var o in objects.Values)` |
| 18 | `var` | `p` | `var p in types[o.TypeId].Storage??[])` |
| 18 | `double` | `amount` | `double amount=storage.GetValueOrDefault((o.Id,p.ResourceId))` |
| 19 | `var` | `p` | `var p in types[o.TypeId].Storage??[])storage[(o.Id,p.ResourceId)]=0` |
| 22 | `var` | `o` | `var o=objects[id]` |
| 22 | `var` | `key` | `var key in storage.Keys.Where(x=>x.Item1==id).ToArray())storage.Remove(key)` |
| 26 | `long` | `before` | `long before=sequence` |
| 26 | `var` | `o` | `var o=objects[objectId]` |
| 26 | `var` | `key` | `var key=(objectId,resourceId)` |
| 26 | `double` | `prior` | `double prior=storage[key]` |
| 26 | `double` | `old` | `double old=stocks[resourceId][o.Cell]` |
| 27 | `long` | `before` | `long before=sequence` |
| 27 | `var` | `o` | `var o=objects[objectId]` |
| 27 | `var` | `key` | `var key=(objectId,resourceId)` |
| 31 | `long` | `before` | `long before=sequence` |
| 31 | `var` | `r` | `var r in g.ResourceIds)` |
| 31 | `int` | `i` | `int i=0` |
| 33 | `var` | `g` | `var g=groups.FirstOrDefault(x=>x.ResourceIds.Contains(id))` |
| 33 | `double` | `sum` | `double sum=g.ResourceIds.Sum(r=>stocks[r][cell])` |
| 33 | `double` | `scale` | `double scale=g.Capacity/sum` |
| 33 | `string` | `r` | `string r in g.ResourceIds)` |
| 33 | `double` | `old` | `double old=stocks[r][cell],v=old*scale` |

</details>

### `Engine/Models/Resources/Core/EffectiveProfiles.cs`
ефективні профілі та оптимізація їх обчислення

Namespace: `Resources.Core`; SHA-256: `0d00f01f76d691a979b9f946cf462db654e83d4e5b95d92babcd6c0a756d73b5`

```csharp
// L3
internal sealed partial class ResourceModel
// L5
private void ValidateEffective(LayerDefinition l)
// L6
private CellProfile[] BuildProfiles(LayerDefinition l,double at)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 5 | `double` | `at` | `double at in modifiers.Where(m=>m.ResourceId==l.ResourceId).SelectMany(m=>new[]` |
| 6 | `var` | `result` | `var result=new CellProfile[N]` |
| 6 | `int` | `i` | `int i=0` |
| 6 | `var` | `m` | `var m in modifiers.Where(m=>m.ResourceId==l.ResourceId&&m.StartHour<=at&&(!m.EndHour.HasValue\|\|at<m.EndHou` |
| 6 | `var` | `cache` | `var cache=new Dictionary<CellProfile,CellProfile>()` |
| 6 | `var` | `p` | `var p=result[i]` |
| 6 | `double` | `v` | `double v=Read(p,m.Property)` |
| 6 | `int` | `i` | `int i=0` |
| 6 | `int` | `i` | `int i in m.Cells.Distinct())Apply(i)` |
| 6 | `var` | `k` | `var k in generationDisabled)if(k.Item2==l.ResourceId)result[k.Item1]=result[k.Item1] with` |

</details>

### `Engine/Models/Resources/Core/Formula.cs`
безпечний арифметичний вираз дифузії

Namespace: `Resources.Core`; SHA-256: `76134e1f2a0e5de5a3a3452409eab4ecd52e8660d48c6226e1496d531a3f3a2b`

```csharp
// L4
internal sealed class Formula
// L6
private readonly string text;
// L6
private int pos;
// L6
private int depth;
// L6
private readonly Func<double[],double> root;
// L7
private static readonly string[] Names=["k","ci","cj","ri","rj","si","sj","ds","h","alpha","beta","dt"];
// L8
public Formula(string text)
// L9
public double Eval(double[] a)
// L10
private void Space()
// L11
private bool Eat(char c)
// L12
private Func<double[],double> Expr()
// L13
private Func<double[],double> Term()
// L14
private Func<double[],double> Unary()
// L15
private Func<double[],double> Atom()
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `string[]` | `Names` | `string[] Names=["k","ci","cj","ri","rj","si","sj","ds","h","alpha","beta","dt"]` |
| 12 | `var` | `a` | `var a=Term()` |
| 12 | `var` | `l` | `var l=a` |
| 12 | `var` | `r` | `var r=Term()` |
| 12 | `var` | `l` | `var l=a` |
| 12 | `var` | `r` | `var r=Term()` |
| 13 | `var` | `a` | `var a=Unary()` |
| 13 | `var` | `l` | `var l=a` |
| 13 | `var` | `r` | `var r=Unary()` |
| 13 | `var` | `l` | `var l=a` |
| 13 | `var` | `r` | `var r=Unary()` |
| 14 | `var` | `a` | `var a=Unary()` |
| 14 | `var` | `b` | `var b=Atom()` |
| 14 | `var` | `e` | `var e=Unary()` |
| 15 | `var` | `a` | `var a=Expr()` |
| 16 | `int` | `start` | `int start=pos` |
| 16 | `double` | `v` | `double v=double.Parse(text[start..pos],CultureInfo.InvariantCulture)` |
| 17 | `string` | `name` | `string name=text[start..pos]` |
| 17 | `int` | `idx` | `int idx=Array.IndexOf(Names,name)` |
| 17 | `var` | `l` | `var l=Expr()` |
| 17 | `var` | `r` | `var r=Expr()` |

</details>

### `Engine/Models/Resources/Core/IsolatedStock.cs`
прямі операції ізольованих матеріальних запасів

Namespace: `Resources.Core`; SHA-256: `b79e9576431769776bb685e98c5773353795c2f4bb355d49ad755566ec1b776b`

```csharp
// L3
internal sealed partial class ResourceModel
// L5
public double GetStorageCapacity(string objectId,string resourceId)
// L6
private void CheckRoom(string objectId,string id,double amount)
// L7
private void CheckStock(string objectId,string id,double amount)
// L8
private void MaterialOnly(string id)
// L9
public void DepositStored(string objectId,string id,double amount,string reason)
// L10
public void WithdrawStored(string objectId,string id,double amount,string reason)
// L11
public void TransferStored(string from,string to,string id,double amount,string reason)
// L12
public void CollectIntoStore(int cell,string objectId,string id,double amount,string reason)
// L13
public void ReleaseStoredToCell(string objectId,int cell,string id,double amount,string reason)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 12 | `var` | `a` | `var a=stocks[id]` |
| 12 | `long` | `before` | `long before=sequence` |
| 12 | `double` | `old` | `double old=a[cell]` |

</details>

### `Engine/Models/Resources/Core/ResourceModel.cs`
внутрішній стан, валідатори, доступ, планування

Namespace: `Resources.Core`; SHA-256: `abfda9285f90fc7478b64aad5f0a9febfd78b2d3c7251279afcc460d77ed8fef`

```csharp
// L6
internal sealed partial class ResourceModel : IResourceModel
// L8
const double Eps=1e-12;
// L9
const double MaxScalar=1e12;
// L10
private bool publishing;
// L11
public event Action<ResourceEvent>? CriticalEvent;
// L12
private void EnsureWritable()
// L13
private WorldDefinition world;
// L14
private readonly Dictionary<string,(double[] Values,int Slots)> lastFlows=new(StringComparer.Ordinal);
// L15
private readonly Dictionary<string,double[]> stocks=new(StringComparer.Ordinal);
// L16
private readonly Dictionary<string,ResourceBalance> balances=new(StringComparer.Ordinal);
// L17
private readonly Dictionary<(int,string,Property),double> overrides=new();
// L18
private readonly List<Modifier> modifiers=[];
// L19
private readonly Dictionary<string,ObjectDefinition> types=new(StringComparer.Ordinal);
// L20
private readonly Dictionary<string,ObjectState> objects=new(StringComparer.Ordinal);
// L21
private readonly Dictionary<(int,int,string),double> edges=new();
// L22
private readonly List<InfluenceGroup> groups=[];
// L23
private readonly Dictionary<(string,string),double> storage=new();
// L24
private readonly Dictionary<string,TransferRule> transfers=new(StringComparer.Ordinal);
// L25
private readonly HashSet<(int,string)> generationDisabled=new();
// L26
private readonly List<ResourceEvent> events=[];
// L27
private readonly Dictionary<string,double> thresholds=new(StringComparer.Ordinal);
// L28
private long sequence;
// L29
private double next;
// L30
public double Hour {get;private set;}
// L31
public double NextUpdateHour
// L32
public int Width
// L33
public int Height
// L34
public double StepHours
// L35
public TerrainType[] GetTerrains()
// L36
public ResourceType[] GetResources()
// L37
public string[] GetTerrainIds()
// L38
public LayerDefinition[] GetProfiles()
// L39
public ObjectDefinition[] GetObjectTypes()
// L40
public ObjectState[] GetObjects()
// L41
public Modifier[] GetModifiers()
// L42
public InfluenceGroup[] GetInfluenceGroups()
// L43
private int N
// L44
private static T Copy<T>(T x)
// L45
private static void Require(bool ok,string message)
// L46
private static void Nonneg(double x,string name)
// L47
private static void Positive(double x,string name)
// L48
private void Cell(int i)
// L49
private LayerDefinition Layer(string id)
// L50
private static void ValidatePhysics(Physics p)
// L51
private static void ValidateProfile(CellProfile p)
// L52
private static bool Unique(IEnumerable<string> x)
// L53
private void ValidateLayers(LayerDefinition[] ls)
// L54
public ResourceModel(WorldDefinition definition)
// L55
private static double Read(CellProfile p,Property k)
// L56
private static CellProfile Write(CellProfile p,Property k,double v)
// L57
private static readonly Property[] Properties=Enum.GetValues<Property>();
// L58
private CellProfile Effective(int cell,LayerDefinition l,double at)
// L59
public CellState GetCell(int cell,string id)
// L60
public double[] GetStocks(string id)
// L61
public FlowSample[] GetLastFlows(string id,int maximum=2000)
// L62
public LayerSummary GetSummary(string id)
// L63
public ResourceEvent[] ReadEvents(long afterSequence)
// L64
private void Log(string kind,string r,int? cell,double q,string reason)
// L65
private ResourceEvent[] CriticalSince(long after)
// L66
private void PublishCritical(ResourceEvent[] batch)
// L67
private void Crossing(string id,int cell,double old,double value)
// L68
public void AdvanceTo(double hour)
// L69
public AdvanceReport AdvanceUntilCriticalOr(double hour)
// L70
private AdvanceReport AdvanceInternal(double hour,bool stopAtCritical)
// L74
public sealed class ResourceModelFactory : IResourceModelFactory
// L76
public IResourceModel Create(WorldDefinition definition)
// L77
public IResourceModel Restore(Snapshot state)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `double` | `Eps` | `double Eps=1e-12` |
| 9 | `double` | `MaxScalar` | `double MaxScalar=1e12` |
| 31 | `double` | `NextUpdateHour` | `double NextUpdateHour=>modifiers.SelectMany(m=>new[]` |
| 32 | `int` | `Width` | `int Width=>world.Width` |
| 33 | `int` | `Height` | `int Height=>world.Height` |
| 34 | `double` | `StepHours` | `double StepHours=>world.StepHours` |
| 43 | `int` | `N` | `int N=>world.TerrainIds.Length` |
| 51 | `var` | `x` | `var x in new[]` |
| 53 | `var` | `l` | `var l in ls)` |
| 53 | `var` | `p` | `var p in l.TerrainProfiles.Values)ValidateProfile(p)` |
| 54 | `var` | `l` | `var l in world.Layers)` |
| 54 | `var` | `a` | `var a=world.InitialStocks?.GetValueOrDefault(l.ResourceId)?.ToArray()??world.TerrainIds.Select(t=>l.Terra` |
| 54 | `var` | `v` | `var v in a)Nonneg(v,"Stock")` |
| 57 | `Property[]` | `Properties` | `Property[] Properties=Enum.GetValues<Property>()` |
| 58 | `var` | `p` | `var p=l.TerrainProfiles[world.TerrainIds[cell]]` |
| 58 | `var` | `k` | `var k in Properties)if(overrides.TryGetValue((cell,l.ResourceId,k),out var v))p=Write(p,k,v)` |
| 58 | `var` | `m` | `var m in modifiers.Where(m=>m.ResourceId==l.ResourceId&&m.StartHour<=at&&(!m.EndHour.HasValue\|\|at<m.EndHou` |
| 58 | `double` | `v` | `double v=Read(p,m.Property)` |
| 59 | `var` | `l` | `var l=Layer(id)` |
| 59 | `var` | `p` | `var p=Effective(cell,l,Hour)` |
| 59 | `double` | `stock` | `double stock=stocks[id][cell]` |
| 59 | `double` | `rate` | `double rate=l.Physics.Generate?p.Generation*(l.Physics.GenerationModel==GenerationModel.Saturating?Math.Max(0,1` |
| 61 | `int` | `maximum` | `int maximum=2000)` |
| 61 | `double` | `largest` | `double largest=frame.Values.Select(Math.Abs).DefaultIfEmpty(0).Max()` |
| 61 | `double` | `threshold` | `double threshold=Math.Max(Eps,largest*.035)` |
| 61 | `var` | `result` | `var result=new List<FlowSample>()` |
| 61 | `int` | `i` | `int i=0` |
| 61 | `int` | `d` | `int d=0` |
| 61 | `double` | `q` | `double q=frame.Values[i*frame.Slots+d]` |
| 61 | `int` | `j` | `int j=i+dy*Width+dx` |
| 62 | `double` | `sum` | `double sum=stocks[id].Sum(), isolated=storage.Where(x=>x.Key.Item2==id).Sum(x=>x.Value)` |
| 62 | `var` | `b` | `var b=balances[id]` |
| 65 | `var` | `found` | `var found=new List<ResourceEvent>()` |
| 65 | `int` | `i` | `int i=events.Count-1` |
| 66 | `var` | `e` | `var e in batch)foreach(Action<ResourceEvent> receiver in CriticalEvent.GetInvocationList())` |
| 70 | `long` | `origin` | `long origin=sequence` |
| 70 | `double` | `end` | `double end=Math.Min(NextUpdateHour,hour)` |
| 70 | `bool` | `due` | `bool due=end>=next` |
| 70 | `double` | `newNext` | `double newNext=due?next+world.StepHours:next` |
| 70 | `long` | `before` | `long before=sequence` |
| 70 | `var` | `batch` | `var batch=CriticalSince(before)` |

</details>

### `Engine/Models/Resources/Core/SimulationPipeline.cs`
фізичний крок, одночасний розподіл, дифузія, впливи, баланс

Namespace: `Resources.Core`; SHA-256: `d2646ad3b31e882c59eac6dfce476582ca0e802b2c2d2d004aa513811dab836c`

```csharp
// L3
internal sealed partial class ResourceModel
// L5
private static double H(double a,double b)
// L6
private static double Direction(CellProfile p,int dx,int dy)
// L7
private static readonly (int x,int y)[] Dirs=[(1,0),(0,1),(1,1),(-1,1)];
// L9
private void Step(double end)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 6 | `double` | `a` | `double a=dx==0?1:dx>0?p.East:p.West,b=dy==0?1:dy>0?p.South:p.North` |
| 9 | `double` | `dt` | `double dt=end-Hour` |
| 9 | `var` | `available` | `var available=new Dictionary<string,double[]>()` |
| 9 | `var` | `local` | `var local=new Dictionary<string,double[]>()` |
| 9 | `var` | `profiles` | `var profiles=new Dictionary<string,CellProfile[]>()` |
| 9 | `var` | `delta` | `var delta=new Dictionary<string,ResourceBalance>()` |
| 10 | `var` | `l` | `var l in world.Layers)` |
| 10 | `string` | `r` | `string r=l.ResourceId` |
| 10 | `var` | `a` | `var a=stocks[r]` |
| 10 | `var` | `p` | `var p=BuildProfiles(l,Hour)` |
| 10 | `var` | `av` | `var av=new double[N]` |
| 10 | `var` | `add` | `var add=new double[N]` |
| 10 | `double` | `gen` | `double gen=0,lost=0` |
| 10 | `int` | `i` | `int i=0` |
| 10 | `var` | `c` | `var c=p[i]` |
| 10 | `double` | `loss` | `double loss=Math.Min(a[i],(l.Physics.Spoilage?a[i]*(1-Math.Exp(-c.Decay*dt)):0)+(l.Physics.Absorption?c.Flat*dt` |
| 12 | `var` | `cellGroup` | `var cellGroup in objects.Values.Where(o=>o.Enabled&&o.Efficiency>0).OrderBy(o=>o.Id,StringComparer.Ordinal).GroupB` |
| 12 | `int` | `i` | `int i=cellGroup.Key` |
| 12 | `var` | `jobs` | `var jobs=cellGroup.SelectMany(o=>` |
| 12 | `var` | `d` | `var d=types[o.TypeId]` |
| 12 | `var` | `remaining` | `var remaining=jobs.Select(j=>j.o.Efficiency*dt).ToArray()` |
| 12 | `int` | `pass` | `int pass=0` |
| 12 | `var` | `active` | `var active=Enumerable.Range(0,jobs.Length).Where(j=>remaining[j]>Eps&&jobs[j].def.Inputs.All(q=>q.Amount==0\|\|a` |
| 12 | `var` | `demand` | `var demand=new Dictionary<string,double>()` |
| 12 | `int` | `j` | `int j in active)foreach(var q in jobs[j].def.Inputs)demand[q.ResourceId]=demand.GetValueOrDefault(q.Resour` |
| 12 | `var` | `q` | `var q in jobs[j].def.Inputs)demand[q.ResourceId]=demand.GetValueOrDefault(q.ResourceId)+q.Amount*remaining` |
| 12 | `double` | `f` | `double f=1` |
| 12 | `int` | `j` | `int j in active)` |
| 12 | `double` | `work` | `double work=remaining[j]*f` |
| 12 | `var` | `q` | `var q in jobs[j].def.Inputs)` |
| 12 | `double` | `take` | `double take=q.Amount*work` |
| 12 | `var` | `d` | `var d=delta[q.ResourceId]` |
| 12 | `var` | `q` | `var q in jobs[j].def.Outputs)` |
| 12 | `double` | `add` | `double add=q.Amount*work` |
| 12 | `var` | `d` | `var d=delta[q.ResourceId]` |
| 13 | `var` | `stagedStorage` | `var stagedStorage=new Dictionary<(string,string),double>(storage)` |
| 14 | `var` | `claims` | `var claims=new List<(string Resource,int From,int To,string? Store,double Amount)>()` |
| 15 | `var` | `o` | `var o in objects.Values.Where(o=>o.Enabled).OrderBy(o=>o.Id,StringComparer.Ordinal))foreach(var p in (type` |
| 15 | `var` | `p` | `var p in (types[o.TypeId].Storage??[]).Where(p=>Layer(p.ResourceId).Physics.Storage))` |
| 15 | `var` | `key` | `var key=(o.Id,p.ResourceId)` |
| 15 | `double` | `stored` | `double stored=storage[key],cap=profiles[p.ResourceId][o.Cell].Capacity` |
| 15 | `double` | `eq` | `double eq=(stocks[p.ResourceId][o.Cell]/cap-stored/p.Capacity)/(1/cap+1/p.Capacity)` |
| 15 | `double` | `take` | `double take=Math.Min(p.Capacity-stored,Math.Min(eq,p.IntakePerHour*dt*o.Efficiency))` |
| 15 | `double` | `release` | `double release=Math.Min(stored,Math.Min(-eq,p.ReleasePerHour*dt*o.Efficiency))` |
| 16 | `var` | `t` | `var t in transfers.Values.Where(t=>t.Enabled&&Layer(t.ResourceId).Physics.Transfers).OrderBy(t=>t.Id,Strin` |
| 17 | `var` | `group` | `var group in claims.GroupBy(c=>(c.Resource,c.From)))` |
| 17 | `double` | `want` | `double want=group.Sum(c=>c.Amount),fraction=want>0?Math.Min(1,Math.Max(0,available[group.Key.Resource][group.Ke` |
| 17 | `var` | `c` | `var c in group)` |
| 17 | `double` | `q` | `double q=c.Amount*fraction` |
| 18 | `var` | `stagedFlows` | `var stagedFlows=new Dictionary<string,(double[] Values,int Slots)>()` |
| 18 | `var` | `result` | `var result=new Dictionary<string,double[]>()` |
| 18 | `var` | `l` | `var l in world.Layers)` |
| 18 | `string` | `r` | `string r=l.ResourceId` |
| 18 | `var` | `old` | `var old=stocks[r]` |
| 18 | `var` | `av` | `var av=available[r]` |
| 18 | `var` | `add` | `var add=local[r]` |
| 18 | `var` | `p` | `var p=profiles[r]` |
| 18 | `var` | `ph` | `var ph=l.Physics` |
| 18 | `var` | `weights` | `var weights=new double[N]` |
| 18 | `var` | `outflow` | `var outflow=new double[N]` |
| 18 | `var` | `change` | `var change=new double[N]` |
| 18 | `int` | `slots` | `int slots=ph.Diagonals?4:2` |
| 18 | `var` | `raw` | `var raw=new double[checked(N*slots)]` |
| 18 | `var` | `sat` | `var sat=new double[N]` |
| 18 | `int` | `i` | `int i=0` |
| 18 | `Formula?` | `formula` | `Formula? formula=ph.Model==DiffusionModel.Custom?new Formula(ph.Formula!):null` |
| 18 | `double[]` | `args` | `double[] args=new double[12]` |
| 19 | `int` | `x` | `int x=i%world.Width+dx,y=i/world.Width+dy` |
| 20 | `int` | `i` | `int i=0` |
| 20 | `int` | `d` | `int d=0` |
| 20 | `int` | `j` | `int j=Neighbor(i,d)` |
| 20 | `double` | `diff` | `double diff=sat[i]-sat[j],ad=Math.Abs(diff)` |
| 20 | `int` | `donor` | `int donor=diff>0?i:j,receiver=diff>0?j:i` |
| 20 | `var` | `a` | `var a=p[donor]` |
| 20 | `var` | `b` | `var b=p[receiver]` |
| 20 | `int` | `sign` | `int sign=diff>0?1:-1` |
| 20 | `int` | `side1` | `int side1=donor+dx*sign,side2=donor+dy*sign*world.Width` |
| 20 | `double` | `k` | `double k=ph.Mobility*H(a.Permeability,b.Permeability)/(d>=2?2:1)*edges.GetValueOrDefault((donor,receiver,r),` |
| 20 | `double` | `h` | `double h=H(a.Capacity,b.Capacity)` |
| 20 | `double` | `c` | `double c=ph.Model switch` |
| 20 | `double` | `q` | `double q=g*diff*dt` |
| 21 | `int` | `i` | `int i=0` |
| 22 | `int` | `i` | `int i=0` |
| 22 | `int` | `d` | `int d=0` |
| 22 | `int` | `z` | `int z=i*slots+d` |
| 22 | `double` | `q` | `double q=raw[z]` |
| 22 | `int` | `j` | `int j=Neighbor(i,d)` |
| 23 | `int` | `i` | `int i=0` |
| 24 | `int` | `i` | `int i=0` |
| 24 | `int` | `d` | `int d=0` |
| 24 | `double` | `q` | `double q=raw[i*slots+d]` |
| 24 | `int` | `j` | `int j=Neighbor(i,d)` |
| 25 | `var` | `dest` | `var dest=new double[N]` |
| 25 | `int` | `i` | `int i=0` |
| 25 | `double` | `v` | `double v=av[i]+add[i]+change[i]` |
| 26 | `var` | `g` | `var g in groups)for(int i=0` |
| 26 | `int` | `i` | `int i=0` |
| 26 | `double` | `total` | `double total=g.ResourceIds.Sum(r=>result[r][i])` |
| 26 | `double` | `f` | `double f=g.Capacity/total` |
| 26 | `string` | `r` | `string r in g.ResourceIds)` |
| 26 | `double` | `v` | `double v=result[r][i]` |
| 27 | `var` | `nextBalances` | `var nextBalances=new Dictionary<string,ResourceBalance>()` |
| 27 | `var` | `b` | `var b=balances[r]` |
| 27 | `var` | `d` | `var d=delta[r]` |
| 27 | `var` | `nb` | `var nb=b with` |
| 27 | `double` | `sum` | `double sum=a.Sum()+stagedStorage.Where(x=>x.Key.Item2==r).Sum(x=>x.Value),expected=nb.Initial+nb.ExternalIn-nb` |
| 28 | `var` | `old` | `var old=stocks[r]` |
| 28 | `int` | `i` | `int i=0` |

</details>

### `Engine/Models/Resources/Core/StatePersistence.cs`
знімок, відновлення та fork Resource Core

Namespace: `Resources.Core`; SHA-256: `ccee1a03e766c3ca716837a87f4f59331a43b9c16c4971c537b65eedd28b2d0a`

```csharp
// L3
internal sealed partial class ResourceModel
// L5
public Snapshot CaptureState()
// L6
public static ResourceModel Restore(Snapshot snapshot)
// L7
public IResourceModel Fork()
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 6 | `var` | `s` | `var s=Copy(snapshot)` |
| 6 | `var` | `m` | `var m=new ResourceModel(s.Definition)` |
| 6 | `var` | `l` | `var l in s.Definition.Layers)` |
| 6 | `var` | `a` | `var a=s.Stocks[l.ResourceId]` |
| 6 | `var` | `v` | `var v in a)Nonneg(v,"Saved stock")` |
| 6 | `var` | `o` | `var o in s.Overrides)m.SetCellProperty(o.Cell,o.ResourceId,o.Property,o.Value)` |
| 6 | `var` | `d` | `var d in s.ObjectTypes)m.RegisterObjectType(d)` |
| 6 | `var` | `o` | `var o in s.Objects)m.CreateObject(o)` |
| 6 | `var` | `e` | `var e in s.Edges)m.SetEdge(e)` |
| 6 | `var` | `g` | `var g in s.InfluenceGroups)` |
| 6 | `int` | `i` | `int i=0` |
| 6 | `var` | `t` | `var t in s.Transfers??[])m.SetTransfer(t)` |
| 6 | `var` | `k` | `var k in s.DisabledGeneration??[])m.SetGenerationEnabled(k.Cell,k.ResourceId,false)` |
| 6 | `var` | `st` | `var st in s.Storage??[])` |
| 6 | `var` | `l` | `var l in s.Definition.Layers)Require(Math.Abs(m.GetSummary(l.ResourceId).Residual)<=1e-8*Math.Max(1,m.bala` |
| 6 | `var` | `modifier` | `var modifier in s.Modifiers)` |
| 6 | `int` | `cell` | `int cell in modifier.Cells)m.Cell(cell)` |
| 6 | `var` | `l` | `var l in m.world.Layers)m.ValidateEffective(l)` |

</details>

### `Engine/Models/Resources/Headless/Program.cs`
Точка входу / перевірки: див. реєстр файлів.

Namespace: `(top-level / global)`; SHA-256: `f177d47c5db6018bb9b276b723017bdfc578b45d3726e6e68bcc2441d314308a`

Top-level програма або декларації без модифікаторів; локальні оголошення нижче.

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 9 | `string` | `data` | `string data=Files.FindData(args.Length>0?args[0]:null),id=args.Length>1?args[1]:"Legacy"` |
| 10 | `double` | `hours` | `double hours=args.Length>2?double.Parse(args[2],CultureInfo.InvariantCulture):24` |
| 11 | `string` | `output` | `string output=args.Length>3?args[3]:"headless.csv"` |
| 12 | `var` | `e` | `var e=Files.Read<ExperimentPreset>(Files.PresetPath(data,"Experiments",id))` |
| 13 | `var` | `t` | `var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",e.TerrainPresetId))` |
| 14 | `var` | `p` | `var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",e.PhysicsPresetId))` |
| 15 | `var` | `o` | `var o=Files.Read<ObjectPreset>(Files.PresetPath(data,"Objects",e.ObjectPresetId))` |
| 16 | `var` | `map` | `var map=Enumerable.Repeat(e.FillTerrainId,checked(e.Width*e.Height)).ToArray()` |
| 17 | `IResourceModel` | `m` | `IResourceModel m=new ResourceModelFactory().Create(Files.CreateWorld(data,t,p,e.Width,e.Height,e.CellMeters,e.StepHo` |
| 18 | `var` | `d` | `var d in o.Types)m.RegisterObjectType(d)` |
| 19 | `var` | `g` | `var g in p.InfluenceGroups??[])m.AddInfluenceGroup(g)` |
| 20 | `var` | `clock` | `var clock=Stopwatch.StartNew()` |
| 21 | `var` | `writer` | `var writer=new StreamWriter(output)` |
| 22 | `var` | `r` | `var r in m.GetResources())` |
| 22 | `var` | `s` | `var s=m.GetSummary(r.Id)` |
| 22 | `var` | `b` | `var b=s.Balance` |
| 23 | `double` | `end` | `double end=m.Hour+hours` |
| 23 | `int` | `steps` | `int steps=0` |

</details>

### `Engine/Models/Resources/Lab/HistoryGraph.cs`
порівняння історій ресурсів A/B

Namespace: `ResourceLabNG`; SHA-256: `39ba747c98c8b29c2468132e1b36dbe2285f15e13cf5b2130f1cdef645f4781c`

```csharp
// L4
public partial class HistoryGraph : Control
// L6
public HistoryPoint[] A=[];
// L6
public HistoryPoint[] B=[];
// L7
public string Metric="Stock";
// L8
public override void _Ready()
// L9
private double Y(HistoryPoint p)
// L10
public override void _Draw()
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 6 | `HistoryPoint[]` | `A` | `HistoryPoint[] A=[]` |
| 6 | `HistoryPoint[]` | `B` | `HistoryPoint[] B=[]` |
| 7 | `string` | `Metric` | `string Metric="Stock"` |
| 10 | `var` | `all` | `var all=A.Concat(B).ToArray()` |
| 10 | `var` | `font` | `var font=ThemeDB.FallbackFont` |
| 10 | `float` | `left` | `float left=76,top=20,right=Math.Max(left+1,Size.X-18),bottom=Math.Max(top+1,Size.Y-35)` |
| 10 | `double` | `minX` | `double minX=all.Min(p=>p.Hour),maxX=all.Max(p=>p.Hour),minY=Math.Min(0,all.Min(Y)),maxY=all.Max(Y)` |
| 10 | `int` | `k` | `int k=0` |
| 10 | `float` | `y` | `float y=bottom-(bottom-top)*k/5` |
| 10 | `int` | `k` | `int k=0` |
| 10 | `float` | `x` | `float x=left+(right-left)*k/5` |
| 10 | `var` | `points` | `var points=s.Select(p=>new Vector2(left+(right-left)*(float)((p.Hour-minX)/(maxX-minX)),bottom-(bottom-top)*(f` |

</details>

### `Engine/Models/Resources/Lab/Main.cs`
головний контролер Resource Lab та редакторів

Namespace: `ResourceLabNG`; SHA-256: `54c431b824641f0d2d8811b462bfb9c04c77c82e996d15ef7659e6729c43f771`

```csharp
// L10
public partial class Main : Control
// L12
private sealed class Branch
// L14
public string Id=Guid.NewGuid().ToString("N"), Name="Експеримент";
// L15
public string? ParentId;
// L15
public double? ForkHour;
// L16
public required IResourceModel Model;
// L17
public List<HistoryPoint> History=[];
// L18
public long LastEvent;
// L20
private readonly IResourceModelFactory factory=new ResourceModelFactory();
// L21
private string data="";
// L22
private TerrainPreset terrain=null!;
// L22
private PhysicsPreset physics=null!;
// L22
private ObjectPreset objectPreset=null!;
// L23
private TerrainType[] catalog=[];
// L23
private ResourceType[] resourceCatalog=[];
// L24
private readonly List<ObjectState> setupObjects=new();
// L25
private VBoxContainer? objectPalette,terrainLegend;
// L26
private Control? mapEditorDock;
// L27
private Button? setupStart;
// L28
private string? selectedSetupObject;
// L29
private readonly Stack<ObjectState[]> objectUndo=new(), objectRedo=new();
// L30
private string[] setupMap=[];
// L30
private int mapW,mapH;
// L31
private bool ready, running, synchronizing;
// L31
private int active,selectedCell=-1;
// L32
private readonly Branch?[] branch=new Branch?[2];
// L33
private readonly MapCanvas[] maps=new MapCanvas[2];
// L34
private readonly VBoxContainer[] mapPanels=new VBoxContainer[2];
// L35
private readonly Label[] mapHeaders=new Label[2];
// L36
private VBoxContainer root=null!,inspector=null!;
// L36
private TabContainer workspaces=null!;
// L37
private Label status=null!,clock=null!,balance=null!,inspectText=null!,objectText=null!,inspectDetails=null!;
// L38
private RichTextLabel eventText=null!;
// L39
private MapCanvas setupCanvas=null!;
// L40
private OptionButton terrainChoice=null!,physicsChoice=null!,objectChoice=null!,paintChoice=null!,resourceChoice=null!,metricChoice=null!,speedChoice=null!;
// L41
private SpinBox width=null!,height=null!,cellMeters=null!,stepHours=null!,seed=null!,brush=null!,heatMax=null!,amount=null!;
// L42
private CheckButton linkedTime=null!,linkedCamera=null!,difference=null!,flowOverlay=null!;
// L43
private OptionButton viewMode=null!;
// L44
private LineEdit setupName=null!;
// L45
private Button runButton=null!;
// L46
private HistoryGraph graph=null!;
// L47
private double accumulator,displayTimer;
// L48
private Control welcome=null!, setupDock=null!, simulationDock=null!, advancedView=null!, setupAdvanced=null!;
// L49
private HBoxContainer menuBar=null!;
// L50
private OptionButton landscapeChoice=null!;
// L51
private Label worldSize=null!;
// L53
private const long MaxArrayCells = int.MaxValue / 4;
// L55
private string? SelectedResource
// L56
private Branch Active
// L57
private IResourceModel Model
// L58
private static readonly Color Muted=new("#A9B9C9");
// L60
public override void _Ready()
// L81
private Theme MakeTheme()
// L82
private void LoadCatalog()
// L83
private void Status(string s)
// L84
private void Guard(Action action)
// L85
private static Label Text(string s,int size=15)
// L86
private Button Btn(Container p,string title,Action action,string hint="")
// L87
private static void Sep(Container p)
// L88
private static HBoxContainer Row(Container p)
// L89
private static VBoxContainer Col(Container p,bool expand=false)
// L90
private static ScrollContainer Scroll(Container p)
// L91
private static SpinBox Num(Container p,double v,double min=0,double max=1e9,double step=.01)
// L92
private static LineEdit Edit(Container p,string value="",string placeholder="")
// L93
private static CheckButton Check(Container p,string text,bool value)
// L94
private static OptionButton Opt(Container p)
// L95
private static string Id(OptionButton o)
// L96
private static void Choices(OptionButton o,IEnumerable<(string id,string label)> entries,string? chosen=null)
// L97
private static T EnumId<T>(OptionButton o) where T:struct,Enum
// L98
private static (string,string)[] EnumChoices<T>() where T:struct,Enum
// L99
private static string F(double x)
// L100
private void Menu(Container p,string title,params (string,Action)[] items)
// L101
private void BuildMenus()
// L102
private void BuildWelcome()
// L113
private void ShowWelcome()
// L114
private void ShowWorkspace(int tab)
// L115
private void BuildSetup()
// L166
private void RefreshTerrainLegend()
// L167
private void RefreshObjectPalette()
// L168
private void RefreshSetupObjects()
// L169
private void ClearSetupObjects()
// L170
private void RememberObjects()
// L171
private void PlaceSetupObject(string type,int cell)
// L172
private void MoveSetupObject(string id,int cell)
// L173
private void DeleteSetupObject()
// L174
private void UndoObjects(bool redo)
// L175
public override void _UnhandledKeyInput(InputEvent ev)
// L176
private void UpdateWorldSize()
// L177
private void ReloadLandscapes(string? selected=null)
// L178
private void GenerateSelectedLandscape()
// L179
private void LoadPresetChoices()
// L180
private void LoadTerrain(string id)
// L181
private void RefreshPaintChoices()
// L182
private TerrainType[] ActiveTerrains()
// L183
private void FillMap()
// L184
private static void CheckMapSize(int w,int h)
// L185
private void RefreshSetupMap()
// L186
private void Paint(int i)
// L187
private void StartWorld()
// L188
private Window Dialog(string title,Action<VBoxContainer,Window> build,int w=700,int h=540)
// L189
private void LoadExperimentDialog()
// L190
private void GenerateDialog()
// L191
private void PickFile(bool save,string filter,Action<string> chosen,string? filename=null)
// L192
private void ImportPng()
// L193
private void ExportPng()
// L194
private bool InSimulation
// L195
private LayerDefinition[] DraftLayers()
// L196
private TerrainType[] EditTerrains()
// L197
private ResourceType[] EditResources()
// L198
private void ApplyDraft(LayerDefinition[] ls)
// L199
private void DefinitionEditor(bool resource)
// L200
private static readonly string[] ProfileHints=[ "Номінальна ємність, одиниці ресурсу. Визначає насиченість; не є жорстким лімітом запасу.", "Проникність: множник потоку між комірками. 0 блокує обмін; більше значення прискорює потік.", "Природне відновлення, одиниць за модельну годину. У насичуваній моделі це максимум при порожній комірці.", "Абсолютне поглинання, одиниць за годину. 0 вимикає.", "Пропорційні втрати, частка за годину. 0,01 означає приблизно 1% за годину; точний результат залежить від кроку.", "Множник потоку на схід. 1 — без поправки; 0 — блокування.", "Множник потоку на захід. 1 — без поправки; 0 — блокування.", "Множник потоку на північ. 1 — без поправки; 0 — блокування.", "Множник потоку на південь. 1 — без поправки; 0 — блокування.", "Мінімальний недифундуючий запас. 0 вимикає захист. Не забороняє локальне споживання.", "Запас при створенні нового світу. Редагування не змінює поточні запаси."];
// L212
private static readonly string[] ProfileLabels=["Ємність","Проникн.","Генерація/год","Поглин./год","Псування/год","Схід","Захід","Північ","Південь","Поріг","Початк. запас"];
// L213
private static double[] Values(CellProfile p)
// L214
private static CellProfile FromValues(double[] a)
// L215
private void TerrainEditor()
// L216
private void PhysicsEditor()
// L217
private void ObjectEditor()
// L218
private void SavePresetDialog()
// L219
private void ApplyPresetDialog()
// L220
private void BuildSimulation()
// L222
private void BuildAnalysis()
// L223
private void UpdateRunButton()
// L224
private void Record(Branch b)
// L225
private void Tick()
// L226
public override void _Process(double delta)
// L227
private void RefreshChoices()
// L228
private void RefreshHeaders()
// L229
private void Refresh()
// L230
private void RefreshInspector()
// L231
private void RefreshGraph()
// L232
private string CurrentResource()
// L233
private int CurrentCell()
// L234
private void StockAction(int mode)
// L235
private void GenerationGateDialog()
// L236
private void CellTypeDialog()
// L237
private void CellOverrideDialog()
// L238
private void ModifierDialog()
// L239
private void PlaceObject()
// L240
private void ObjectControl()
// L241
private void TransferDialog()
// L242
private void InfluenceDialog()
// L243
private void ThresholdDialog()
// L244
private string SavePath(string id)
// L245
private void SaveBranch(Branch b)
// L246
private void ForkBranch()
// L247
private void RenameBranch()
// L248
private void BranchLibrary()
// L249
private void ExportCsv()
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 14 | `string` | `Id` | `string Id=Guid.NewGuid().ToString("N"), Name="Експеримент"` |
| 21 | `string` | `data` | `string data=""` |
| 22 | `TerrainPreset` | `terrain` | `TerrainPreset terrain=null!` |
| 22 | `PhysicsPreset` | `physics` | `PhysicsPreset physics=null!` |
| 22 | `ObjectPreset` | `objectPreset` | `ObjectPreset objectPreset=null!` |
| 23 | `TerrainType[]` | `catalog` | `TerrainType[] catalog=[]` |
| 23 | `ResourceType[]` | `resourceCatalog` | `ResourceType[] resourceCatalog=[]` |
| 30 | `string[]` | `setupMap` | `string[] setupMap=[]` |
| 33 | `MapCanvas[]` | `maps` | `MapCanvas[] maps=new MapCanvas[2]` |
| 34 | `VBoxContainer[]` | `mapPanels` | `VBoxContainer[] mapPanels=new VBoxContainer[2]` |
| 35 | `Label[]` | `mapHeaders` | `Label[] mapHeaders=new Label[2]` |
| 53 | `long` | `MaxArrayCells` | `long MaxArrayCells = int.MaxValue / 4` |
| 55 | `string?` | `SelectedResource` | `string? SelectedResource=>resourceChoice!=null&&resourceChoice.ItemCount>0&&resourceChoice.Selected>=0?Id(resourceChoice):nu` |
| 57 | `IResourceModel` | `Model` | `IResourceModel Model=>Active.Model` |
| 58 | `Color` | `Muted` | `Color Muted=new("#A9B9C9")` |
| 64 | `var` | `requested` | `var requested=System.Environment.GetEnvironmentVariable("RESOURCELAB_DATA")` |
| 66 | `var` | `beside` | `var beside=Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!,"Data")` |
| 66 | `var` | `source` | `var source=ProjectSettings.GlobalizePath("res://../Data")` |
| 81 | `var` | `t` | `var t=new Theme` |
| 81 | `var` | `bg` | `var bg=new StyleBoxFlat` |
| 81 | `var` | `hover` | `var hover=(StyleBoxFlat)bg.Duplicate()` |
| 81 | `var` | `pressed` | `var pressed=(StyleBoxFlat)bg.Duplicate()` |
| 84 | `var` | `d` | `var d=new AcceptDialog` |
| 85 | `int` | `size` | `int size=15)` |
| 85 | `var` | `l` | `var l=new Label` |
| 86 | `string` | `hint` | `string hint="")` |
| 86 | `var` | `b` | `var b=new Button` |
| 88 | `var` | `h` | `var h=new HBoxContainer()` |
| 89 | `bool` | `expand` | `bool expand=false)` |
| 89 | `var` | `v` | `var v=new VBoxContainer()` |
| 90 | `var` | `s` | `var s=new ScrollContainer` |
| 91 | `double` | `min` | `double min=0,double max=1e9,double step=.01)` |
| 91 | `double` | `max` | `double max=1e9,double step=.01)` |
| 91 | `double` | `step` | `double step=.01)` |
| 91 | `var` | `b` | `var b=new SpinBox` |
| 92 | `string` | `value` | `string value="",string placeholder="")` |
| 92 | `string` | `placeholder` | `string placeholder="")` |
| 92 | `var` | `l` | `var l=new LineEdit` |
| 93 | `var` | `c` | `var c=new CheckButton` |
| 94 | `var` | `o` | `var o=new OptionButton` |
| 96 | `string?` | `chosen` | `string? chosen=null)` |
| 96 | `int` | `i` | `int i=0,sel=-1` |
| 100 | `var` | `m` | `var m=new MenuButton` |
| 100 | `var` | `pop` | `var pop=m.GetPopup()` |
| 100 | `int` | `i` | `int i=0` |
| 101 | `var` | `menu` | `var menu=Row(root)` |
| 103 | `var` | `outer` | `var outer=Col(root,true)` |
| 104 | `var` | `center` | `var center=new CenterContainer` |
| 105 | `var` | `body` | `var body=Col(center)` |
| 116 | `var` | `layout` | `var layout=new HSplitContainer` |
| 117 | `var` | `left` | `var left=new VBoxContainer` |
| 118 | `var` | `sc` | `var sc=Scroll(left)` |
| 118 | `var` | `form` | `var form=Col(sc,true)` |
| 124 | `var` | `row` | `var row=Row(form)` |
| 129 | `var` | `adv` | `var adv=Col(form)` |
| 140 | `var` | `right` | `var right=Col(layout,true)` |
| 140 | `var` | `bar` | `var bar=Row(right)` |
| 149 | `var` | `editSplit` | `var editSplit=new HSplitContainer` |
| 151 | `var` | `dock` | `var dock=new VBoxContainer` |
| 152 | `var` | `ds` | `var ds=Scroll(dock)` |
| 152 | `var` | `palette` | `var palette=Col(ds,true)` |
| 155 | `var` | `legend` | `var legend=Col(palette)` |
| 156 | `var` | `oh` | `var oh=Row(palette)` |
| 161 | `var` | `o` | `var o=setupObjects.First(x=>x.Id==id)` |
| 166 | `var` | `t` | `var t in ActiveTerrains())` |
| 166 | `var` | `row` | `var row=Row(terrainLegend)` |
| 166 | `int` | `i` | `int i=0` |
| 167 | `var` | `t` | `var t in objectPreset.Types)` |
| 167 | `var` | `b` | `var b=new ObjectPaletteButton` |
| 171 | `var` | `obj` | `var obj=new ObjectState("obj_"+Guid.NewGuid().ToString("N")[..12],type,cell)` |
| 172 | `int` | `i` | `int i=setupObjects.FindIndex(o=>o.Id==id)` |
| 173 | `int` | `i` | `int i=setupObjects.FindIndex(o=>o.Id==selectedSetupObject)` |
| 174 | `var` | `from` | `var from=redo?objectRedo:objectUndo` |
| 174 | `var` | `to` | `var to=redo?objectUndo:objectRedo` |
| 177 | `string?` | `selected` | `string? selected=null)` |
| 178 | `var` | `preset` | `var preset=RFiles.Read<LandscapePreset>(RFiles.PresetPath(data,"Landscapes",Id(landscapeChoice)))` |
| 178 | `int` | `w` | `int w=(int)width.Value,h=(int)height.Value` |
| 178 | `var` | `rules` | `var rules=preset.Rules.Where(r=>terrain.TerrainIds.Contains(r.TerrainId)).ToArray()` |
| 178 | `var` | `generated` | `var generated=MapGenerator.GenerateLandscape(w,h,(int)seed.Value,preset with` |
| 181 | `string?` | `prior` | `string? prior=paintChoice.ItemCount>0?Id(paintChoice):null` |
| 184 | `long` | `n` | `long n=(long)w*h` |
| 184 | `long` | `available` | `long available=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes` |
| 186 | `int` | `r` | `int r=(int)brush.Value/2` |
| 186 | `int` | `y` | `int y=Math.Max(0,i/mapW-r)` |
| 186 | `int` | `x` | `int x=Math.Max(0,i%mapW-r)` |
| 187 | `var` | `def` | `var def=RFiles.CreateWorld(data,terrain,physics,mapW,mapH,cellMeters.Value,stepHours.Value,setupMap)` |
| 187 | `var` | `m` | `var m=factory.Create(def)` |
| 187 | `var` | `d` | `var d in objectPreset.Types)m.RegisterObjectType(d)` |
| 187 | `var` | `o` | `var o in setupObjects)m.CreateObject(o)` |
| 187 | `var` | `g` | `var g in physics.InfluenceGroups??[])m.AddInfluenceGroup(g)` |
| 188 | `int` | `w` | `int w=700,int h=540)` |
| 188 | `int` | `h` | `int h=540)` |
| 188 | `var` | `dialog` | `var dialog=new Window` |
| 188 | `var` | `v` | `var v=new VBoxContainer()` |
| 189 | `var` | `sel` | `var sel=Opt(v)` |
| 189 | `var` | `e` | `var e=RFiles.Read<ExperimentPreset>(RFiles.PresetPath(data,"Experiments",Id(sel)))` |
| 190 | `var` | `sizeRow` | `var sizeRow=Row(v)` |
| 190 | `var` | `cluster` | `var cluster=Num(sizeRow,12,1,1000,1)` |
| 190 | `var` | `scroll` | `var scroll=Scroll(v)` |
| 190 | `var` | `g` | `var g=new GridContainer` |
| 190 | `var` | `h` | `var h in new[]` |
| 190 | `var` | `edits` | `var edits=new List<(string,SpinBox,SpinBox)>()` |
| 190 | `var` | `t` | `var t in ActiveTerrains())` |
| 190 | `var` | `presetName` | `var presetName=Edit(v,"Мій ландшафт")` |
| 190 | `var` | `id` | `var id="land_"+Guid.NewGuid().ToString("N")[..8]` |
| 191 | `string?` | `filename` | `string? filename=null)` |
| 191 | `var` | `d` | `var d=new FileDialog` |
| 192 | `var` | `img` | `var img=Image.LoadFromFile(path)` |
| 192 | `var` | `rgba` | `var rgba=img.GetData()` |
| 192 | `var` | `result` | `var result=MapGenerator.DecodeRgb(img.GetData(),ActiveTerrains(),img.GetWidth(),img.GetHeight())` |
| 193 | `bool` | `sim` | `bool sim=workspaces.CurrentTab!=0&&branch[0]!=null` |
| 193 | `var` | `w` | `var w=sim?Model.Width:mapW` |
| 193 | `var` | `h` | `var h=sim?Model.Height:mapH` |
| 193 | `var` | `types` | `var types=sim?Model.GetTerrainIds():setupMap` |
| 193 | `var` | `t` | `var t=sim?Model.GetTerrains():ActiveTerrains()` |
| 193 | `var` | `img` | `var img=Image.CreateFromData(w,h,false,Image.Format.Rgb8,MapGenerator.EncodeRgb(types,t))` |
| 194 | `bool` | `InSimulation` | `bool InSimulation=>workspaces.CurrentTab!=0&&branch[0]!=null` |
| 199 | `var` | `id` | `var id=Edit(v)` |
| 199 | `var` | `name` | `var name=Edit(v)` |
| 199 | `var` | `color` | `var color=Edit(v,"#A0A0A0")` |
| 199 | `string` | `key` | `string key=RFiles.SafeName(id.Text.Trim()),c=color.Text.Trim().ToUpperInvariant()` |
| 199 | `var` | `item` | `var item=new ResourceType(key,name.Text,unit!.Text,c)` |
| 199 | `var` | `all` | `var all=resourceCatalog.Append(item).ToArray()` |
| 199 | `string` | `from` | `string from=Id(template!)` |
| 199 | `var` | `all` | `var all=catalog.Append(new TerrainType(key,name.Text,c)).ToArray()` |
| 200 | `string[]` | `ProfileHints` | `string[] ProfileHints=[` |
| 212 | `string[]` | `ProfileLabels` | `string[] ProfileLabels=["Ємність","Проникн.","Генерація/год","Поглин./год","Псування/год","Схід","Захід","Північ","Південь` |
| 215 | `var` | `ls` | `var ls=DraftLayers()` |
| 215 | `var` | `ts` | `var ts=EditTerrains()` |
| 215 | `var` | `rs` | `var rs=EditResources()` |
| 215 | `var` | `choice` | `var choice=Opt(v)` |
| 215 | `var` | `sc` | `var sc=Scroll(v)` |
| 215 | `var` | `directions` | `var directions=Check(v,"Показати напрямлені коефіцієнти",false)` |
| 215 | `var` | `table` | `var table=new GridContainer` |
| 215 | `int[]` | `visible` | `int[] visible=directions.ButtonPressed?Enumerable.Range(0,11).ToArray():[0,1,2,3,4,9,10]` |
| 215 | `int` | `j` | `int j in visible)` |
| 215 | `var` | `header` | `var header=Text(ProfileLabels[j],13)` |
| 215 | `string` | `id` | `string id=Id(choice)` |
| 215 | `var` | `r` | `var r in rs)` |
| 215 | `var` | `l` | `var l=ls.Single(l=>l.ResourceId==r.Id)` |
| 215 | `var` | `values` | `var values=Values(l.TerrainProfiles[id])` |
| 215 | `int` | `j` | `int j in visible)` |
| 215 | `int` | `k` | `int k=j` |
| 215 | `var` | `e` | `var e=Num(table,values[j],j==0?1e-6:0,1e9,j is 2 or 3 or 4?0.000001:0.001)` |
| 215 | `var` | `row` | `var row=Row(v)` |
| 216 | `var` | `ls` | `var ls=DraftLayers()` |
| 216 | `var` | `rs` | `var rs=EditResources()` |
| 216 | `var` | `select` | `var select=Opt(v)` |
| 216 | `var` | `sc` | `var sc=Scroll(v)` |
| 216 | `var` | `content` | `var content=Col(sc,true)` |
| 216 | `int` | `index` | `int index=Array.FindIndex(ls,l=>l.ResourceId==Id(select))` |
| 216 | `var` | `p` | `var p=ls[index].Physics` |
| 216 | `var` | `c` | `var c=Check(content,text,value)` |
| 216 | `var` | `m` | `var m=Opt(content)` |
| 216 | `var` | `g` | `var g=Opt(content)` |
| 216 | `var` | `r` | `var r=Row(content)` |
| 216 | `var` | `mobility` | `var mobility=Num(r,p.Mobility,0,1e6,.000001)` |
| 216 | `var` | `alpha` | `var alpha=Num(r,p.Alpha,.00001,100,.01)` |
| 216 | `var` | `beta` | `var beta=Num(r,p.Beta,0,1,.01)` |
| 216 | `var` | `f` | `var f=Edit(content,p.Formula??"k * h * pow(ds, alpha)")` |
| 217 | `var` | `rs` | `var rs=EditResources()` |
| 217 | `var` | `defs` | `var defs=(InSimulation?Model.GetObjectTypes():objectPreset.Types).ToDictionary(o=>o.Id)` |
| 217 | `var` | `selector` | `var selector=Opt(v)` |
| 217 | `string?` | `sel` | `string? sel=null)=>Choices(selector,new[]` |
| 217 | `var` | `editor` | `var editor=Col(v,true)` |
| 217 | `string` | `selected` | `string selected=Id(selector)` |
| 217 | `var` | `row` | `var row=Row(editor)` |
| 217 | `var` | `id` | `var id=Edit(row,def?.Id??"object_new")` |
| 217 | `var` | `name` | `var name=Edit(row,def?.Name??"Новий об’єкт")` |
| 217 | `var` | `sc` | `var sc=Scroll(editor)` |
| 217 | `var` | `table` | `var table=new GridContainer` |
| 217 | `var` | `s` | `var s in new[]` |
| 217 | `var` | `values` | `var values=new Dictionary<string,SpinBox[]>()` |
| 217 | `var` | `r` | `var r in rs)` |
| 217 | `var` | `storage` | `var storage=(def?.Storage??[]).FirstOrDefault(s=>s.ResourceId==r.Id)` |
| 217 | `var` | `buttons` | `var buttons=Row(editor)` |
| 217 | `var` | `key` | `var key=RFiles.SafeName(id.Text.Trim())` |
| 217 | `var` | `inputs` | `var inputs=values.Where(x=>x.Value[0].Value>0).Select(x=>new Quantity(x.Key,x.Value[0].Value)).ToArray()` |
| 217 | `var` | `outputs` | `var outputs=values.Where(x=>x.Value[1].Value>0).Select(x=>new Quantity(x.Key,x.Value[1].Value)).ToArray()` |
| 217 | `var` | `stores` | `var stores=values.Where(x=>x.Value[2].Value>0).Select(x=>new StoragePort(x.Key,x.Value[2].Value,x.Value[3].Val` |
| 217 | `var` | `next` | `var next=new ObjectDefinition(key,name.Text,inputs,outputs,stores)` |
| 217 | `var` | `copy` | `var copy=new Dictionary<string,ObjectDefinition>(defs)` |
| 217 | `var` | `copy` | `var copy=new Dictionary<string,ObjectDefinition>(defs)` |
| 218 | `var` | `id` | `var id=Edit(v,"custom_01")` |
| 218 | `var` | `name` | `var name=Edit(v,"Власний набір")` |
| 218 | `var` | `t` | `var t=Check(v,"Характеристики комірок",true)` |
| 218 | `var` | `p` | `var p=Check(v,"Математична фізика та групи впливів",true)` |
| 218 | `var` | `o` | `var o=Check(v,"Визначення об’єктів",true)` |
| 218 | `var` | `ex` | `var ex=Check(v,"Налаштування нового експерименту",false)` |
| 218 | `var` | `overwrite` | `var overwrite=Check(v,"Явно дозволити перезапис власних файлів",false)` |
| 218 | `string` | `key` | `string key=RFiles.SafeName(id.Text.Trim())` |
| 218 | `var` | `n` | `var n=name.Text.Trim()` |
| 218 | `var` | `cats` | `var cats=new List<string>()` |
| 218 | `var` | `w` | `var w=InSimulation?Model.Width:mapW` |
| 218 | `var` | `h` | `var h=InSimulation?Model.Height:mapH` |
| 218 | `var` | `meters` | `var meters=InSimulation?Model.CaptureState().Definition.CellMeters:cellMeters.Value` |
| 218 | `var` | `step` | `var step=InSimulation?Model.StepHours:stepHours.Value` |
| 218 | `string` | `fill` | `string fill=InSimulation?Model.GetTerrainIds()[0]:setupMap[0]` |
| 219 | `var` | `t` | `var t=Opt(v)` |
| 219 | `var` | `p` | `var p=Opt(v)` |
| 219 | `var` | `o` | `var o=Opt(v)` |
| 219 | `var` | `common` | `var common=Check(v,"Явно застосувати тільки спільні ID, інші залишити",false)` |
| 219 | `var` | `ls` | `var ls=DraftLayers()` |
| 219 | `var` | `next` | `var next=RFiles.Read<TerrainPreset>(RFiles.PresetPath(data,"Terrain",Id(t)))` |
| 219 | `var` | `l` | `var l in ls)if(next.Profiles.TryGetValue(l.ResourceId,out var profiles))foreach(var id in l.TerrainProfile` |
| 219 | `var` | `id` | `var id in l.TerrainProfiles.Keys.ToArray())if(profiles.TryGetValue(id,out var value))l.TerrainProfiles[id]=` |
| 219 | `var` | `next` | `var next=RFiles.Read<PhysicsPreset>(RFiles.PresetPath(data,"Physics",Id(p)))` |
| 219 | `int` | `i` | `int i=0` |
| 219 | `var` | `trial` | `var trial=Model.Fork()` |
| 220 | `var` | `sim` | `var sim=new VBoxContainer` |
| 220 | `var` | `bar` | `var bar=Row(sim)` |
| 220 | `var` | `view` | `var view=Row(sim)` |
| 220 | `var` | `extra` | `var extra=Row(sim)` |
| 220 | `var` | `m` | `var m in maps)m.ResetCamera()` |
| 220 | `var` | `split` | `var split=new HSplitContainer` |
| 220 | `var` | `views` | `var views=new HSplitContainer` |
| 220 | `int` | `i` | `int i=0` |
| 220 | `int` | `k` | `int k=i` |
| 221 | `var` | `dock` | `var dock=new VBoxContainer` |
| 221 | `var` | `dtabs` | `var dtabs=new TabContainer` |
| 221 | `var` | `cellDock` | `var cellDock=new VBoxContainer` |
| 221 | `var` | `r` | `var r=Row(cellDock)` |
| 221 | `var` | `detailDock` | `var detailDock=new VBoxContainer` |
| 221 | `var` | `detailScroll` | `var detailScroll=Scroll(detailDock)` |
| 221 | `var` | `objDock` | `var objDock=new VBoxContainer` |
| 221 | `var` | `evDock` | `var evDock=new VBoxContainer` |
| 222 | `var` | `analysis` | `var analysis=new VBoxContainer` |
| 222 | `var` | `bar` | `var bar=Row(analysis)` |
| 224 | `var` | `r` | `var r in b.Model.GetResources())` |
| 224 | `var` | `s` | `var s=b.Model.GetSummary(r.Id)` |
| 224 | `var` | `v` | `var v=s.Balance` |
| 225 | `var` | `a` | `var a=Active` |
| 225 | `var` | `m` | `var m=a.Model` |
| 225 | `var` | `x` | `var x=branch[0]!.Model` |
| 225 | `var` | `y` | `var y=branch[1]!.Model` |
| 225 | `double` | `target` | `double target=Math.Min(x.NextUpdateHour,y.NextUpdateHour)` |
| 226 | `var` | `watch` | `var watch=System.Diagnostics.Stopwatch.StartNew()` |
| 227 | `var` | `old` | `var old=SelectedResource` |
| 227 | `var` | `rs` | `var rs=branch[0]!.Model.GetResources().Concat(branch[1]?.Model.GetResources()??[]).GroupBy(r=>r.Id).Select` |
| 228 | `int` | `i` | `int i=0` |
| 228 | `var` | `b` | `var b=branch[i]` |
| 229 | `string?` | `r` | `string? r=SelectedResource` |
| 229 | `int` | `i` | `int i=0` |
| 229 | `var` | `b` | `var b=branch[i]` |
| 229 | `var` | `m` | `var m=b.Model` |
| 229 | `var` | `has` | `var has=m.GetResources().Any(x=>x.Id==r)` |
| 229 | `bool` | `diff` | `bool diff=false` |
| 229 | `var` | `a` | `var a=branch[0]!.Model` |
| 229 | `var` | `av` | `var av=a.GetStocks(r)` |
| 229 | `int` | `j` | `int j=0` |
| 229 | `var` | `vals` | `var vals=group.ResourceIds.ToDictionary(id=>id,id=>m.GetStocks(id))` |
| 229 | `var` | `summaries` | `var summaries=branch.Where(b=>b!=null&&b.Model.GetResources().Any(x=>x.Id==r)).Select(b=>` |
| 229 | `var` | `s` | `var s=b!.Model.GetSummary(r)` |
| 230 | `var` | `m` | `var m=Model` |
| 230 | `var` | `c` | `var c=m.GetCell(selectedCell,r)` |
| 230 | `var` | `t` | `var t=m.GetTerrains().Single(t=>t.Id==c.TerrainId)` |
| 230 | `var` | `objs` | `var objs=m.GetObjects().Where(o=>o.Cell==selectedCell).ToArray()` |
| 230 | `var` | `log` | `var log=m.ReadEvents(0).TakeLast(50)` |
| 232 | `var` | `r` | `var r=SelectedResource??throw new ArgumentException("Не вибрано ресурс")` |
| 234 | `int` | `i` | `int i=CurrentCell()` |
| 234 | `string` | `r` | `string r=CurrentResource()` |
| 235 | `int` | `cell` | `int cell=CurrentCell()` |
| 235 | `string` | `r` | `string r=CurrentResource()` |
| 236 | `int` | `cell` | `int cell=CurrentCell()` |
| 236 | `var` | `select` | `var select=Opt(v)` |
| 237 | `int` | `cell` | `int cell=CurrentCell()` |
| 237 | `string` | `r` | `string r=CurrentResource()` |
| 237 | `var` | `select` | `var select=Opt(v)` |
| 237 | `var` | `value` | `var value=Num(v,Model.GetCell(cell,r).Effective.Capacity,0,1e12,.000001)` |
| 238 | `var` | `m` | `var m=Model` |
| 238 | `string` | `resource` | `string resource=CurrentResource()` |
| 238 | `var` | `grid` | `var grid=new GridContainer` |
| 238 | `var` | `id` | `var id=Edit(grid,"mod_"+Guid.NewGuid().ToString("N")[..8])` |
| 238 | `var` | `r` | `var r=Opt(grid)` |
| 238 | `var` | `prop` | `var prop=Opt(grid)` |
| 238 | `var` | `op` | `var op=Opt(grid)` |
| 238 | `var` | `val` | `var val=Num(grid,.5,-1e9,1e9,.000001)` |
| 238 | `var` | `start` | `var start=Num(grid,m.Hour,m.Hour,1e12,1.0/60)` |
| 238 | `var` | `duration` | `var duration=Num(grid,24,0,1e9,1.0/60)` |
| 238 | `var` | `priority` | `var priority=Num(grid,0,-100000,100000,1)` |
| 238 | `var` | `target` | `var target=Opt(grid)` |
| 238 | `var` | `a` | `var a=Row(grid)` |
| 238 | `var` | `x0` | `var x0=Num(a,Math.Max(0,selectedCell%m.Width),0,m.Width-1,1)` |
| 238 | `var` | `y0` | `var y0=Num(a,Math.Max(0,selectedCell/m.Width),0,m.Height-1,1)` |
| 238 | `var` | `b` | `var b=Row(grid)` |
| 238 | `var` | `x1` | `var x1=Num(b,x0.Value,0,m.Width-1,1)` |
| 238 | `var` | `y1` | `var y1=Num(b,y0.Value,0,m.Height-1,1)` |
| 238 | `var` | `list` | `var list=Opt(v)` |
| 239 | `int` | `cell` | `int cell=CurrentCell()` |
| 239 | `var` | `m` | `var m=Model` |
| 239 | `var` | `choice` | `var choice=Opt(v)` |
| 239 | `var` | `id` | `var id=Edit(v,"obj_"+Guid.NewGuid().ToString("N")[..8])` |
| 240 | `int` | `cell` | `int cell=CurrentCell()` |
| 240 | `var` | `m` | `var m=Model` |
| 240 | `var` | `opt` | `var opt=Opt(v)` |
| 240 | `var` | `efficiency` | `var efficiency=Num(v,1,0,1000,.01)` |
| 240 | `var` | `row` | `var row=Row(v)` |
| 240 | `var` | `r` | `var r=Opt(v)` |
| 240 | `var` | `a` | `var a=Num(v,10,0,1e12,.001)` |
| 240 | `var` | `stockLabel` | `var stockLabel=Text("Ізольований запас: —")` |
| 240 | `var` | `b` | `var b=Row(v)` |
| 241 | `var` | `m` | `var m=Model` |
| 241 | `int` | `cell` | `int cell=CurrentCell()` |
| 241 | `string` | `r` | `string r=CurrentResource()` |
| 241 | `var` | `row` | `var row=Row(v)` |
| 241 | `var` | `x` | `var x=Num(row,Math.Min(m.Width-1,cell%m.Width+1),0,m.Width-1,1)` |
| 241 | `var` | `y` | `var y=Num(row,cell/m.Width,0,m.Height-1,1)` |
| 241 | `var` | `a` | `var a=Num(v,10,0,1e12,.001)` |
| 241 | `var` | `id` | `var id=Edit(v,"transfer_"+Guid.NewGuid().ToString("N")[..8])` |
| 241 | `var` | `both` | `var both=Check(v,"Змінити обидва напрямки зв’язку",true)` |
| 242 | `var` | `m` | `var m=Model` |
| 242 | `var` | `id` | `var id=Edit(v,"influence_"+Guid.NewGuid().ToString("N")[..8])` |
| 242 | `var` | `cap` | `var cap=Num(v,100,1e-6,1e12,.01)` |
| 242 | `var` | `checks` | `var checks=m.GetResources().Select(r=>(r.Id,Check(v,r.Name,false))).ToArray()` |
| 242 | `var` | `existing` | `var existing=Opt(v)` |
| 243 | `string` | `r` | `string r=CurrentResource()` |
| 243 | `var` | `t` | `var t=Num(v,.1,0,1e12,.000001)` |
| 246 | `var` | `origin` | `var origin=Active` |
| 246 | `var` | `copy` | `var copy=origin.Model.Fork()` |
| 246 | `var` | `fork` | `var fork=new Branch` |
| 246 | `int` | `target` | `int target=1-active` |
| 247 | `var` | `b` | `var b=Active` |
| 247 | `var` | `name` | `var name=Edit(v,b.Name)` |
| 248 | `string` | `dir` | `string dir=Path.Combine(data,"Saves")` |
| 248 | `var` | `saved` | `var saved=new Dictionary<string,SaveFile>()` |
| 248 | `string` | `f` | `string f in Directory.GetFiles(dir,"*.json"))` |
| 248 | `var` | `s` | `var s=RFiles.ReadSave(f)` |
| 248 | `var` | `tree` | `var tree=new Tree` |
| 248 | `var` | `rootItem` | `var rootItem=tree.CreateItem()` |
| 248 | `var` | `items` | `var items=new Dictionary<string,TreeItem>()` |
| 248 | `var` | `pending` | `var pending=saved.Values.OrderBy(s=>s.ForkHour??0).ThenBy(s=>s.Name).ToList()` |
| 248 | `var` | `available` | `var available=pending.Where(s=>s.ParentId==null\|\|!saved.ContainsKey(s.ParentId)\|\|items.ContainsKey(s.ParentId)).T` |
| 248 | `var` | `s` | `var s in available)` |
| 248 | `var` | `parent` | `var parent=s.ParentId!=null&&items.TryGetValue(s.ParentId,out var pi)?pi:rootItem` |
| 248 | `var` | `item` | `var item=tree.CreateItem(parent)` |
| 248 | `var` | `selected` | `var selected=tree.GetSelected()??throw new ArgumentException("Оберіть гілку")` |
| 248 | `var` | `s` | `var s=saved[selected.GetMetadata(0).AsString()]` |
| 248 | `var` | `row` | `var row=Row(v)` |
| 249 | `var` | `w` | `var w=new StreamWriter(path)` |
| 249 | `var` | `b` | `var b in branch.Where(b=>b!=null))foreach(var p in b!.History)w.WriteLine(FormattableString.Invariant($"` |
| 249 | `var` | `p` | `var p in b!.History)w.WriteLine(FormattableString.Invariant($"` |

</details>

### `Engine/Models/Resources/Lab/MapCanvas.cs`
камера, теплова карта, вибір, перетягування

Namespace: `ResourceLabNG`; SHA-256: `fb5b9634c33ed3c5882e5a7f5fb655f3755f09e6286499a862e97d986ea7e95e`

```csharp
// L4
public partial class MapCanvas : Control
// L6
private ImageTexture? texture;
// L7
private int width,height;
// L8
private int[] markers=[];
// L9
private ObjectState[] editableObjects=[];
// L10
private Dictionary<string,string> objectNames=new();
// L11
private string? draggingObject, selectedObject;
// L12
private int dragCell=-1;
// L13
public event Action<string,int>? ObjectDropped,ObjectMoved;
// L14
public event Action<string>? ObjectChosen;
// L15
public void SetEditableObjects(ObjectState[] objects,ObjectDefinition[] types)
// L16
public override bool _CanDropData(Vector2 atPosition,Variant data)
// L17
public override void _DropData(Vector2 atPosition,Variant data)
// L18
private ObjectState? HitObject(Vector2 point)
// L20
private FlowSample[] flows=[];
// L21
private Vector2 pan=Vector2.Zero;
// L22
private float zoom=1;
// L23
public int Selected {get;private set;}=-1;
// L24
public bool PaintMode {get;set;}
// L25
public event Action<int>? CellChosen;
// L26
public event Action<int>? CellPainted;
// L27
public event Action<Vector2,float>? CameraChanged;
// L28
public override void _Ready()
// L29
public void SetCamera(Vector2 p,float z)
// L30
public void ResetCamera()
// L31
public void Select(int cell)
// L32
public void UpdateMap(int w,int h,string[] types,TerrainType[] catalog,double[]? values=null,double heatMax=100,bool difference=false)
// L33
public void SetOverlays(int[] objectCells,FlowSample[] samples)
// L34
public void UpdateInfluence(int w,int h,ResourceType[] resources,Dictionary<string,double[]> values,double capacity)
// L35
private Rect2 MapRect()
// L36
private int Hit(Vector2 p)
// L37
public override void _Draw()
// L38
public override void _GuiInput(InputEvent ev)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `int[]` | `markers` | `int[] markers=[]` |
| 9 | `ObjectState[]` | `editableObjects` | `ObjectState[] editableObjects=[]` |
| 12 | `int` | `dragCell` | `int dragCell=-1` |
| 18 | `var` | `r` | `var r=MapRect()` |
| 18 | `var` | `size` | `var size=new Vector2(r.Size.X/width,r.Size.Y/height)` |
| 20 | `FlowSample[]` | `flows` | `FlowSample[] flows=[]` |
| 21 | `Vector2` | `pan` | `Vector2 pan=Vector2.Zero` |
| 22 | `float` | `zoom` | `float zoom=1` |
| 32 | `double` | `heatMax` | `double heatMax=100,bool difference=false)` |
| 32 | `bool` | `difference` | `bool difference=false)` |
| 32 | `var` | `colors` | `var colors=catalog.ToDictionary(t=>t.Id,t=>new Color(t.Color))` |
| 32 | `var` | `rgba` | `var rgba=new byte[checked(w*h*4)]` |
| 32 | `int` | `i` | `int i=0` |
| 32 | `Color` | `c` | `Color c=colors[types[i]]` |
| 32 | `float` | `t` | `float t=(float)Math.Clamp(Math.Abs(values[i])/Math.Max(heatMax,1e-12),0,1)` |
| 32 | `int` | `j` | `int j=i*4` |
| 32 | `var` | `image` | `var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,rgba)` |
| 34 | `var` | `rgba` | `var rgba=new byte[checked(w*h*4)]` |
| 34 | `var` | `colors` | `var colors=resources.ToDictionary(r=>r.Id,r=>new Color(r.Color))` |
| 34 | `int` | `i` | `int i=0` |
| 34 | `double` | `sum` | `double sum=values.Values.Sum(a=>a[i])` |
| 34 | `double` | `intensity` | `double intensity=Math.Clamp(sum/capacity,0,1)` |
| 34 | `var` | `c` | `var c=new Color("#131B25")` |
| 34 | `double` | `rr` | `double rr=0,gg=0,bb=0` |
| 34 | `double` | `share` | `double share=a[i]/sum` |
| 34 | `var` | `image` | `var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,rgba)` |
| 35 | `float` | `scale` | `float scale=Math.Min(Size.X/Math.Max(1,width),Size.Y/Math.Max(1,height))*zoom` |
| 35 | `var` | `ext` | `var ext=new Vector2(width,height)*scale` |
| 36 | `var` | `r` | `var r=MapRect()` |
| 36 | `int` | `x` | `int x=(int)((p.X-r.Position.X)/r.Size.X*width),y=(int)((p.Y-r.Position.Y)/r.Size.Y*height)` |
| 37 | `var` | `r` | `var r=MapRect()` |
| 37 | `var` | `cellSize` | `var cellSize=new Vector2(r.Size.X/width,r.Size.Y/height)` |
| 37 | `var` | `i` | `var i in markers)if(i>=0&&i<width*height)DrawCircle(Center(i),Math.Clamp(cellSize.X*.22f,2,6),new Color("#` |
| 37 | `var` | `f` | `var f in flows)` |
| 37 | `var` | `a` | `var a=Center(f.From)` |
| 37 | `var` | `b` | `var b=Center(f.To)` |
| 37 | `var` | `dir` | `var dir=(b-a).Normalized()` |
| 37 | `var` | `end` | `var end=a+(b-a)*.75f` |
| 37 | `var` | `c` | `var c=new Color(.796f,.91f,1,.8f)` |
| 37 | `var` | `side` | `var side=new Vector2(-dir.Y,dir.X)` |
| 37 | `var` | `o` | `var o in editableObjects)` |
| 37 | `int` | `i` | `int i=o.Id==draggingObject&&dragCell>=0?dragCell:o.Cell` |
| 37 | `var` | `center` | `var center=Center(i)` |
| 37 | `var` | `col` | `var col=new Color(o.Id==selectedObject?"#F9D58A":"#101C27")` |
| 37 | `string` | `label` | `string label=objectNames.GetValueOrDefault(o.TypeId,o.TypeId)` |
| 37 | `var` | `step` | `var step=new Vector2(r.Size.X/width,r.Size.Y/height)` |
| 37 | `var` | `pos` | `var pos=r.Position+new Vector2(Selected%width*step.X,Selected/width*step.Y)` |
| 41 | `var` | `id` | `var id=draggingObject` |
| 41 | `int` | `cell` | `int cell=Hit(ob.Position)` |
| 44 | `var` | `r` | `var r=MapRect()` |
| 44 | `var` | `anchor` | `var anchor=(b.Position-r.Position)/r.Size` |
| 44 | `var` | `n` | `var n=MapRect()` |
| 44 | `int` | `i` | `int i=Hit(b.Position)` |
| 44 | `int` | `i` | `int i=Hit(m.Position)` |

</details>

### `Engine/Models/Resources/Lab/ObjectPaletteButton.cs`
елемент drag-and-drop ресурсного об’єкта

Namespace: `ResourceLabNG`; SHA-256: `2e11dfe04b722e5ea4ec4621477c0a798b9c6c26995236c48abac56883479c30`

```csharp
// L3
public partial class ObjectPaletteButton : Button
// L5
public string TypeId {get;set;}="";
// L6
public override Variant _GetDragData(Vector2 atPosition)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `var` | `preview` | `var preview=new Label` |

</details>

### `Engine/Models/Resources/Support/Files.cs`
серіалізація JSON, файли, пресети

Namespace: `Resources.Support`; SHA-256: `b9cb99f2388e17398a3f6c77805ce59d7bdae2d3794eff40ccd9287906e5b5c3`

```csharp
// L6
public record TerrainPreset(string Id,string Name,string Description,string[] TerrainIds,string[] ResourceIds,Dictionary<string,Dictionary<string,CellProfile>> Profiles);
// L7
public record PhysicsPreset(string Id,string Name,string Description,Dictionary<string,Physics> Layers,InfluenceGroup[]? InfluenceGroups=null);
// L8
public record ObjectPreset(string Id,string Name,string Description,ObjectDefinition[] Types);
// L9
public record ExperimentPreset(string Id,string Name,string TerrainPresetId,string PhysicsPresetId,string ObjectPresetId,int Width,int Height,double CellMeters,double StepHours,int Seed,string FillTerrainId);
// L10
public record HistoryPoint(double Hour,string ResourceId,double Field,double Storage,double Generated,double Consumed,double Lost,double Displaced,double Residual);
// L11
public record SaveFile(int SchemaVersion,string Id,string Name,string? ParentId,double? ForkHour,Snapshot State,HistoryPoint[]? History=null);
// L12
public static class Files
// L14
public static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,Converters={new JsonStringEnumConverter()}};
// L15
public static T Read<T>(string path)
// L16
public static void Write<T>(string path,T data)
// L17
public static string SafeName(string id)
// L18
public static string FindData(string? requested=null)
// L19
public static string PresetPath(string root,string category,string id)
// L20
public static string[] List(string root,string category)
// L21
public static WorldDefinition CreateWorld(string root,TerrainPreset terrain,PhysicsPreset physics,int width,int height,double cellMeters,double stepHours,string[] map,double start=0)
// L22
public static TerrainPreset ExtractTerrain(string id,string name,IResourceModel model)
// L23
public static PhysicsPreset ExtractPhysics(string id,string name,IResourceModel model)
// L24
public static ObjectPreset ExtractObjects(string id,string name,IResourceModel model)
// L25
public static SaveFile ReadSave(string file)
// L26
public static void Save(string path,string id,string name,string? parent,double? forkHour,IResourceModel model,HistoryPoint[]? history=null)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 16 | `string` | `tmp` | `string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp"` |
| 18 | `string?` | `requested` | `string? requested=null)` |
| 18 | `string[]` | `candidates` | `string[] candidates=[Path.Combine(AppContext.BaseDirectory,"Data"),Path.Combine(Environment.CurrentDirectory,"Data"),Pa` |
| 21 | `double` | `start` | `double start=0)` |
| 21 | `var` | `allT` | `var allT=Read<TerrainType[]>(Path.Combine(root,"Definitions","TerrainTypes.json"))` |
| 21 | `var` | `allR` | `var allR=Read<ResourceType[]>(Path.Combine(root,"Definitions","ResourceTypes.json"))` |
| 21 | `var` | `t` | `var t=terrain.TerrainIds.Select(id=>allT.Single(x=>x.Id==id)).ToArray()` |
| 21 | `var` | `r` | `var r=terrain.ResourceIds.Select(id=>allR.Single(x=>x.Id==id)).ToArray()` |
| 21 | `var` | `ls` | `var ls=r.Select(x=>new LayerDefinition(x.Id,physics.Layers[x.Id],terrain.Profiles[x.Id])).ToArray()` |
| 25 | `var` | `s` | `var s=Read<SaveFile>(file)` |

</details>

### `Engine/Models/Resources/Support/MapGenerator.cs`
генерація ландшафту і RGB

Namespace: `Resources.Support`; SHA-256: `49d771fd3a9e4fe309f54c3bd1fc25c0feaa38e19150cdb2eff938ba2cf3e446`

```csharp
// L3
public record GenerationRule(string TerrainId,double Weight,double Clustering=1);
// L4
public record LandscapePreset(string Id,string Name,string Description,int RegionSize,GenerationRule[] Rules,bool River=false);
// L5
public static class MapGenerator
// L9
public static string[] Generate(int w,int h,int seed,GenerationRule[] rules,int regionSize)
// L10
static double RandomAt(int seed,int x,int y,int channel)
// L12
public static string[] GenerateLandscape(int w,int h,int seed,LandscapePreset preset,string[] terrainIds)
// L20
public static string[] DecodeRgb(byte[] rgb,TerrainType[] terrains,int width,int height)
// L21
public static byte[] EncodeRgb(string[] map,TerrainType[] terrains)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 3 | `double` | `Clustering` | `double Clustering=1)` |
| 4 | `bool` | `River` | `bool River=false)` |
| 9 | `var` | `ordered` | `var ordered=rules.OrderBy(r=>r.TerrainId,StringComparer.Ordinal).ToArray()` |
| 9 | `var` | `output` | `var output=new string[checked(w*h)]` |
| 10 | `uint` | `a` | `uint a=(uint)seed^((uint)x*0x9E3779B9u)^((uint)y*0x85EBCA6Bu)^((uint)channel*0xC2B2AE35u)` |
| 11 | `int` | `y` | `int y=0` |
| 11 | `int` | `x` | `int x=0` |
| 11 | `int` | `best` | `int best=0` |
| 11 | `double` | `high` | `double high=double.NegativeInfinity` |
| 11 | `int` | `i` | `int i=0` |
| 11 | `var` | `r` | `var r=ordered[i]` |
| 11 | `int` | `size` | `int size=Math.Max(1,(int)Math.Clamp(regionSize*r.Clustering,1,100000))` |
| 11 | `int` | `gx` | `int gx=x/size,gy=y/size` |
| 11 | `double` | `fx` | `double fx=(double)(x%size)/size,fy=(double)(y%size)/size` |
| 11 | `double` | `n00` | `double n00=RandomAt(seed,gx,gy,i),n10=RandomAt(seed,gx+1,gy,i),n01=RandomAt(seed,gx,gy+1,i),n11=RandomAt(seed,` |
| 11 | `double` | `v` | `double v=(n00*(1-fx)+n10*fx)*(1-fy)+(n01*(1-fx)+n11*fx)*fy` |
| 11 | `double` | `score` | `double score=Math.Log(r.Weight)-Math.Log(-Math.Log(Math.Clamp(v,1e-9,1-1e-9)))` |
| 13 | `var` | `map` | `var map=Generate(w,h,seed,preset.Rules,preset.RegionSize)` |
| 16 | `int` | `previous` | `int previous=w/2` |
| 16 | `double` | `phase` | `double phase=(seed%997)*.031` |
| 17 | `int` | `y` | `int y=0` |
| 17 | `int` | `x` | `int x=(int)Math.Clamp(w*.5+w*.16*Math.Sin(y/(double)Math.Max(1,h)*6.28+phase),0,w-1)` |
| 17 | `int` | `k` | `int k=Math.Min(previous,x)` |
| 20 | `var` | `colors` | `var colors=terrains.ToDictionary(t=>Convert.ToInt32(t.Color[1..],16),t=>t.Id)` |
| 20 | `var` | `map` | `var map=new string[width*height]` |
| 20 | `int` | `i` | `int i=0` |
| 20 | `int` | `c` | `int c=(rgb[i*3]<<16)\|(rgb[i*3+1]<<8)\|rgb[i*3+2]` |
| 21 | `var` | `colors` | `var colors=terrains.ToDictionary(t=>t.Id,t=>Convert.ToInt32(t.Color[1..],16))` |
| 21 | `var` | `rgb` | `var rgb=new byte[checked(map.Length*3)]` |
| 21 | `int` | `i` | `int i=0` |
| 21 | `int` | `c` | `int c=colors[map[i]]` |

</details>

### `Engine/Models/Resources/Tests/Program.cs`
Точка входу / перевірки: див. реєстр файлів.

Namespace: `(top-level / global)`; SHA-256: `2cbd2b9bc0838cacc46900726e6e46921788a7b30e4aa7d54628a02bba4121cd`

```csharp
// L10
const double Tolerance=1e-8;
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `var` | `cases` | `var cases=new List<(string Name,Action Run)>()` |
| 9 | `var` | `f` | `var f=new ResourceModelFactory()` |
| 10 | `double` | `Tolerance` | `double Tolerance=1e-8` |
| 11 | `string` | `detail` | `string detail="")` |
| 16 | `double` | `step` | `double step=1,double start=0)` |
| 16 | `double` | `start` | `double start=0)` |
| 16 | `var` | `ts` | `var ts=new[]` |
| 17 | `var` | `r` | `var r in m.GetResources())Near(m.GetSummary(r.Id).Residual,0,r.Id)` |
| 19 | `var` | `mode` | `var mode in Enum.GetValues<DiffusionModel>())` |
| 19 | `var` | `ph` | `var ph=Pure(mode) with` |
| 19 | `var` | `m` | `var m=Make(2,1,["r"],new(),ph)` |
| 20 | `var` | `m` | `var m=Make(3,1,["r"],new(),Pure())` |
| 21 | `var` | `m` | `var m=Make(2,1,["r"],new(East:0),Pure())` |
| 22 | `var` | `m` | `var m=Make(2,2,["r"],new(),Pure() with` |
| 23 | `var` | `m` | `var m=Make(2,1,["r"],new(Minimum:60),Pure() with` |
| 24 | `var` | `m` | `var m=Make(3,3,["r"],new(Minimum:90),Pure() with` |
| 25 | `var` | `m` | `var m=Make(1,1,["r"],new(Capacity:100,Generation:10,Initial:50),Pure() with` |
| 25 | `var` | `copy` | `var copy=m.Fork()` |
| 26 | `var` | `m` | `var m=Make(1,1,["r"],new(Capacity:100,Generation:10,Initial:150),Pure() with` |
| 27 | `var` | `m` | `var m=Make(2,1,["r"],new(Generation:10),Pure() with` |
| 28 | `var` | `m` | `var m=Make(1,1,["r"],new(Generation:10),Pure() with` |
| 29 | `var` | `m` | `var m=Make(2,1,["r"],new(Generation:10),Pure() with` |
| 30 | `var` | `m` | `var m=Make(1,1,["a","b","c"],new(),Pure())` |
| 31 | `var` | `m` | `var m=Make(1,1,["a","b","c"],new(),Pure())` |
| 31 | `var` | `m` | `var m=Run("a","z")` |
| 31 | `var` | `n` | `var n=Run("z","a")` |
| 32 | `var` | `m` | `var m=Make(1,1,["a","b","c","d"],new(),Pure())` |
| 33 | `var` | `m` | `var m=Make(1,1,["a","b"],new(),Pure())` |
| 34 | `var` | `m` | `var m=Make(1,1,["r"],new(),Pure())` |
| 35 | `var` | `m` | `var m=Make(2,1,["r"],new(),Pure())` |
| 36 | `var` | `m` | `var m=Make(2,1,["r"],new(),Pure() with` |
| 37 | `var` | `m` | `var m=Make(1,1,["a","b","neutral"],new(),Pure())` |
| 38 | `var` | `m` | `var m=Make(1,1,["r"],new(Initial:10,Flat:4),Pure() with` |
| 38 | `var` | `received` | `var received=new List<ResourceEvent>()` |
| 38 | `var` | `report` | `var report=m.AdvanceUntilCriticalOr(10)` |
| 39 | `var` | `m` | `var m=Make(1,1,["r"],new(Initial:10,Flat:10),Pure() with` |
| 40 | `var` | `m` | `var m=Make(2,1,["a","b"],new(Generation:5),Pure() with` |
| 40 | `string` | `before` | `string before=state(m)` |
| 41 | `var` | `m` | `var m=Make(1,1,["r"],new(),Pure())` |
| 41 | `string` | `before` | `string before=state(m)` |
| 42 | `var` | `m` | `var m=Make(2,1,["r"],new(Generation:10),Pure() with` |
| 42 | `var` | `a` | `var a=m.Fork()` |
| 42 | `var` | `saved` | `var saved=m.CaptureState()` |
| 42 | `var` | `b` | `var b=f.Restore(JsonSerializer.Deserialize<Snapshot>(JsonSerializer.Serialize(saved,Files.Json),Files.Jso` |
| 43 | `var` | `m` | `var m=Make(1,1,["r"],new(Initial:4),Pure())` |
| 43 | `var` | `captured` | `var captured=m.CaptureState()` |
| 43 | `var` | `p` | `var p=m.GetProfiles()` |
| 44 | `var` | `t` | `var t=new[]` |
| 44 | `var` | `rules` | `var rules=t.Select(x=>new GenerationRule(x.Id,1)).ToArray()` |
| 44 | `var` | `a` | `var a=MapGenerator.Generate(20,20,1327,rules,5)` |
| 44 | `var` | `b` | `var b=MapGenerator.Generate(20,20,1327,rules.Reverse().ToArray(),5)` |
| 45 | `string` | `data` | `string data=Files.FindData(args.Length>0?args[0]:null)` |
| 46 | `var` | `id` | `var id in Files.List(data,"Experiments"))` |
| 46 | `var` | `e` | `var e=Files.Read<ExperimentPreset>(Files.PresetPath(data,"Experiments",id))` |
| 46 | `var` | `t` | `var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",e.TerrainPresetId))` |
| 46 | `var` | `p` | `var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",e.PhysicsPresetId))` |
| 46 | `var` | `o` | `var o=Files.Read<ObjectPreset>(Files.PresetPath(data,"Objects",e.ObjectPresetId))` |
| 46 | `var` | `map` | `var map=t.TerrainIds.Concat(t.TerrainIds).ToArray()` |
| 46 | `var` | `m` | `var m=f.Create(Files.CreateWorld(data,t,p,map.Length,1,e.CellMeters,e.StepHours,map))` |
| 46 | `var` | `def` | `var def in o.Types)m.RegisterObjectType(def)` |
| 46 | `var` | `g` | `var g in p.InfluenceGroups??[])m.AddInfluenceGroup(g)` |
| 47 | `string` | `path` | `string path=Path.Combine(data,"..","Tests","Fixtures","oracle_vectors.json")` |
| 47 | `var` | `vectors` | `var vectors=Files.Read<OracleVector[]>(path)` |
| 47 | `var` | `v` | `var v in vectors)` |
| 47 | `var` | `m` | `var m=f.Create(v.World)` |
| 47 | `var` | `r` | `var r in v.Expected.Keys)` |
| 47 | `var` | `a` | `var a=m.GetStocks(r)` |
| 47 | `int` | `i` | `int i=0` |
| 48 | `var` | `t` | `var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain","NGStandard"))` |
| 48 | `var` | `id` | `var id in Files.List(data,"Landscapes"))` |
| 48 | `var` | `p` | `var p=Files.Read<LandscapePreset>(Files.PresetPath(data,"Landscapes",id))` |
| 48 | `var` | `a` | `var a=MapGenerator.GenerateLandscape(37,19,42,p,t.TerrainIds)` |
| 48 | `var` | `b` | `var b=MapGenerator.GenerateLandscape(37,19,42,p,t.TerrainIds)` |
| 48 | `int` | `y` | `int y=0` |
| 49 | `int` | `failures` | `int failures=0` |

</details>

### `Engine/Models/Routing/API/Routing.cs`
контракти графа, шляху та побудови

Namespace: `Routing.API`; SHA-256: `cbbbf9113e3f1b03a335653dea7641dbe01b2ab588be7e85acaab221214debfb`

```csharp
// L2
public record RouteEdge(string Id,string A,string B,int[] Cells,double DistanceCells,double Hours,double Fee,double Risk,bool Open=true);
// L3
public record RoutePlan(string[] Edges,double Hours,double Fee,double Risk,double DistanceCells);
// L4
public interface IRoutingModel
// L4
RouteEdge[] Routes();
// L4
RouteEdge GetRoute(string id);
// L4
RoutePlan? FindRoute(string from,string to,double riskWeightHours);
// L4
void SetRouteOpen(string id,bool open);
// L5
public record RoutingNode(string Id,int Cell);
// L6
public record GraphSettings(int Width,int Height,double CellMeters,int Neighbors,double MetersPerHour,double FeePerCell,double RiskPerCell,Dictionary<string,double> MovementCost);
// L7
public interface IRouteGraphBuilder
// L7
RouteEdge[] Build(GraphSettings settings,string[] map,RoutingNode[] nodes);
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 2 | `bool` | `Open` | `bool Open=true)` |

</details>

### `Engine/Models/Routing/Core/RoutingModel.cs`
граф, пошук маршруту, доступність, збереження

Namespace: `Routing.Core`; SHA-256: `06025b023140049414f35f1c31bad7265cd581ddb9fb30fe071b34e92ab7fc39`

```csharp
// L5
public sealed class RoutingModel:IRoutingModel,IWorldModule
// L6
private Dictionary<string,RouteEdge> routes;
// L7
public RoutingModel(IEnumerable<RouteEdge> edges)
// L8
private static Dictionary<string,RouteEdge> Validate(IEnumerable<RouteEdge> edges)
// L9
public string Id
// L9
public int Version
// L9
public IReadOnlyList<string> Dependencies
// L9
public double? NextHour
// L9
public void Tick(double hour)
// L10
public JsonElement Capture()
// L10
public void Restore(JsonElement state)
// L11
public RouteEdge[] Routes()
// L11
public RouteEdge GetRoute(string id)
// L11
public void SetRouteOpen(string id,bool open)
// L12
public RoutePlan? FindRoute(string from,string to,double riskWeightHours)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `var` | `r` | `var r=StateJson.Copy(edges.ToArray()).ToDictionary(x=>x.Id,StringComparer.Ordinal)` |
| 9 | `string` | `Id` | `string Id=>"routing"` |
| 9 | `int` | `Version` | `int Version=>1` |
| 12 | `var` | `dist` | `var dist=new Dictionary<string,double>` |
| 12 | `var` | `prev` | `var prev=new Dictionary<string,(string Node,string Edge)>()` |
| 12 | `var` | `q` | `var q=new PriorityQueue<string,(double Cost,string Node)>()` |
| 13 | `var` | `r` | `var r in routes.Values.Where(r=>r.Open&&(r.A==node\|\|r.B==node)).OrderBy(r=>r.Id,StringComparer.Ordinal))` |
| 13 | `string` | `other` | `string other=r.A==node?r.B:r.A` |
| 13 | `double` | `cost` | `double cost=pr.Cost+r.Hours+riskWeightHours*r.Risk` |
| 14 | `var` | `path` | `var path=new List<string>()` |
| 14 | `string` | `node` | `string node=to` |
| 14 | `var` | `p` | `var p=prev[node]` |
| 14 | `var` | `selected` | `var selected=path.Select(x=>routes[x]).ToArray()` |

</details>

### `Engine/Models/Routing/Core/TerrainGraphBuilder.cs`
будує граф із природної карти та вузлів

Namespace: `Routing.Core`; SHA-256: `641a86aa3cd16439eb980197443161a9efb1ba714f10c673ef51dffdeeafe24e`

```csharp
// L3
public sealed class TerrainGraphBuilder:IRouteGraphBuilder
// L5
public RouteEdge[] Build(GraphSettings g,string[] map,RoutingNode[] sites)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 5 | `var` | `edges` | `var edges=new Dictionary<string,RouteEdge>(StringComparer.Ordinal)` |
| 5 | `int` | `w` | `int w=g.Width,h=g.Height` |
| 5 | `var` | `dirs` | `var dirs=new(int x,int y)[]` |
| 6 | `var` | `s` | `var s in sites.OrderBy(s=>s.Id,StringComparer.Ordinal))` |
| 6 | `var` | `distance` | `var distance=Enumerable.Repeat(double.PositiveInfinity,map.Length).ToArray()` |
| 6 | `var` | `previous` | `var previous=Enumerable.Repeat(-1,map.Length).ToArray()` |
| 6 | `var` | `q` | `var q=new PriorityQueue<int,(double,int)>()` |
| 6 | `var` | `targets` | `var targets=sites.Where(x=>x.Id!=s.Id).ToDictionary(x=>x.Cell)` |
| 6 | `int` | `found` | `int found=0` |
| 7 | `string` | `a` | `string a=string.CompareOrdinal(s.Id,dest.Id)<0?s.Id:dest.Id,b=a==s.Id?dest.Id:s.Id,id=a+"~"+b` |
| 7 | `var` | `path` | `var path=new List<int>` |
| 7 | `int` | `cur` | `int cur=cell` |
| 7 | `double` | `len` | `double len=path.Count-1` |
| 8 | `var` | `d` | `var d in dirs)` |
| 8 | `int` | `x` | `int x=cell%w+d.x,y=cell/w+d.y` |
| 8 | `int` | `v` | `int v=y*w+x` |
| 8 | `double` | `n` | `double n=distance[cell]+(c+c0)/2` |

</details>

### `Engine/Models/WorldObjects/API/WorldObjects.cs`
DTO об’єктів, господарств, визначень, демографії та API

Namespace: `WorldObjects.API`; SHA-256: `f2f9319f2a394194116ed6384067fb167748fef30c59a2e645ad84104db32c26`

```csharp
// L2
public enum SiteKind { City,Village,Estate }
// L3
public record Site(string Id,SiteKind Kind,string Name,int Cell,double X,double Y,int Population,int CaravanSlots,string? OwnerId,double StorageCapacity,string? DefinitionId=null);
// L4
public record Field(int Cell,string VillageId,double CreatedHour,double NextHarvestHour,double SownSeed=0);
// L5
public record Development(int Cell,string VillageId,double StartedHour,double DueHour,double FoodCost);
// L6
public record Demography(string SiteId,double Need=0,double Fed=0,double HungerDays=0,double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Births=0,long Deaths=0);
// L7
public record DemographicPolicy(double HungerGraceDays,double HungerDeathPerDay,double GrowthAfterFedDays,double GrowthPerYear);
// L8
public record PopulationChange(string SiteId,int Births,int Deaths,double Deficit);
// L9
public record LandPolicy(int HouseholdPeople,int RadiusCells,double FoodCost,double HoursPerCell,double ReserveDays,string SourceTerrain,string FieldTerrain);
// L10
public record LandCandidate(string VillageId,int Cell,double Distance);
// L11
public record ProductionRecipe(string Id,Dictionary<string,double> InputsPerPersonDay,Dictionary<string,double> OutputsPerPersonDay,bool ScaleByNutrition=true);
// L12
public record SiteDefinition(string Id,bool DevelopsLand,bool GeneratesInfluence,bool ReceivesRent,string[] PreferredExports,string[] Purchases,Dictionary<string,double> ConsumptionPerPersonDay,Dictionary<string,double> FixedDemandPerDay,Dictionary<string,double> DemandPerDependentFamilyDay,ProductionRecipe[] Production);
// L13
public record ObjectStateData(Site[] Sites,Field[] Fields,Development[] Pending,Demography[] Demography,SiteDefinition[] Definitions);
// L14
public interface IObjectModel
// L16
SiteDefinition Definition(string siteId);
// L17
Site[] Sites();
// L17
Site Get(string id);
// L17
Field[] Fields();
// L17
Development[] Pending();
// L18
Demography GetDemography(string site);
// L18
Demography[] Demographics();
// L18
void RecordNutrition(string site,double need,double fed);
// L18
PopulationChange ReviewPopulation(string site,DemographicPolicy policy);
// L19
int DesiredFields(Site site,LandPolicy policy);
// L19
int FamilyPeople(Site site,int index,LandPolicy policy);
// L19
LandCandidate[] LandCandidates(int width,int height,string[] terrain,LandPolicy policy,Site[] villages);
// L19
double DevelopmentDuration(double distance,LandPolicy policy);
// L20
void SetPopulation(string id,int population);
// L21
bool TryStartDevelopment(Development development);
// L22
void CompleteDevelopment(int cell,double hour,double firstHarvestHour);
// L23
void ScheduleHarvest(int cell,double nextHour);
// L24
void SetSownSeed(int cell,double quantity);
// L25
void CancelDevelopment(int cell);
// L26
void AbandonField(int cell);
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 3 | `string?` | `DefinitionId` | `string? DefinitionId=null)` |
| 4 | `double` | `SownSeed` | `double SownSeed=0)` |
| 6 | `double` | `Need` | `double Need=0,double Fed=0,double HungerDays=0,double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Bi` |
| 6 | `double` | `Fed` | `double Fed=0,double HungerDays=0,double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Births=0,long D` |
| 6 | `double` | `HungerDays` | `double HungerDays=0,double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Births=0,long Deaths=0)` |
| 6 | `double` | `FedDays` | `double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Births=0,long Deaths=0)` |
| 6 | `double` | `BirthCarry` | `double BirthCarry=0,double DeathCarry=0,long Births=0,long Deaths=0)` |
| 6 | `double` | `DeathCarry` | `double DeathCarry=0,long Births=0,long Deaths=0)` |
| 6 | `long` | `Births` | `long Births=0,long Deaths=0)` |
| 6 | `long` | `Deaths` | `long Deaths=0)` |
| 11 | `bool` | `ScaleByNutrition` | `bool ScaleByNutrition=true)` |

</details>

### `Engine/Models/WorldObjects/Core/Demographics.cs`
добовий розрахунок населення

Namespace: `WorldObjects.Core`; SHA-256: `d7d1dabd37f0a1109da020007a525d9a480cdd084d6281cea30f58e9ffcb755b`

```csharp
// L3
internal static class Demographics
// L4
public static (int Population,Demography State,PopulationChange Change) Review(int population,Demography d,DemographicPolicy p)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 6 | `double` | `deficit` | `double deficit=d.Need<=0?0:Math.Clamp(1-d.Fed/d.Need,0,1)` |
| 6 | `double` | `hunger` | `double hunger=Math.Max(0,d.HungerDays+(deficit>1e-6?deficit:-1))` |
| 6 | `double` | `fed` | `double fed=deficit>1e-6?0:d.FedDays+1` |
| 7 | `double` | `death` | `double death=d.DeathCarry+(hunger>=p.HungerGraceDays&&deficit>0?population*p.HungerDeathPerDay*deficit:0)` |
| 7 | `int` | `deaths` | `int deaths=Math.Min(population,(int)Math.Floor(death))` |
| 7 | `double` | `birth` | `double birth=d.BirthCarry+(fed>=p.GrowthAfterFedDays?population*p.GrowthPerYear/365:0)` |
| 7 | `int` | `births` | `int births=deaths==population?0:(int)Math.Floor(birth)` |

</details>

### `Engine/Models/WorldObjects/Core/LandDevelopment.cs`
кількість господарств, кандидатні ділянки, тривалість

Namespace: `WorldObjects.Core`; SHA-256: `1f53fce6342f909a9f5e3b5cdc7c3669213779de4085e68cdf23dc153687c7c7`

```csharp
// L3
internal static class LandDevelopment
// L4
public static int Desired(Site site,LandPolicy p)
// L5
public static int People(Site site,int index,LandPolicy p)
// L6
public static double Duration(double distance,LandPolicy p)
// L7
public static LandCandidate[] Candidates(int w,int h,string[] map,LandPolicy p,Site[] villages,HashSet<int> occupied)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `var` | `list` | `var list=new List<LandCandidate>()` |
| 7 | `var` | `v` | `var v in villages)` |
| 7 | `int` | `cx` | `int cx=v.Cell%w,cy=v.Cell/w` |
| 7 | `int` | `y` | `int y=Math.Max(0,cy-p.RadiusCells)` |
| 7 | `int` | `x` | `int x=Math.Max(0,cx-p.RadiusCells)` |
| 7 | `int` | `c` | `int c=y*w+x` |
| 7 | `double` | `d` | `double d=Math.Sqrt((double)(x-cx)*(x-cx)+(double)(y-cy)*(y-cy))` |

</details>

### `Engine/Models/WorldObjects/Core/ObjectModel.cs`
реєстр об’єктів, полів, робіт, стану демографії

Namespace: `WorldObjects.Core`; SHA-256: `60dde82004910081af4c6f1d93541982aa942d9843d24ebbd7f6260011667043`

```csharp
// L5
public sealed class ObjectModel:IObjectModel,IWorldModule
// L7
private Dictionary<string,Site> sites;
// L7
private Dictionary<string,SiteDefinition> definitions;
// L8
private Dictionary<string,Demography> demographics=new();
// L9
private Dictionary<int,Field> fields=new();
// L9
private Dictionary<int,Development> pending=new();
// L10
public ObjectModel(IEnumerable<Site> initial,IEnumerable<SiteDefinition> definitions)
// L11
public string Id
// L11
public int Version
// L11
public IReadOnlyList<string> Dependencies
// L11
public double? NextHour
// L11
public void Tick(double hour)
// L12
public SiteDefinition Definition(string siteId)
// L13
public Site[] Sites()
// L13
public Site Get(string id)
// L14
public Field[] Fields()
// L14
public Development[] Pending()
// L15
public Demography GetDemography(string id)
// L15
public Demography[] Demographics()
// L16
public void RecordNutrition(string id,double need,double fed)
// L17
public PopulationChange ReviewPopulation(string id,DemographicPolicy policy)
// L18
public int DesiredFields(Site site,LandPolicy p)
// L18
public int FamilyPeople(Site site,int index,LandPolicy p)
// L18
public double DevelopmentDuration(double distance,LandPolicy p)
// L19
public LandCandidate[] LandCandidates(int w,int h,string[] terrain,LandPolicy p,Site[] villages)
// L20
public void SetPopulation(string id,int n)
// L21
public bool TryStartDevelopment(Development d)
// L22
public void CompleteDevelopment(int cell,double hour,double firstHarvestHour)
// L23
public void SetSownSeed(int cell,double quantity)
// L24
public void ScheduleHarvest(int cell,double nextHour)
// L25
public void CancelDevelopment(int cell)
// L26
public void AbandonField(int cell)
// L27
public JsonElement Capture()
// L28
public void Restore(JsonElement state)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 10 | `var` | `site` | `var site in sites.Values)Definition(site.Id)` |
| 11 | `string` | `Id` | `string Id=>"objects"` |
| 11 | `int` | `Version` | `int Version=>2` |
| 12 | `var` | `site` | `var site=Get(siteId)` |
| 16 | `var` | `d` | `var d=GetDemography(id)` |
| 17 | `var` | `r` | `var r=global::WorldObjects.Core.Demographics.Review(Get(id).Population,GetDemography(id),policy)` |
| 22 | `var` | `d` | `var d=pending[cell]` |
| 28 | `var` | `s` | `var s=StateJson.Unpack<ObjectStateData>(state)` |

</details>

### `Engine/WorldBuilder/ResourceModule.cs`
адаптер IResourceModel до IWorldModule

Namespace: `World.Builder`; SHA-256: `06b1cfdfdcfd34ed86fcd7709b12b1acc58113e247a165bfe9bfe2e67f560377`

```csharp
// L5
public sealed class ResourceModule(IResourceModelFactory factory,IResourceModel model):IWorldModule
// L7
public IResourceModel Model {get;private set;}=model;
// L8
public string Id
// L8
public int Version
// L8
public IReadOnlyList<string> Dependencies
// L9
public double? NextHour
// L10
public void Tick(double hour)
// L11
public JsonElement Capture()
// L12
public void Restore(JsonElement state)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 8 | `string` | `Id` | `string Id=>"resources"` |
| 8 | `int` | `Version` | `int Version=>1` |

</details>

### `Engine/WorldBuilder/WorldBuilder.cs`
композиція, створення сховищ і впливів, прогрів, відновлення

Namespace: `World.Builder`; SHA-256: `fd750f5491a1baa68d84e56bcf73540bfe8f8c3a08c21d4f82930b071eabf06b`

```csharp
// L17
public sealed class BuiltWorld
// L19
public GenerationSettings Generation {get;}
// L20
public WorldSimulator Simulator {get;}
// L21
private readonly ResourceModule resources;
// L22
public IResourceModel Resources
// L23
public IObjectModel Objects {get;}
// L24
public IEconomyModel Economy {get;}
// L25
public IKnowledgeModel Knowledge {get;}
// L26
public IRoutingModel Routing {get;}
// L27
internal BuiltWorld(GenerationSettings generation,WorldSimulator simulator,ResourceModule resources,IObjectModel objects,IEconomyModel economy,IKnowledgeModel knowledge,IRoutingModel routing)
// L28
public SimulationSave Capture()
// L30
public record SimulationSave(int Schema,GenerationSettings Generation,WorldSave World);
// L31
public static class WorldBuilder
// L33
public static BuiltWorld Build(GeneratedWorld initial,EconomySettings economySettings,string data)
// L51
private static void RegisterInfluence(IResourceModel model,Site[] sites,GenerationSettings g,string[] ids)
// L52
private static BuiltWorld Compose(GenerationSettings g,IResourceModelFactory factory,IResourceModel resource,ObjectModel objects,EconomyModel economy,RoutingModel routing,KnowledgeModel knowledge,bool initialize)
// L53
public static BuiltWorld Restore(SimulationSave save)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 22 | `IResourceModel` | `Resources` | `IResourceModel Resources=>resources.Model` |
| 33 | `var` | `g` | `var g=initial.Settings` |
| 33 | `var` | `natural` | `var natural=initial.NaturalWorld` |
| 33 | `var` | `sites` | `var sites=initial.Sites.Select(s=>s.Site).ToArray()` |
| 33 | `var` | `definitions` | `var definitions=Files.Read<SiteDefinition[]>(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(data)!)!,"Wor` |
| 34 | `var` | `model` | `var model=new ObjectModel(sites,definitions)` |
| 34 | `var` | `d` | `var d in definitions)` |
| 34 | `var` | `ids` | `var ids=d.PreferredExports.Concat(d.Purchases).Concat(d.ConsumptionPerPersonDay.Keys).Concat(d.FixedDemandP` |
| 34 | `var` | `rates` | `var rates=d.ConsumptionPerPersonDay.Values.Concat(d.FixedDemandPerDay.Values).Concat(d.DemandPerDependentFami` |
| 35 | `var` | `map` | `var map=natural.TerrainIds.ToArray()` |
| 35 | `var` | `site` | `var site in sites)map[site.Cell]="settlement"` |
| 37 | `var` | `it` | `var it=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.InfluenceTerrainPreset))` |
| 37 | `var` | `ip` | `var ip=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.InfluenceTerrainPreset))` |
| 37 | `var` | `influenceIds` | `var influenceIds=sites.Where(s=>s.OwnerId!=null&&model.Definition(s.Id).GeneratesInfluence).Select(s=>s.OwnerId!).Di` |
| 38 | `var` | `influenceTypes` | `var influenceTypes=influenceIds.Select((id,i)=>new ResourceType(id,id,"influence",id=="influence_neutral"?"#A0A5AB":$"` |
| 39 | `var` | `influenceLayers` | `var influenceLayers=influenceIds.Select(id=>` |
| 39 | `string` | `template` | `string template=id=="influence_neutral"?"influence_neutral":"influence_a"` |
| 40 | `var` | `influenceDefinition` | `var influenceDefinition=new WorldDefinition(natural.Width,natural.Height,natural.CellMeters,0,natural.StepHours,map,natural` |
| 41 | `var` | `warm` | `var warm=factory.Create(influenceDefinition)` |
| 43 | `var` | `initialStocks` | `var initialStocks=natural.InitialStocks?.ToDictionary(x=>x.Key,x=>x.Value.ToArray())??new Dictionary<string,double[]>` |
| 43 | `var` | `layer` | `var layer in natural.Layers)if(!initialStocks.ContainsKey(layer.ResourceId))initialStocks[layer.ResourceId]=na` |
| 44 | `var` | `id` | `var id in influenceIds)initialStocks[id]=warm.GetStocks(id)` |
| 45 | `var` | `final` | `var final=natural with` |
| 45 | `var` | `resource` | `var resource=factory.Create(final)` |
| 46 | `var` | `site` | `var site in initial.Sites)` |
| 46 | `string` | `type` | `string type="store:"+site.Site.Id` |
| 46 | `var` | `r` | `var r in economySettings.TradeResources)` |
| 46 | `double` | `amount` | `double amount=site.InitialStocks?.GetValueOrDefault(r)??(r==economySettings.FoodResource?site.Food:r=="wood"?site` |
| 49 | `var` | `result` | `var result=Compose(g,factory,resource,model,new EconomyModel(economySettings,initial.Sites.Select(s=>new Walle` |
| 51 | `var` | `owner` | `var owner in sites.Where(s=>s.OwnerId!=null).GroupBy(s=>s.OwnerId!,StringComparer.Ordinal))` |
| 51 | `string` | `type` | `string type="source:"+owner.Key` |
| 51 | `var` | `site` | `var site in owner)model.CreateObject(new("influence-source:"+site.Id,type,site.Cell))` |
| 52 | `var` | `adapter` | `var adapter=new ResourceModule(factory,resource)` |
| 52 | `var` | `interactions` | `var interactions=new EconomicInteractions(()=>adapter.Model,objects,economy,knowledge,routing,g.Seed)` |
| 52 | `var` | `sim` | `var sim=new WorldSimulator([adapter,objects,economy,knowledge,routing,interactions])` |
| 52 | `var` | `world` | `var world=new BuiltWorld(g,sim,adapter,objects,economy,knowledge,routing)` |
| 54 | `var` | `factory` | `var factory=new ResourceModelFactory()` |
| 54 | `var` | `resource` | `var resource=factory.Restore(StateJson.Unpack<Snapshot>(JsonElementFor("resources")))` |
| 54 | `var` | `objectState` | `var objectState=StateJson.Unpack<ObjectStateData>(JsonElementFor("objects"))` |
| 54 | `var` | `economyState` | `var economyState=StateJson.Unpack<EconomyState>(JsonElementFor("economy"))` |
| 54 | `var` | `world` | `var world=Compose(save.Generation,factory,resource,new ObjectModel(objectState.Sites,objectState.Definitions)` |

</details>

### `Engine/WorldGenerator/WorldGenerator.cs`
генерація карти, шаблони об’єктів, виклик побудови графа

Namespace: `World.Generator`; SHA-256: `db33a671b7306ba5691595e4a2dab58e3fa68fe24caa7eb3d0e0c549ae258b0f`

```csharp
// L7
public record SiteTemplate(int Count,int MinPopulation,int MaxPopulation,decimal MinMoney,decimal MaxMoney,double InitialFoodDays,double InitialWood,double InitialGoods,double StorageCapacity,int MinCaravans,int MaxCaravans);
// L8
public sealed record GenerationSettings
// L10
public int Width {get;init;}=48;
// L10
public int Height {get;init;}=48;
// L10
public double CellMeters {get;init;}=250;
// L10
public int Seed {get;init;}=421;
// L11
public string Landscape {get;init;}="Plains";
// L11
public string TerrainPreset {get;init;}="NGStandard";
// L11
public string PhysicsPreset {get;init;}="NGStandard";
// L12
public SiteTemplate Cities {get;init;}=new(2,120,170,2000,3500,5,200,60,3000,2,3);
// L13
public SiteTemplate Villages {get;init;}=new(6,80,120,100,200,14,50,10,8000,0,0);
// L14
public SiteTemplate Estates {get;init;}=new(3,12,20,800,1200,12,100,20,16000,1,1);
// L15
public int MinimumSiteDistanceCells {get;init;}=4;
// L15
public int RouteNeighbors {get;init;}=4;
// L16
public double CaravanMetersPerHour {get;init;}=300;
// L16
public double RouteFeePerCell {get;init;}=.08;
// L16
public double RouteRiskPerCell {get;init;}=.0015;
// L17
public int InfluenceWarmupIterations {get;init;}=100;
// L17
public double InfluenceSourcePerHour {get;init;}=80;
// L18
public double InfluenceCapacity {get;init;}=100;
// L18
public string InfluenceTerrainPreset {get;init;}="InfluenceDemo";
// L19
public Dictionary<string,double> MovementCost {get;init;}=new(){{"meadow",1},{"forest",2},{"mountain",4},{"swamp",5},{"pasture",1},{"settlement",1},{"field",1},{"road",.5},{"bridge",.5}};
// L20
public string EconomyPreset {get;init;}="Standard.json";
// L21
public void Validate()
// L23
public record SiteInitial(Site Site,decimal Money,double Food,double Wood,double Goods,Dictionary<string,double>? InitialStocks=null);
// L24
public record GeneratedWorld(GenerationSettings Settings,WorldDefinition NaturalWorld,SiteInitial[] Sites,RouteEdge[] Routes);
// L25
public static class WorldGenerator
// L27
public static GeneratedWorld Generate(GenerationSettings g,EconomySettings e,string data,IRouteGraphBuilder routing)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 21 | `var` | `t` | `var t in new[]` |
| 28 | `var` | `terrain` | `var terrain=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.TerrainPreset))` |
| 28 | `var` | `physics` | `var physics=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.PhysicsPreset))` |
| 28 | `var` | `landscape` | `var landscape=Files.Read<LandscapePreset>(Files.PresetPath(data,"Landscapes",g.Landscape))` |
| 29 | `string[]` | `map` | `string[] map=MapGenerator.GenerateLandscape(g.Width,g.Height,g.Seed,landscape,terrain.TerrainIds)` |
| 30 | `var` | `world` | `var world=Files.CreateWorld(data,terrain,physics,g.Width,g.Height,g.CellMeters,1,map)` |
| 31 | `var` | `rng` | `var rng=new Random(g.Seed)` |
| 31 | `var` | `locations` | `var locations=Enumerable.Range(0,map.Length).Where(i=>map[i]=="meadow").OrderBy(_=>rng.Next()).ToList()` |
| 31 | `var` | `sites` | `var sites=new List<SiteInitial>()` |
| 33 | `int` | `i` | `int i=0` |
| 33 | `int` | `cell` | `int cell=locations.FirstOrDefault(c=>sites.All(s=>Dist(s.Site.Cell,c)>=g.MinimumSiteDistanceCells),-1)` |
| 34 | `string` | `id` | `string id=kind.ToString().ToLowerInvariant()+":"+(i+1)` |
| 34 | `int` | `n` | `int n=rng.Next(t.MinPopulation,t.MaxPopulation+1),slots=rng.Next(t.MinCaravans,t.MaxCaravans+1)` |
| 34 | `decimal` | `money` | `decimal money=decimal.Round(t.MinMoney+(decimal)rng.NextDouble()*(t.MaxMoney-t.MinMoney),2)` |
| 34 | `var` | `site` | `var site=new Site(id,kind,id,cell,(cell%g.Width+.5)*g.CellMeters,(cell/g.Width+.5)*g.CellMeters,n,slots,kind` |
| 36 | `var` | `routes` | `var routes=routing.Build(new(g.Width,g.Height,g.CellMeters,g.RouteNeighbors,g.CaravanMetersPerHour,g.RouteFeeP` |

</details>

### `Engine/WorldSimulator/WorldSimulator.cs`
топологічне впорядкування, розклад, збереження/відкат

Namespace: `World.Simulator`; SHA-256: `d711a29159609fde202310c9c276d3e182bbbd2620ecf0268b4ab32c04395aae`

```csharp
// L3
public sealed class WorldSimulator
// L5
private readonly IWorldModule[] modules;
// L6
public double Hour {get;private set;}
// L7
public WorldSimulator(IEnumerable<IWorldModule> input,double startHour=0)
// L13
public void AdvanceTo(double target)
// L18
public WorldSave Capture()
// L19
public void Restore(WorldSave save)
```

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 7 | `double` | `startHour` | `double startHour=0)` |
| 9 | `var` | `pending` | `var pending=input.ToDictionary(m=>m.Id,StringComparer.Ordinal)` |
| 9 | `var` | `ordered` | `var ordered=new List<IWorldModule>()` |
| 10 | `var` | `m` | `var m in pending.Values)if(m.Dependencies.Any(d=>!pending.ContainsKey(d)))throw new ArgumentException("Mis` |
| 11 | `var` | `next` | `var next=pending.Values.Where(m=>m.Dependencies.All(d=>ordered.Any(x=>x.Id==d))).OrderBy(m=>m.Id,StringCompa` |
| 14 | `double` | `next` | `double next=modules.Where(m=>m.NextHour.HasValue).Select(m=>m.NextHour!.Value).DefaultIfEmpty(double.PositiveIn` |
| 15 | `var` | `m` | `var m in modules)` |
| 19 | `var` | `m` | `var m in modules)` |
| 19 | `var` | `s` | `var s=save.Modules.Single(x=>x.Id==m.Id)` |
| 19 | `var` | `previous` | `var previous=Capture()` |
| 19 | `var` | `m` | `var m in modules)m.Restore(save.Modules.Single(x=>x.Id==m.Id).State)` |
| 19 | `var` | `m` | `var m in modules)m.Restore(previous.Modules.Single(x=>x.Id==m.Id).State)` |

</details>

### `tests/Integration/Program.cs`
Точка входу / перевірки: див. реєстр файлів.

Namespace: `(top-level / global)`; SHA-256: `7d5fb9c0592689e3ab5d2fd4ede31aa0f86e1e36e833ac5d4b1b1d9201bc866e`

Top-level програма або декларації без модифікаторів; локальні оголошення нижче.

<details><summary>Локальні та явно оголошені змінні (лексичний покажчик; включає поля, параметри/default)</summary>

| Рядок | Тип у джерелі | Ім’я | Контекст ініціалізації |
| --- | --- | --- | --- |
| 16 | `string` | `root` | `string root=args.Length>0?Path.GetFullPath(args[0]):Environment.CurrentDirectory` |
| 16 | `string` | `data` | `string data=Path.Combine(root,"Engine","Models","Resources","Data")` |
| 16 | `var` | `config` | `var config=Files.Read<GenerationSettings>(Path.Combine(root,"Content","Campaigns","EconomyTest","Standard.json` |
| 16 | `var` | `e` | `var e=Files.Read<EconomySettings>(Path.Combine(root,"Engine","Models","Economy","Data","Standard.json"))` |
| 16 | `int` | `tests` | `int tests=0` |
| 19 | `int` | `n` | `int n=100,double foodDays=10)=>new(1,n,n,100,100,foodDays,0,0,5000,0,0)` |
| 19 | `double` | `foodDays` | `double foodDays=10)=>new(1,n,n,100,100,foodDays,0,0,5000,0,0)` |
| 22 | `var` | `t` | `var t=Files.Read<TerrainPreset>(Files.PresetPath(data,"Terrain",g.TerrainPreset))` |
| 22 | `var` | `p` | `var p=Files.Read<PhysicsPreset>(Files.PresetPath(data,"Physics",g.PhysicsPreset))` |
| 22 | `var` | `map` | `var map=Enumerable.Repeat("meadow",g.Width*g.Height).ToArray()` |
| 22 | `var` | `w` | `var w=Files.CreateWorld(data,t,p,g.Width,g.Height,g.CellMeters,1,map)` |
| 22 | `int` | `cell` | `int cell=(g.Height/2)*g.Width+g.Width/2` |
| 22 | `var` | `site` | `var site=new Site("village:1",SiteKind.Village,"Village",cell,(cell%g.Width+.5)*g.CellMeters,(cell/g.Width+.` |
| 22 | `var` | `sites` | `var sites=new[]` |
| 23 | `var` | `g` | `var g=Small()` |
| 23 | `var` | `initial` | `var initial=Fixture(g,e)` |
| 23 | `var` | `world` | `var world=WorldBuilder.Build(initial,e,data)` |
| 23 | `var` | `v` | `var v=world.Objects.Sites().Single()` |
| 26 | `var` | `before` | `var before=world.Capture()` |
| 26 | `double` | `h` | `double h=world.Simulator.Hour` |
| 26 | `var` | `middle` | `var middle=world.Capture()` |
| 26 | `var` | `restored` | `var restored=WorldBuilder.Restore(middle)` |
| 28 | `var` | `cell` | `var cell=world.Objects.Fields().First().Cell` |
| 28 | `double` | `old` | `double old=world.Resources.GetCell(cell,"food").Stock` |
| 29 | `var` | `stored` | `var stored=world.Resources.GetStored(v.Id,"food")` |
| 30 | `var` | `market` | `var market=LegacyPricing.Review(e,"x","food",120,10,null,20)` |
| 30 | `var` | `shortage` | `var shortage=LegacyPricing.Review(e,"x","food",10,10,null,20)` |
| 31 | `var` | `knowledge` | `var knowledge=new KnowledgeModel()` |
| 31 | `var` | `report` | `var report=new MarketReport("b",2,[new("food",2,1.8,10,0,100,15)])` |
| 31 | `var` | `clock` | `var clock=new WorldSimulator([knowledge])` |
| 32 | `var` | `graph` | `var graph=new RoutingModel([new("ab","a","b",[0,1],1,2,1,.01),new("ac","a","c",[0,2],2,3,1,.01),new("cb","c",` |
| 32 | `var` | `finance` | `var finance=new EconomyModel(e,[new("a",100),new("b",100),new("c",100)])` |
| 34 | `var` | `small` | `var small=config with` |
| 34 | `var` | `sample` | `var sample=WorldBuilder.Build(WorldGenerator.Generate(small,e,data,new TerrainGraphBuilder()),e,data)` |
| 34 | `var` | `estate` | `var estate=sample.Objects.Sites().Single(s=>s.Kind==SiteKind.Estate)` |
| 35 | `int` | `day` | `int day=1` |

</details>

## 9. Внутрішні змінні та власники стану

Це словник довгоживучих полів, а не перелік кожного лічильника циклу. Точні типи, модифікатори доступу і значення ініціалізації наведені в деклараціях розділу 8. Змінні Core не призначені для прямої зміни з UI.

| Клас | Змінні | Призначення |
| --- | --- | --- |
| WorldSimulator | `modules; Hour` | топологічно впорядковані IWorldModule; спільний час |
| ResourceModule | `Model; factory` | поточний екземпляр ресурсів; фабрика відновлення |
| ResourceModel | `world; N; stocks; balances` | визначення світу; число комірок; масиви запасів по ID; накопичені баланси |
| ResourceModel | `lastFlows; overrides; modifiers` | останні потоки по ребрах; локальні зміни профілів; часові модифікатори |
| ResourceModel | `types; objects; edges; groups` | каталог ресурсних об’єктів; екземпляри; напрямні бар’єри; конкурентні групи |
| ResourceModel | `storage; transfers; generationDisabled` | ізольовані запаси по (object,resource); явні потоки; вимкнені генератори комірка/ресурс |
| ResourceModel | `events; thresholds; sequence; publishing; next; Hour` | журнал; пороги критичних подій; номер; захист від мутації у callback; наступний крок; час |
| ResourceModel | `Eps; MaxScalar; Properties; Dirs` | чисельна похибка, верхня межа, перелік властивостей, напрямки ребер |
| Formula | `text; pos; depth; root; Names` | текст виразу, позиція парсера, глибина, скомпільований делегат, допустимі імена |
| ObjectModel | `sites; definitions; demographics; fields; pending` | реєстр об’єктів, каталог, демографія, освоєні поля та незавершені роботи |
| EconomyModel | `settings; wallets; markets; caravans; events; sequence; nextCaravan; InitialMoney` | параметри, гаманці, котирування, активні рейси, журнал, лічильники, початкова грошова маса |
| RoutingModel | `routes` | словник ребер за ID, включно з Open |
| KnowledgeModel | `messages; known; sequence` | черга доставки, відомості за парою спостерігач/ринок, лічильник |
| EconomicInteractions | `resource; objects; economy; knowledge; routing; seed; R; S; next` | делегат актуального Resources, предметні API, seed ризику, короткі посилання на API/налаштування, наступна година |
| BuiltWorld | `Generation; Simulator; Resources; Objects; Economy; Knowledge; Routing` | доступ до складу інтегрованого світу через предметні API |
| MapCanvas | `texture; width; height; markers; editableObjects; objectNames; draggingObject; selectedObject; dragCell; flows; pan; zoom; Selected; PaintMode` | стан візуалізації, drag-and-drop та камери; не джерело ресурсної істини |
| HistoryGraph | `A; B; Metric` | дві серії історій та вибрана величина |
| Main (Resource Lab) | `factory; data; terrain; physics; objectPreset; catalog; resourceCatalog; setupObjects` | фабрика, шлях Data, вибрані пресети, каталоги, стартові об’єкти; інші UI-поля у розділі 8 |

## 10. API: правила використання та помилки

- `IResourceModelFactory.Create/Restore`: створити/відновити екземпляр; `CaptureState/Fork` — знімок/незалежна копія. `Get*` читання; `Set*`, `Add*`, `Remove*`, `Apply*`, `Register*`, `Transfer*` змінюють стан. `AdvanceTo` доводить час до запиту, `AdvanceUntilCriticalOr` може зупинитися на критичній події. Слухач CriticalEvent може читати й ставити команди у зовнішню чергу, не мутувати модель під час публікації. Перевірки кидають ArgumentException або інші винятки конкретного методу; помилка не означає автоматичний rollback між модулями.
- `StoreResource/ReleaseResource` працюють з коміркою об’єкта; `CollectIntoStore/ReleaseStoredToCell` дозволяють явну комірку; `TransferStored` передає напряму між складами; `DepositStored/WithdrawStored` є зовнішнім входом/виходом у балансі. `SetTransfer` реєструє постійний потік, не разову угоду. Не використовувати прямий депозит як спосіб перемістити наявний ресурс без списання.
- `IObjectModel`: читання через Site/Field/Development/Demography/Definition, розрахунки через DesiredFields/FamilyPeople/LandCandidates/DevelopmentDuration/ReviewPopulation; зміна через SetPopulation, TryStartDevelopment, CompleteDevelopment, ScheduleHarvest, SetSownSeed, CancelDevelopment, AbandonField, RecordNutrition. Зміна місцевості та фізичного запасу виконується окремим API Resources.
- `IEconomyModel`: фінанси через Money/Wallets/OpenWallet/CloseWallet/TransferMoney; новий гаманець має 0, закрити можна лише порожній; перевірка платоспроможності при переказі. ReviewMarket/QuoteMarket/PlanTrade/CalculateHarvest/NormalizeRent/PlanProduction — розрахунки; GetMarket/SetMarket/Markets — ринковий стан; AllocateCaravanId/PutCaravan/RemoveCaravan/Caravans — рейси; Record/Events — журнал. Операції з вантажем не дублювати в Economy.
- `IRoutingModel`: Routes/GetRoute — читання; SetRouteOpen — доступність; FindRoute — шлях або null, якщо недоступний. Не ототожнювати маршрут з фізичним пересуванням. `IRouteGraphBuilder.Build` — побудова початкового графа.
- `IKnowledgeModel.Send` — відкладений звіт, DeliveryHour>ObservedHour, не самому відправнику; Receive — без інформації з майбутнього, старіший звіт не замінює новіший; Known/Pending — відомості та черга. Не використовувати фактичний чужий стан замість відомого при плануванні.
- `IWorldModule`: Tick лише за NextHour; після Tick наступний момент має бути більшим. Capture/Restore — сумісний стан. `WorldSimulator` перевіряє наявність залежностей, цикли й версії; не містить предметних правил. `AdvanceTo` не дозволяє рух назад; `Restore` перевіряє схему і відновлює попередній стан за винятку.

## 11. Запуск, діагностика та перевірки

Потрібні .NET SDK 8 і, лише для Resource Lab UI, Godot .NET відповідної версії з csproj. З кореня архіву:

```sh
dotnet build Apps/Headless/Economy.Headless.csproj -c Release
dotnet run --project tests/Integration/Economy.Integration.csproj -c Release -- "$PWD"
dotnet run --project Apps/Headless/Economy.Headless.csproj -c Release -- --hours 720 --seed 421 --out out/economy
```

Параметри Headless: `--root` корінь; `--config` JSON сценарію; `--seed` int; `--hours` скінченний double ≥0; `--sample-hours` скінченний double >0; `--out` каталог; `--resume` SimulationSave; `--close-route` ID ребра. `--help` виводить підказку. Результати history.csv, sites.csv, events.jsonl, world.save.json та inspector.json. WorldInspector відкриває inspector.json у браузері, це не інтерактивна симуляція.

Resource Lab має окремі Headless, Tests, Benchmarks та власні пресети. Скрипти Python у Tests є перевірками/генераторами тестових даних, а не ядром гри. Робочий процес CI міститься у `.github/workflows/economy-ci.yml`. Запуск CI, компіляція C# та Godot і рівновага в цій редакції не підтверджені.

## 12. Відкриті питання і залишкові обмеження

- Назва WorldObjects використана у фактичному рефакторингу; окремий StateObjects не існує. EconomicWorld замінено на EconomicInteractions, проте останній все ще координує багато правил, а не лише транзакції. Відділення економічних політик триває.
- Дані стали гнучкішими, але SiteKind, структура шаблонів, поселення на meadow, тип settlement, стартові food/wood/goods, спеціалізований експорт Headless і звіти Knowledge залишаються частково жорстко заданими. Додавання довільних ресурсів/типів лише JSON ще не гарантовано.
- Прямі API ресурсів для ізольованих запасів збережені; не проведено нового аудиту їх дублювання і необхідності. Ресурсна математика не змінювалася під час створення цього документа.
- Пропорційна рента за впливом, тимчасове поповнення посівного фонду зі складу села, отримувач транспортної плати, оцінка ризику й інші рішення аудиту 9.3+ не є остаточним каноном. Багатоточкова торгівля не реалізована повністю.
- Опис не змінює бізнес-логіку, схему збереження, конфігурації або тести. Новий документ не означає, що всі архітектурні вимоги виконані.

## 13. Підтримання документації

При зміні API або формату JSON потрібно оновити цей файл, міграцію схеми (за потреби), відповідний тест та журнал розробки. При додаванні параметра вказати назву, точний тип, одиниці, default, допустимі значення, власника та споживачів. При зміні алгоритму позначити, чи це погоджений закон, експериментальний коефіцієнт або виправлення помилки. Не вводити нові економічні правила до Resource Core. Ідентифікатори класів і полів залишаються у написанні коду, пояснення українською.


**Обсяг індексації:** 122 вихідних файлів до додавання специфікації, 41 C#-файлів, 22 csproj, 34 JSON, 843 лексично знайдених декларацій, 1262 явних оголошень змінних/ініціалізацій (можливі повтори та неповнота).
