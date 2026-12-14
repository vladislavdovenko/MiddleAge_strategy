# Project 0.2.0 | Технічна специфікація рушія

**Редакція 1.2 · 08.12.2026 · Economy Iteration 2 / кандидат реалізації аудиту 9.1–9.4**

Документ описує саме вихідний код цієї поставки. Він призначений для розробника, який має змінювати рушій, не руйнуючи незалежність моделей. Це не список декларацій і не план нової гри. Окремий [CODE_INDEX.md](CODE_INDEX.md) є допоміжним покажчиком до конкретних рядків коду, а не нормативною специфікацією.

Позначення: **контракт** — правило, якого повинна дотримуватися реалізація; **поточна реалізація** — поведінка, встановлена з вихідного коду; **пробний параметр** — величина для експерименту, не історичний баланс; **відкрите питання** — рішення, що потребує узгодження. Твердження про поведінку не є підтвердженням успішного виконання: у цій поставці компіляцію .NET/Godot і тривалі прогони не підтверджено. Код змінено у цій ітерації; виконано статичні перевірки, компіляція і симуляція не підтверджені.

## 1. Мета та архітектурні інваріанти

Рушій моделює світ, а не конкретний демосценарій. Початковий економічний експеримент повинен працювати на випадковій карті з містами, селами та маєтками без симуляції купців-NPC. Земля виробляє ресурси, маєтки поширюють вплив власників, господарства віддають ренту, міста виробляють товари, каравани перевозять їх із затримкою й ризиком. Ціни, споживання та демографія формують зворотні зв'язки. Динамічна рівновага є результатом, а не окремою функцією балансування; крах окремого поселення можливий. Працездатність цього задуму ще треба довести.

Обов'язкові межі:

1. World Simulator керує часом та координацією, але не знає предметних законів економіки.
2. Кожна модель володіє власним станом. Взаємодія через предметний API; прямий доступ до чужих масивів, словників або Core заборонений. Виняток: композиція створює реалізації через конструктори/фабрики.
3. Resources не знає понять ренти, населення, купця, ціни, насіння як економічного інституту або власника маєтку. Для нього існують матеріальні та конкурентні поля, джерела, приймачі, рецепти й ізольовані запаси. Не змінювати готове ядро для зручності наступної моделі без окремого обґрунтування та погодження.
4. Одна освоєна комірка = одне господарство. Запис Field прив'язує господарство до комірки; це не дублюючий об'єкт ферми з власним незалежним запасом чи населенням.
5. Маєток — джерело політичного впливу власника, а не просто точка в чужому полі впливу.
6. Дані типів, рецепти, коефіцієнти, початкові умови та стан партії мають різні життєві цикли. Зміна контенту не вимагає зміни алгоритму, якщо відповідна можливість уже підтримується. Не обіцяти довільні нові механіки без коду.
7. Грошова маса замкнена; товарний і грошовий баланси не дублюються. Переказ — не створення ресурсу. Міжмодульна дія повинна бути цілісною; поточний код не гарантує це повністю (розділ 13).
8. Всі моделі мають єдиний модельний час, але можуть мати незалежний розклад. Пауза, швидкість відображення і FPS не змінюють фізичні ставки. Збереження не повинно запускати додатковий фізичний крок.
9. Гра, графіка, UI та інспектори не обчислюють авторитетний стан. Resource Lab — автономний клієнт того самого Resources Core. World Inspector — читач результатів інтегрованої симуляції, а не її заміна.

## 2. Карта проєкту та допустимі залежності

| Шлях від кореня | Призначення |
|---|---|
| `Engine/Contracts` | Спільний контракт модуля, час і серіалізація. Не предметні API. |
| `Engine/WorldSimulator` | Планувальник та збереження спільного стану. |
| `Engine/WorldGenerator` | Формує початковий опис карти, поселень, маршрутів; не запускає поточну економіку. |
| `Engine/WorldBuilder` | Композиція конкретних реалізацій, ініціалізація ресурсів/впливів і відновлення світу. |
| `Engine/Interactions` | Міжмодульні операції й їхній розклад. Не власник грошей, населення чи запасів. |
| `Engine/Models/Resources/{API,Core,Data}` | Контракти, фізика й дані Resource Lab NG. |
| `Engine/Models/Resources/Support` | JSON, пресети, RGB-кодування та генератор тестових ландшафтів. |
| `Engine/Models/Resources/Lab` | Godot .NET клієнт ресурсного ядра, редактор, A/B. |
| `Engine/Models/Resources/{Tests,Benchmarks,Headless}` | Модульні тести, вимірювання продуктивності, автономний консольний запуск. |
| `Engine/Models/Resources/Docs` | Історичні специфікації NG, UX-референси, результати попередніх перевірок. Не підтвердження цього релізу. |
| `Engine/Models/WorldObjects/{API,Core,Data}` | Стаціонарні об'єкти, населення, поля, освоєння та каталог можливостей. |
| `Engine/Models/Economy/{API,Core,Data}` | Фінанси, ринкові оцінки, рецепти, планування торгівлі, рейси. |
| `Engine/Models/Routing/{API,Core}` | Незалежний граф і пошук маршрутів. Параметри побудови зараз у сценарії. |
| `Engine/Models/Knowledge/{API,Core}` | Відомості спостерігачів та відкладена доставка. Поки спеціалізовано на ринках. |
| `Apps/Headless` | Точка входу інтегрованої економіки без Godot. |
| `Content/Campaigns/EconomyTest` | Два початкові сценарні пресети (малий і масштаб кампанії). |
| `tools/WorldInspector` | HTML-візуалізація експорту `inspector.json` без зміни світу. |
| `tests/Integration` | Міжмодульні тести через API. |
| `.github/workflows` | CI .NET 8: збірка, інтеграційні тести, короткий прогін. |
| `Docs/Architecture` | Цей документ, історія ітерації та довідковий індекс. |
| `AGENTS.md`, `dev_history` | Правила зміни проєкту, обов'язок синхронізації документації та журнал змін. |

Цей ZIP містить нову економічну підсистему, а не повне дерево репозиторію з усіма порожніми папками та старою GDScript-демонстрацією. `Presentation`, `Apps/Game`, `Movement`, `Behaviour`, окремий редактор кампаній і повноцінний Entity Core залишаються напрямами архітектури, не реалізованими компонентами цієї поставки. Не видаляти їх у цільовій гілці при інтеграції ZIP.

Залежності бібліотек: `World.Simulator → World.Contracts`; `World.Interactions →` предметні API + Contracts; `World.Generator →` API Resources/WorldObjects/Economy/Routing + Resources.Support; `World.Builder` є composition root, тому знає Core реалізації; предметні Core не посилаються на чужий Core. Knowledge.API поки посилається на Economy.API через MarketReport. Godot потрібний клієнту Lab, не фізиці. Саме це дозволяє тестувати один ресурсний екземпляр незалежно від економіки. Цільовий публічний World API для гри ще відсутній: BuiltWorld експонує повні інтерфейси моделей.

## 3. Загальні типи, одиниці та ідентичність

| Тип | Сенс та обмеження |
|---|---|
| `string` ID | Стабільний непорожній ключ; порівняння в основних реєстрах ordinal, регістр важливий. Назва для показу не є ID. |
| `int` Cell | Індекс комірки `y*Width+x`, 0..Width*Height−1. Не координата в метрах. |
| `int` Width/Height | Додатна кількість комірок; добуток має вміщатися в int та пам'ять. |
| `double` X/Y, CellMeters | Метри в безперервних координатах. Генератор ставить об'єкт у центр відповідної комірки. |
| `double` Hour/Duration | Модельні години; 14.5 = 14:30. 24 год = доба; дробові години дозволені. |
| `double` запас/потік | Кількість в одиницях ResourceType.Unit; скінченна, невід'ємна, якщо це не підписаний потік/похибка. Ставки ресурсу за годину; рецепти об'єктів за особу на добу. |
| `decimal` Coins | Срібляки, невід'ємні. Ціна за одиницю — double; оплата переводиться у decimal і округлюється вниз до 8 знаків. |
| `int` Population/CaravanSlots | Цілі невід'ємні величини; число людей та одночасних рейсів. |
| `long` Sequence | Послідовний номер події/повідомлення або накопичений лічильник народжень/смертей. |
| `bool` | true/false; прапор можливості чи стану. |
| `T?` | Допускає null, якщо поле необов'язкове. `T[]` — масив, `Dictionary<K,V>` — словник; у JSON ключі словника рядкові. |

Не використовувати 25% як число 25 у параметрі частки: це 0.25. Параметри неісторичні: 1 їжа на людину за добу не означає кілограм; матеріальні одиниці описані каталогом ресурсів. Скаляри Resource Core перевіряються на 0..10^12, додатні параметри від 10^-9; це технічні межі, а не баланс. Не переносити ці межі автоматично на всі інші моделі: їхні валідатори відрізняються. Там, де перевірка відсутня, рекомендований діапазон не гарантується кодом.

## 4. Спільні контракти та координатор

**IWorldModule** (`Engine/Contracts/WorldModule.cs`): `Id:string`, `Version:int`, `Dependencies:IReadOnlyList<string>` — ідентичність, версія формату стану і залежності; `NextHour:double?` — наступна запланована дія, null якщо модуль пасивний; `Tick(double hour):void` — виконання на цій межі з пересуванням власного розкладу вперед; `Capture():JsonElement` і `Restore(JsonElement):void` — серіалізація власного стану. Пасивні ObjectModel, EconomyModel, RoutingModel не повинні отримувати Tick; вони його відхиляють. `ModuleSave(Id,Version,State)`, `WorldSave(Schema,Hour,Modules)` — контейнер збереження; `StateJson.Pack/Unpack/Copy<T>` серіалізує camelCase та enum-рядки; Copy відокремлює змінні структури.

**WorldSimulator** (`WorldSimulator.cs`): `modules:IWorldModule[]` — незмінний після композиції топологічно відсортований список; `Hour:double` — авторитетний час. Конструктор перевіряє відсутні залежності, дублікати ID та цикли. `AdvanceTo(target)` бере найменший NextHour, викликає належні модулі в порядку залежностей, перевіряє просування розкладу; між подіями змінює лише власний час. `Capture()` не робить кроку; `Restore(save)` перевіряє schema/version та намагається відновити старий стан при помилці. Не можна викликати AdvanceTo назад. Порядок незалежних модулів за ID технічний, не правило розподілу економічних прав.

**ResourceModule** (`WorldBuilder/ResourceModule.cs`): адаптер IWorldModule, `Model:IResourceModel`, `factory:IResourceModelFactory`. Делегує NextHour/AdvanceTo/CaptureState, при Restore замінює Model новим екземпляром. Тому EconomicInteractions отримує `Func<IResourceModel>`, а не зберігає застаріле посилання. **BuiltWorld** зберігає Generation, Simulator, посилання на API об'єктів, економіки, знань, маршрутів; `Resources` дістає чинний адаптер. `Capture():SimulationSave` (schema=3). Не кешувати старий IResourceModel після відновлення.

## 5. Resources: фізичне середовище

### 5.1. Відповідальність та класи

`IResourceModelFactory.Create(WorldDefinition)` / `Restore(Snapshot)` повертають IResourceModel. `ResourceModelFactory` є публічною точкою створення; `ResourceModel` internal partial, не залежить від економіки. Його частини: `ResourceModel.cs` — власник матриць, валідація, запити, час; `Commands.cs` — зміна запасів, профілів, об'єктів і ребер; `EffectiveProfiles.cs` — складання профілів на час кроку; `SimulationPipeline.cs` — фізика; `StatePersistence.cs` — Snapshot/Fork; `IsolatedStock.cs` — явні команди захищених запасів; `GenerationAndChannels.cs` — міжресурсні залежності генерації та керування каналами окремих ресурсів. `Formula` — обмежений арифметичний парсер, не виконавець довільного коду.

Внутрішній стан ResourceModel:

| Поле | Тип | Сенс |
|---|---|---|
| world | WorldDefinition | Розміри, каталоги та активні профілі; локальна копія. |
| stocks | Dictionary<string,double[]> | Єдине джерело істини про запас кожного шару на комірках. |
| balances | Dictionary<string,ResourceBalance> | Накопичені надходження/втрати; не ще один запас. |
| storage | Dictionary<(string,string),double> | Захищений запас (ID ресурсного об'єкта, ID ресурсу). |
| generatedByCell | Dictionary<string,double[]> | Накопичена фактична генерація по комірках; не запас, не зменшується при дифузії/вилученні. |
| channels | Dictionary<(string,string),StorageChannel> | Динамічні перевизначення каналів сховищ; без запису застосовуються ставки StoragePort. |
| types / objects | Dictionary<string,ObjectDefinition> / Dictionary<string,ObjectState> | Універсальні ресурсні шаблони/екземпляри; не міста й не NPC. |
| overrides | Dictionary<(int,string,Property),double> | Локальні зміни профілю. |
| modifiers | List<Modifier> | Часові/просторові модифікації. |
| edges | Dictionary<(int,int,string),double> | Напрямлена проникність сусідніх комірок. |
| groups | List<InfluenceGroup> | Конкурентні шари зі спільною межею. |
| transfers | Dictionary<string,TransferRule> | Автоматичні прямі перенесення за ставкою. |
| generationDisabled | HashSet<(int,string)> | Явно вимкнена генерація. |
| lastFlows | Dictionary<string,(double[] Values,int Slots)> | Діагностичні потоки останнього кроку, не авторитетний запас. |
| thresholds/events/sequence | Dictionary<string,double> / List<ResourceEvent> / long | Пороги та журнал. |
| Hour/next | double | Час фізики та найближчий регулярний крок; не FPS. |
| publishing | bool | Захист від мутації в callback критичних подій. |
| Eps/MaxScalar | const double | 1e-12, 1e12, числова стабільність/валідація. |

### 5.2. Предметні структури даних

`TerrainType(Id,Name,Color)` та `ResourceType(Id,Name,Unit,Color)` — рядки; колір #RRGGBB, у місцевостей унікальний; Unit непорожній. `WorldDefinition(Width,Height,CellMeters,StartHour,StepHours,TerrainIds,Terrains,Resources,Layers,InitialStocks?)`: масив TerrainIds довжини W×H; LayerDefinition по одному на ресурс; InitialStocks — необов'язкові масиви запасів за ID, інакше використовується Initial профілю. `LayerDefinition(ResourceId,Physics,TerrainProfiles)` містить словник CellProfile для всіх активних типів місцевості; відсутні/зайві типи відхиляються.

**CellProfile** (числові параметри double; залежності й override необов’язкові):

| Поле | Default | Сенс/одиниці |
|---|---:|---|
| Capacity | 100 | Номінальна ємність для насиченості. Додатна; не жорстка межа матеріального поля. |
| Permeability | 1 | Безрозмірна проникність, 0 блокує дифузію. |
| Generation | 0 | Природна генерація од./год. |
| Flat | 0 | Абсолютне поглинання од./год. |
| Decay | 0 | Коефіцієнт експоненційних втрат 1/год. |
| East/West/North/South | 1 | Напрямні множники, невід'ємні. |
| Minimum | 0 | Нижня межа вихідної дифузії, не заборона споживання. |
| Initial | 0 | Початковий запас при створенні світу, не reset при зміні типу. |
| Dependencies | null | GenerationDependency[]?: незалежні множники генерації від запасу ресурсу. |
| GenerationOverride | null | GenerationModel?: модель генерації саме цього профілю; null успадковує Physics. |

Валідатор числові поля, крім Capacity, обмежує [0,1e12]; Capacity [1e-9,1e12].

**Physics:** bool Diffusion, Generate, Retention, Absorption, Spoilage, Directional, Diagonals, PreventCornerCut, Consumption, Production, Storage, Transfers (всі default true) незалежно керують механіками; `Model:DiffusionModel` A/B/C/Blend/Custom (Blend); `GenerationModel` Constant/Saturating (Constant); `Mobility:double=.12` невід'ємна швидкість дифузії; `Alpha:double=1` у [1e-9,100]; `Beta:double=.7` у [0,1]; `Formula:string?` арифметичний вираз для Custom. `Property` enum: Capacity, Permeability, Generation, Flat, Decay, East, West, North, South, Minimum. `Mechanic` enum імена відповідних механік, зокрема Generation (відповідає Generate).

`CellResource(Cell,ResourceId)` — ключ; `CellOverride(Cell,ResourceId,Property,Value)` — локальне значення; `Modifier(Id,ResourceId,Cells:int[]?,Property,Operation,Value,StartHour,EndHour:double?,Priority:int=0)` — дія Multiply/Add/Replace у [StartHour,EndHour), null Cells для всієї карти, null EndHour без завершення. Ефективний результат мусить проходити валідацію CellProfile. `Quantity(ResourceId,Amount)` — кількість або ставка за контекстом. `ObjectDefinition(Id,Name,Inputs:Quantity[],Outputs:Quantity[],Storage:StoragePort[]?)` — рецепти в од./год; `StoragePort(ResourceId,Capacity,IntakePerHour=0,ReleasePerHour=0)` — тверда місткість та граничні ставки автоматичного прийому/видачі. `ObjectState(Id,TypeId,Cell,Enabled=true,Efficiency=1)` — екземпляр універсального джерела/поглинача/сховища; Efficiency невід'ємний множник. `StorageChannel(ObjectId,ResourceId,Intake:bool,Release:bool,IntakeRate:double,ReleaseRate:double,IntakeRemaining:double?,ReleaseRemaining:double?)` — незалежні дозволи, швидкості од./год та залишок квоти в одиницях ресурсу; null = необмежена кількість, 0 = закрито. `GenerationDependency(ResourceId:string,Minimum:double,Optimal:double,Floor:double=0)` — Minimum>=0, Optimal>0, Minimum<=Optimal, Floor в [0,1], унікальні ресурси з каталогу. `StoredStock(ObjectId,ResourceId,Amount)` — серіалізований запас; `TransferRule(Id,From,To,ResourceId,RatePerHour,Enabled=true)` — од./год між різними комірками; `EdgeOverride(From,To,ResourceId,Multiplier)` — сусідні комірки, напрямок важливий. `InfluenceGroup(Id,Capacity,ResourceIds)` — додатна спільна ємність; шар не може входити до двох груп.

`ResourceBalance(Initial,ExternalIn,ExternalOut,Generated,Consumed,Lost,Displaced)` — накопичені кількості. `LayerSummary(ResourceId,Stock,Balance,Residual,IsolatedStock)` — поле, склад і різниця балансу. `CellState(Cell,TerrainId,ResourceId,Stock,Base,Effective,Physics,CurrentGenerationRate)` — стан для інспектора. `FlowSample(From,To,Amount)` — потік останнього кроку; `ResourceEvent(Sequence,Hour,Kind,ResourceId,Cell:int?,Amount,Reason)`, `AdvanceReport(Hour,CriticalEvents)` — діагностика. Snapshot містить Definition, Hour, NextStepHour, Stocks, Balances, Overrides, Modifiers, ObjectTypes, Objects, Edges, InfluenceGroups, Events, Sequence, EventThresholds?, Storage?, Transfers?, DisabledGeneration?, Channels?, GeneratedByCell?; він не зберігає останню карту потоків, бо вона не визначає майбутній стан.

### 5.3. Порядок та формули кроку

1. Тип місцевості → локальний override → активні modifiers за Priority та ID → явна заборона генерації. dt = end−Hour. Втрати: min(R, R·(1−exp(−Decay·dt))+Flat·dt), з незалежними прапорами. Генерація: Generation·dt або Generation·dt·max(0,1−R_start/Capacity), R_start — запас цього ресурсу на початку кроку до втрат і споживання. Профіль може перевизначити модель. Для кожної залежності d, якщо старий запас R_d < Minimum, генерація нульова; інакше множник Floor+(1−Floor)·min(1,R_d/Optimal). Множники перемножуються. Усі залежності читають початковий стан цього самого кроку. Фактичні надходження природної генерації та виходів ресурсних об’єктів обліковуються по комірках до перенесень. Новостворений ресурс не доступний для витрати на цьому кроці.
2. Рецепти та споживання розподіляють доступний залишок між конкуруючими вимогами, з обмеженням усіма входами. Сховища і автоматичні передачі обмінюються з полем за ставками. Склад не дифузіює. Автоматичний обмін зберігає формулу вирівнювання насиченості, але обмежується окремим дозволом, ставкою і залишком квоти каналу; квота списується від фактичного потоку, вичерпана закриває лише відповідний напрямок. Явні команди перенесення залишаються доступними як окремі операції.
3. Насиченість s=R/C зі старого стану. H(a,b)=2ab/(a+b). Для донора i і приймача j: k=Mobility·H(Pi,Pj)·edgeMultiplier·directionFactor / distanceFactor; distanceFactor=2 для діагоналі, 1 інакше. DirectionFactor — гармонічне середнє напрямних множників обох сторін. Модель A: Ceff=100; B: H(Ci,Cj); C: Ci; Blend: H(Ci,Cj)^(1−Beta)·Ci^Beta. Потік q=k·Ceff·|si−sj|^(Alpha−1)·(si−sj)·dt. Обидва ортогональні шляхи діагоналі перевіряються при PreventCornerCut. Стабілізатор зменшує потоки за сумарною провідністю комірки; потім всі вихідні потоки донора пропорційно обмежуються max(0,available−Minimum) або available без Retention. Отже поріг не зупиняє вхідні потоки чи локальне споживання.
4. У Custom парсер приймає k,ci,cj,ri,rj,si,sj,ds,h,alpha,beta,dt (ds — абсолютна різниця насиченості; h — гармонічна ємність), оператори + − * / ^ і pow,min,max,abs,sqrt,exp,log. Формула має повернути невід'ємну скінченну величину; ядро ділить її на ds, застосовує знак і dt як для інших моделей. Довжина до 2048, вкладеність до 64; не дозволено I/O або скрипти.
5. Новий запас = доступний залишок + локальні надходження + чиста дифузія. Конкурентні поля, якщо сума перевищила C_group: I'_k=I_k·C_group/sum(I). Витіснення абсолютне, заноситься в Displaced. Нейтральний вплив є окремим шаром, не автоматичним вільним місцем. Формула пропорційного витіснення — раніше прийнятий експериментальний механізм, не юридичне право.
6. Перевірити баланс `Initial+ExternalIn−ExternalOut+Generated−Consumed−Lost−Displaced = sum(field)+sum(storage)`. Допуск 1e-8 від масштабу накопичених надходжень. Малий негативний залишок від округлення до −1e-8 обнуляється. Commit матриць лише після перевірки; сигнал LowStock публікується після commit.

### 5.4. API: призначення, параметри, наслідки

Усі методи з нижченаведених груп виконуються в поточному часі моделі, з ID з її каталогів. Методи зміни повертають void або відхиляють неправильну операцію винятком; читання не повинно змінювати стан. Сигнатури повністю визначені `Resources/API/Contracts.cs`.

| Методи | Правила використання |
|---|---|
| Hour, NextUpdateHour, Width, Height, StepHours | Часові та просторові властивості. |
| GetTerrains(), GetResources(), GetTerrainIds(), GetProfiles() | Каталоги та копії активної карти/профілів. |
| GetObjectTypes(), GetObjects(), GetModifiers(), GetInfluenceGroups() | Копії визначень і стану універсальних об'єктів. |
| GetCell(int cell,string resourceId):CellState, GetStocks(resourceId):double[] | Локальний стан або весь шар; останнє копіює матрицю. |
| GetGenerated(cell,resourceId):double | Накопичена фактична генерація; різниця двох вимірів дає виробництво за інтервал. |
| GetStorageChannel(objectId,resourceId):StorageChannel, SetStorageChannel(StorageChannel) | Читання/заміна незалежних дозволів, ставок і квот конкретного ресурсного каналу. |
| GetSummary(resourceId):LayerSummary, GetLastFlows(resourceId,int maximum=2000):FlowSample[], ReadEvents(long afterSequence):ResourceEvent[] | Баланс і діагностика; не використовувати потоки як запас. |
| AdvanceTo(double hour), AdvanceUntilCriticalOr(hour):AdvanceReport | Просування, другий може зупинитися на критичній межі. Не рухати назад. |
| AddResource/RemoveResource/SetResourceStock(cell,resourceId,double amount,string reason) | Зовнішні надходження/вилучення з поля, абсолютна ціль для Set. Недостатній запас — помилка. |
| TransferResource(int from,int to,resourceId,amount,reason) | Переміщення матеріалу між комірками без створення. |
| SetCellType(cell,terrainId) | Зміна профілю зі збереженням усіх запасів; не нова комірка. |
| SetCellProperty(cell,resourceId,Property,double value), ClearCellProperty(cell,resourceId,Property), SetGenerationEnabled(cell,resourceId,bool enabled) | Локальні зміни, не редагують каталог. |
| AddModifier(Modifier), RemoveModifier(string id) | Зареєструвати/зняти часову дію. |
| SetPhysics(resourceId,Physics), SetMechanicEnabled(Mechanic,bool,string? resourceId=null), ApplyProfiles(LayerDefinition[]) | Фізика шару або всіх шарів, без скидання запасу. |
| RegisterObjectType(ObjectDefinition), ApplyObjectTypes(ObjectDefinition[]) | Типи універсальних джерел/рецептів/сховищ; узгодження активних екземплярів. |
| CreateObject(ObjectState), SetObjectEnabled(id,bool), SetObjectEfficiency(id,double), RemoveObject(id) | Життєвий цикл ресурсного об'єкта; непорожній склад не видаляється. |
| GetStored(objectId,resourceId):double, GetStorageCapacity(objectId,resourceId):double | Авторитетний ізольований запас та тверда місткість. |
| StoreResource(objectId,resourceId,amount), ReleaseResource(objectId,resourceId,amount) | Переміщення між складом і його власною коміркою. |
| DepositStored/WithdrawStored(objectId,resourceId,amount,reason) | Зовнішнє надходження/вилучення прямо зі складу; баланс ExternalIn/Out. |
| TransferStored(fromObjectId,toObjectId,resourceId,amount,reason) | Склад → склад без проміжної комірки і без зміни сумарної маси. |
| CollectIntoStore(int fromCell,objectId,resourceId,amount,reason), ReleaseStoredToCell(objectId,int toCell,resourceId,amount,reason) | Поле ↔ склад з явним адресуванням комірки. Для матеріальних шарів. |
| SetTransfer(TransferRule), RemoveTransfer(id), SetEdge(EdgeOverride) | Автоматична матеріальна передача та напрямний бар'єр дифузії; це не маршрути Routing. |
| AddInfluenceGroup(InfluenceGroup), RemoveInfluenceGroup(id) | Визначення конкурентного простору; може спричинити витіснення одразу. |
| SetLowStockEvent(resourceId,double? threshold), CriticalEvent:Action<ResourceEvent> | Сповіщення про перетин порога згори; callback може читати/ставити команду у чергу, не змінювати модель. |
| CaptureState():Snapshot, Fork():IResourceModel | Збереження/незалежна копія. |

Шість явних операцій сховищ додані попередньою інтеграцією. Їхню необхідність та дублювання зі StoreResource/ReleaseResource/SetTransfer ще треба остаточно погодити. Вони не містять економічних типів. `ResourceAccess` в Interactions обгортає API: Stock/Room читають; TakeField/TakeStore/Collect/Move обмежують запит фактичною наявністю та місткістю і повертають фактичну кількість (double), а не гарантований бажаний обсяг. Рента, засівання, вантаж залишаються політикою викликача.

## 6. WorldObjects: стаціонарні об'єкти, населення та землекористування

**Межа модуля.** WorldObjects зберігає довгоживучий стан стаціонарних об'єктів і прив'язаних до них господарств. Він не володіє матеріальними запасами, грошима або цінами. `ObjectModel` реалізує IObjectModel та IWorldModule (ID `objects`, version 3). `Demographics` і `LandDevelopment` — внутрішні статичні класи предметної математики, а не окремі модулі. У поточній версії немає окремого класу ObjectLifecycle: функції життєвого циклу поля знаходяться в ObjectModel, зміни початкового складу поселень — у WorldBuilder.

| Стан ObjectModel | Тип | Призначення |
|---|---|---|
| sites | Dictionary<string,Site> | Єдине джерело чисельності поселень та їхніх атрибутів. |
| definitions | Dictionary<string,SiteDefinition> | Копія каталогу можливостей. |
| demographics | Dictionary<string,Demography> | Акумулятори харчування, голоду, приросту та смертності. |
| fields | Dictionary<int,Field> | Зв'язок господарства з освоєною коміркою. |
| pending | Dictionary<int,Development> | Незавершене освоєння; комірка не може бути одночасно тут і в fields. |

### 6.1. Сутності даних

| Запис і поле | Тип | Сенс |
|---|---|---|
| Site.Id, Name | string | Стабільний ідентифікатор, видима назва. |
| Site.Kind | SiteKind | Enum City/Village/Estate; залишився для генерації, fallback визначення типу, діагностики та транспортних платежів. |
| Site.Cell, X, Y | int, double, double | Прив'язка до комірки та координати в метрах. |
| Site.Population, CaravanSlots | int | Люди та доступні одночасні рейси, >=0. |
| Site.OwnerId | string? | ID феодала, null якщо немає. Не об'єкт впливу сам по собі. |
| Site.StorageCapacity | double | Додатна місткість **на ресурс**, не загальна маса всього складу. Реальний ліміт у Resources. |
| Site.DefinitionId | string? | ID каталогу; якщо null — lowercase Kind. |
| Field.Cell, VillageId | int, string | Комірка господарства та ID села; VillageId не визначає політичного власника. |
| Field.CreatedHour | double | Час завершення освоєння. Посівного фонду і таймера врожаю більше немає. |
| Development.Cell, VillageId | int, string | Зарезервована комірка та ініціатор. |
| Development.StartedHour, DueHour | double | Початок і завершення; DueHour>StartedHour. |
| Development.FoodCost | double | Фактично запланована вартість робіт; невід'ємна. |
| Demography.SiteId | string | Ключ поселення. |
| Demography.Need, Fed | double | Накопичена потреба та фактичне харчування за поточний добовий інтервал. |
| Demography.HungerDays, FedDays | double | Еквівалент діб недоїдання та послідовні ситі дні. |
| Demography.BirthCarry, DeathCarry | double | Дробова частина розрахунку людей, що переноситься між перевірками. |
| Demography.Births, Deaths | long | Накопичені цілі лічильники. |
| PopulationChange(SiteId,Births,Deaths,Deficit) | string,int,int,double | Результат демографічної перевірки; Deficit 0..1. |
| LandCandidate(VillageId,Cell,Distance) | string,int,double | Кандидат та евклідова відстань у комірках. |
| LandPolicy | record | HouseholdPeople:int, RadiusCells:int, FoodCost/HoursPerCell/ReserveDays:double, SourceTerrain/FieldTerrain:string. Визначає правила освоєння. |
| DemographicPolicy | record | HungerGraceDays, HungerDeathPerDay, GrowthAfterFedDays, GrowthPerYear:double; передається в розрахунок з налаштувань. |
| ObjectStateData | record | Sites:Site[], Fields:Field[], Pending:Development[], Demography:Demography[], Definitions:SiteDefinition[]. Весь стан модуля. |

### 6.2. Каталог можливостей (WorldObjects/Data/Standard.json)

`SiteDefinition` описує не один конкретний екземпляр міста, а правила для всіх об'єктів, які посилаються на цей ID.

| Поле | Тип і сенс |
|---|---|
| Id | string; ключ визначення. |
| DevelopsLand | bool; дозволяє формування та занедбання господарств. |
| GeneratesInfluence | bool; створювати ресурсне джерело, якщо OwnerId не null. |
| ReceivesRent | bool; претендує на ренту за впливом власника. |
| PreferredExports / Purchases | string[]; ресурси бажаного експорту / дозволеної закупівлі. Не обмежує всі продажі лише PreferredExports: інші можуть продаватися вище цільового резерву. |
| ConsumptionPerPersonDay | Dictionary<string,double>; од. ресурсу/особу/добу. |
| FixedDemandPerDay | Dictionary<string,double>; од./добу незалежно від населення. |
| DemandPerDependentFamilyDay | Dictionary<string,double>; од./добу на зважене за впливом залежне господарство. |
| Production | ProductionRecipe[]; перелік рецептів. |
| ProductionRecipe.Id | string; ключ рецепта у журналі. |
| InputsPerPersonDay / OutputsPerPersonDay | Dictionary<string,double>; ставки на особу на добу. |
| ScaleByNutrition | bool=true; зменшення продуктивності пропорційно фактичному харчуванню. |

WorldBuilder відхиляє відсутні у TradeResources ключі та від'ємні/нескінченні ставки. Це обмеження поточної реалізації: виробничі ресурси ще не можуть бути довільними неторговими шарами. Місто: дерево .12 → товари .24 на особу/добу, споживання товарів .025; село: товари .025/особу/добу, експортує їжу/дерево, може купувати їжу/товари; маєток: товари .025/особу/добу +2/добу +.12 на залежне господарство. Продовольче споживання регулюється окремо через FoodPerPersonDay і не має повторно записуватися в ConsumptionPerPersonDay, інакше списуватиметься двічі. Кількість караванів та місткість поки задаються SiteTemplate, не цим каталогом.

### 6.3. API, життєвий цикл та демографія

| Метод IObjectModel | Контракт |
|---|---|
| Definition(string siteId):SiteDefinition, Get(string id):Site, Sites():Site[] | Зчитати визначення або екземпляр; визначення копіюється. |
| Fields():Field[], Pending():Development[] | Поточні поля й зарезервовані ділянки, відсортовані за Cell. |
| GetDemography(site):Demography, Demographics():Demography[] | Агрегований демографічний стан; для нового ID повертається нульовий запис. |
| RecordNutrition(site,double need,double fed) | Додає фактичні кількості, перевіряє скінченність та невід'ємність. |
| ReviewPopulation(site,DemographicPolicy):PopulationChange | Викликає Demographics.Review, змінює Population і лічильники, очищає Need/Fed. |
| DesiredFields(Site,LandPolicy):int, FamilyPeople(Site,int index,LandPolicy):int | ceil(Population/HouseholdPeople); clamp(Population−index·HouseholdPeople,0,HouseholdPeople). Родини поки не мають індивідуального стану. |
| LandCandidates(int width,int height,string[] terrain,LandPolicy,Site[] villages):LandCandidate[] | Підбирає в радіусі вільні комірки SourceTerrain, сортує за відстанню, Cell та ID. |
| DevelopmentDuration(double distance,LandPolicy):double | max(1,ceil(distance·HoursPerCell)). |
| SetPopulation(id,int population) | Невід'ємна нова чисельність. Не змінює ресурси автоматично. |
| TryStartDevelopment(Development):bool | Резервує комірку при валідному типі, термінах і відсутності іншого об'єкта/поля/робіт. Не списує їжу. |
| CompleteDevelopment(cell,double hour) | Перетворює pending на Field, не раніше DueHour. Сам не змінює Resource Core. |
| CancelDevelopment(cell), AbandonField(cell) | Видаляє запис; фактичний ресурсний стан координується зовні. |

Demographics.Review: deficit=clamp(1−Fed/Need,0,1) (0 якщо Need<=0). HungerDays=max(0, попередній HungerDays + deficit при deficit>1e-6, інакше −1); FedDays скидається при дефіциті, інакше +1. Після досягнення HungerGraceDays накопичуються смерті Population·HungerDeathPerDay·deficit. Після GrowthAfterFedDays накопичуються народження Population·GrowthPerYear/365. floor дробового накопичення дає цілі зміни; смерті обмежуються населенням, при повному вимиранні народження не допускаються. Населення=0 не відновлюється без зовнішньої дії. Міграції, вікової структури, окремої природної смертності та реальної сезонної демографії немає.

## 7. Economy: фінанси, виробництво, ринок та рейси

`EconomyModel` (ID `economy`, version 3) володіє грошима та економічними даними. `LegacyPricing` — функція ціни з Entity Lab 0.7; `Production` — пропорційні рецепти; `TradePlanner` — оцінка комбінованого рейсу. Пошук маршруту більше не належить Economy. Демографія перенесена з Economy до WorldObjects. EconomicInteractions все ще організовує фактичне виконання дій, а не тільки обмін повідомленнями.

| Поле EconomyModel | Тип | Призначення |
|---|---|---|
| settings | EconomySettings | Копія налаштувань; getter повертає копію. |
| wallets | Dictionary<string,decimal> | Єдині грошові рахунки об'єктів і активних караванів. |
| markets | Dictionary<(string,string),Market> | Котирування за парою об'єкт/ресурс. |
| caravans | Dictionary<string,Caravan> | Рейси, строки, торгові ліміти; **не вантаж**, він у Resources. |
| events | List<EconomicEvent> | Журнал; при перевищенні EventLimit+1000 обрізається до EventLimit. |
| sequence,nextCaravan | long | Послідовні ID записів і караванів. |
| InitialMoney / TotalMoney | decimal | Початкова грошова маса / поточна сума всіх рахунків. |

### 7.1. Предметні записи

`Wallet(Id:string,Coins:decimal)` — рахунок. `Market(SiteId:string,ResourceId:string,Ask:double,Bid:double,DailyDemand:double,Reserve:double,SoldSinceReview:double=0,Volume:double=0,LastVolume:double=0)` — ask ціна, за якою об'єкт продає, bid ціна, за якою він купує; DailyDemand у од./добу; Reserve — захищений для власних потреб обсяг; Volume — продано/куплено від останнього перегляду, SoldSinceReview — лише продажі хоста; LastVolume — попередній інтервал. `MarketQuote(ResourceId,Ask,Bid,Offer,Want,Budget:decimal,Stock)` — повідомлювана пропозиція, бажаний обсяг купівлі, загальний гаманець та запас; решта числових полів double. Budget не є окремим бюджетом на кожен ресурс. `MarketReport(SiteId,ObservedHour:double,Quotes:MarketQuote[])` — знімок у момент спостереження.

`TradeLine(ResourceId:string,Sell:bool,Quantity:double,Limit:double)`: Sell=true означає продаж караваном, Limit — мінімум ціни; false — купівля, Limit — максимум. `TripPhase` Outbound/Returning. `Caravan`:

| Поле | Тип | Сенс |
|---|---|---|
| Id, HomeId | string | ID рейсу та його власник; Id також ключ гаманця й складу. |
| Itinerary | string[] | Заплановані торгові вузли; фактично [home,destination,home]. |
| Phase | TripPhase | Вихідний або зворотний рейс. |
| Node | string | Останній досягнутий вузол. |
| ActiveEdge, LegTo | string? | Ребро та наступний вузол; null під час очікування. |
| LegStarted, DueHour | double | Час старту сегмента та запланований момент прибуття/повтору. |
| LegIndex | int | Номер сегмента, входить у детермінований ризик. |
| Lines | TradeLine[] | Ліміти та обсяги, обрані на старті рейсу. |
| Visited | MarketReport? | Відомості з відвіданого ринку, доставляються додому при поверненні. |

`TradePlanInput` містить Destination:string, Hours/Fee/Risk:double (маршрут в один бік), Cash:decimal, Own/Remote:MarketQuote[], ExpectedInbound:Dictionary<string,double>, FoodDailyDemand:double. `TradePlan(Destination,Lines,Cash:decimal,Fee:decimal,Score:double)` — розрахунок, а не виконана операція. `ProductionAmount(ResourceId,Amount)` — кількість, `ProductionPlan(Inputs[],Outputs[])` — узгоджений обсяг перетворення; `RentWeight(EstateId,Influence:double)` — вхідна сила або нормалізована частка залежно від етапу. `EconomicEvent(Sequence:long,Hour:double,Kind,Subject,Detail:string,Quantity:double=0,Coins:decimal=0)` — діагностика; Quantity може бути знаковою зміною населення. `EconomyState(Settings,Wallets[],Markets[],Caravans[],Events[],Sequence:long,NextCaravan:long,InitialMoney:decimal)` — snapshot модуля.

### 7.2. Економічні API

| Метод IEconomyModel | Контракт |
|---|---|
| Settings:EconomySettings, InitialMoney/TotalMoney:decimal | Читання конфігурації та балансу. |
| Money(string id):decimal, Wallets():Wallet[] | Поточні рахунки. |
| OpenWallet(id), CloseWallet(id) | Новий нульовий рахунок, видалення лише нульового. |
| TransferMoney(from,to,decimal amount) | Відмовляє при браку грошей або відсутньому рахунку; зберігає суму. Не передає товари. |
| ReviewMarket(site,resource,double stock,double daily,double reserve):Market | Оновлює котирування та переносить Volume до LastVolume. |
| QuoteMarket(site,resource,stock,room,bool preferredExport,bool mayBuy):MarketQuote | Обмеження продажу резервом; купівля цільовим запасом, вільною місткістю й можливістю. |
| GetMarket(site,resource):Market?, SetMarket(Market), Markets():Market[] | Читання/запис котирувань. SetMarket вимагає додатні скінченні ціни й попит, невід'ємний резерв. |
| PlanTrade(TradePlanInput):TradePlan? | Чиста оцінка рейсу, null якщо невигідний/неможливий. |
| NormalizeRent(RentWeight[] owners,double neutral):RentWeight[] | Ділить силу власника на суму сил + нейтральну; якщо сума<=0 повертає порожній список. |
| PlanProduction(int population,double nutrition,Dictionary<string,double> inputRates,outputRates,stocks,room):ProductionPlan | Годинний план за ставками на особу/добу. Усі словники мають однаковий сенс ключів, не обов'язково однаковий набір. |
| AllocateCaravanId():string, PutCaravan(Caravan), RemoveCaravan(id), Caravans():Caravan[] | ID `caravan:N`, запис/видалення та копії рейсів. Створення складу й гаманця окреме. |
| Record(hour,kind,subject,detail,double quantity=0,decimal coins=0), Events(long after=0):EconomicEvent[] | Запис та читання журналу за курсором. |

### 7.3. Математика та економічна політика

**Безперервне виробництво і рента.** Генерацію сільського господарства визначає профіль Resources, а не Economy. За оптимальних умов поле в пробному пресеті генерує 0.25 їжі/год = 42/тиждень; із запасу 14 за відсутності інших потоків після тижня вийде 56. На інтервалі 168 годин натуральна рента = фактичний приріст лічильника генерації × RentFraction × частка феодального впливу. Частка = сила / ємність групи, нейтральна та незайнята частка не має власника. Реально вилучений ресурс обмежується наявним запасом і місткістю сховищ. Немає окремого SownSeed, seed-store або подій збору врожаю. Захист від споживання через вплив відкладено.

**Виробництво.** scale=min(Population·clamp(nutrition,0,1)/24, stock_r/inputRate_r для всіх позитивних входів, room_r/outputRate_r для позитивних виходів), не нижче нуля. Кількість = rate·scale. `ScaleByNutrition=false` передає nutrition=1. Всі входи/виходи одного рецепта мають спільний scale. Різні рецепти одного поселення виконуються послідовно, без спільного розподілу конкуруючих входів. Запаси читаються/змінюються лише через Resources.

**Ціна.** D=max(1e-9,max(MinimumDailyDemand,оцінка попиту)+SoldSinceReview·ObservedSalesDemandWeight). P=clamp(BasePrice·resourceMultiplier·((PriceTargetDays+PriceBufferDays)/(Stock/D+PriceBufferDays))^PriceAlpha,MinPrice,MaxPrice). Ask_new=Ask_old+k·(P·AskMultiplier−Ask_old), Bid аналогічно; k=1 при першій котировці, інакше PriceSmoothing. Резерв=DailyDemand без поправки продажів·ReserveMarketDays, якщо об'єкт не виробляє цей ресурс; для виходу рецепта резерв=0. Для бажаного експорту offer=max(0,stock−reserve), для іншого ресурсу резерв додатково не нижче D·PriceTargetDays. Want=max(0,min(room,D·PriceTargetDays−stock)), лише якщо майданчик дозволяє покупку. Це перенесена модель дефіциту з адаптованими джерелами попиту; межі clamp застосовано до базової ціни до bid/ask множників.

**План рейсу.** TradePlanner відбирає спочатку продажі з remote.Bid>=own.Ask, потім покупки з own.Bid>=remote.Ask. Обмеження: вантажопідйомність, локальна пропозиція, відомий попит, відомий гаманець контрагента, власні гроші та очікувана виручка; вже заплановані вхідні поставки віднімаються від Want. При дефіциті їжі нижче ReserveMarketDays пріоритет покупки їжі та бонус в оцінці. Score=(вартісна вигода+бонус−подвійна плата за маршрут−очікувана втрата)/(2·Hours). Очікувана втрата=Risk·CargoLossFraction·(вартість вихідного+зворотного вантажу). Поточний Risk тут для одного напрямку, відомий дефект. Score<=0 відкидає рейс. План не гарантує угоди; фактичні ліміти перевіряються на прибутті.

### 7.4. Повний словник EconomySettings (Standard.json)

У таблиці наведено фактичні початкові значення, типи та обмеження валідатора. `+` означає скінченне >0, `>=0` — скінченне невід'ємне; спеціальні обмеження вказано окремо. Редагування пресета впливає на наступний запуск, не змінює активний екземпляр.

| JSON / C# property (camelCase / PascalCase) | Тип | Default | Призначення та допустимі значення |
|---|---|---:|---|
| developmentSourceTerrain | string | meadow | Непорожній ID вихідної місцевості; відрізняється від target. |
| developmentTargetTerrain | string | field | Непорожній ID освоєної землі. |
| foodResource | string | food | ID ресурсу харчування; у TradeResources. |
| harvestResource | string | food | ID матеріалу, генерація якого обліковується для ренти; у TradeResources. |
| rentResource | string | food | ID натуральної ренти; у TradeResources. Інші види оподаткування не реалізовано. |
| objectCatalog | string | Standard.json | Ім'я JSON каталогу WorldObjects; файл мусить існувати. |
| householdPeople | int | 4 | >0, осіб/господарство. |
| villageRadiusCells | int | 10 | >0, радіус освоєння. |
| developmentFoodCost | double | 1 | >=0, їжа/комірку. |
| developmentHoursPerCell | double | 12 | +, год/комірку відстані. |
| developmentReserveDays | double | 0 | >=0, мінімальний резерв села при освоєнні. |
| rentPeriodHours | int | 168 | >=1, період розрахунку натуральної ренти. |
| rentFraction | double | .25 | [0,1], частка фактичної генерації. |
| landReviewHours | int | 24 | >0, період скрипту землекористування. |
| storageReviewHours | int | 6 | >0, період скрипту сховищ. |
| storageReleaseRate | double | 20 | >0, гранична ставка планової видачі, од./год. |
| toolsResource | string | goods | ID агрегованих ремісничих товарів у TradeResources. |
| toolsOptimalStock | double | 10 | >0, цільовий запас на полі; має бути узгоджений з профілем. |
| toolReplacementPerFieldDay | double | .12 | >=0, планове поповнення інструментів на поле/добу. |
| foodPerPersonDay | double | 1 | +, продовольство/особу/добу. |
| householdReserveDays | double | 7 | >=0, резерв на полі перед збором сільського надлишку. |
| basePrice | double | 1 | +, срібляки/од. |
| resourceBasePriceMultipliers | Dictionary<string,double> | goods:5 | Додатні скінченні множники; для відсутнього ключа 1. |
| priceTargetDays | double | 12 | +, цільовий запас у добах. |
| reserveMarketDays | double | 2 | >=0, резерв/поріг терміновості в добах. |
| priceBufferDays | double | .1 | +, регуляризація ділення при нульовому запасі. |
| observedSalesDemandWeight | double | .25 | >=0, поправка попиту за обсягом попередніх продажів; інтервал не нормовано на добу. |
| minimumDailyDemand | double | .001 | +, нижня межа попиту. |
| priceAlpha | double | .65 | +, еластичність ціни. |
| priceSmoothing | double | .35 | (0,1], частка зміни при перегляді. |
| minPrice / maxPrice | double | .05 / 12 | Додатні, max>=min; межі базової ціни. |
| askMultiplier / bidMultiplier | double | 1.08 / .92 | Додатні, bid<=ask. |
| marketReviewHours | int | 24 | >0, період переоцінки. |
| marketReportHours | int | 24 | >0, період відправлення відомостей. |
| infoHoursPerCell | double | .6 | +, затримка повідомлення на комірку довжини маршруту. |
| caravanCapacity | double | 360 | +, загальна місткість у спрощених однакових одиницях товарів. |
| routeRiskWeightHours | double | 48 | >=0, штраф за ризик у метриці пошуку. |
| cargoLossFraction | double | .35 | [0,1], частка кожного виду вантажу, втрачена при пограбуванні. |
| tradeReviewHours | int | 6 | >0, період пошуку нових рейсів. |
| routeRetryHours | int | 6 | >0, очікування при недоступному шляху. |
| hungerGraceDays | double | 7 | >=0, накопичений дефіцит до надлишкової смертності. |
| hungerDeathPerDay | double | .02 | [0,1], частка населення/добу при повному дефіциті. |
| growthAfterFedDays | double | 30 | >=0, ситі доби до приросту. |
| growthPerYear | double | .01 | >=0, річна частка приросту; валідатор не задає верхньої межі. |
| minimumTradeQuantity | double | .01 | +, нижня межа угоди. |
| eventLimit | int | 20000 | >=100, цільовий розмір економічного журналу. |
| tradeResources | string[] | food,wood,goods | Непорожні унікальні ID; містить food/harvest/rent/tools за налаштуваннями. Не фіксовано три ресурси, але генератор/експорт ще мають жорсткі залежності. |

## 8. Routing та Knowledge

**RoutingModel** (`Routing/Core`, ID routing, v1) — реєстр ребер `routes:Dictionary<string,RouteEdge>`; пасивний IWorldModule. **TerrainGraphBuilder** — окремий алгоритм побудови графа, не власник стану рейсу. `RouteEdge(Id,A,B:string,Cells:int[],DistanceCells,Hours,Fee,Risk:double,Open:bool=true)` — неорієнтоване ребро між вузлами, Cells впорядковано від A до B, тривалість>=1, Fee>=0, Risk 0..1, >=2 комірок. `RoutePlan(Edges:string[],Hours,Fee,Risk,DistanceCells:double)` — результат пошуку. `RoutingNode(Id:string,Cell:int)` — вхідна вершина. `GraphSettings(Width,Height:int,CellMeters:double,Neighbors:int,MetersPerHour,FeePerCell,RiskPerCell:double,MovementCost:Dictionary<string,double>)` — параметри побудови, відсутній тип місцевості у MovementCost означає непрохідність.

`IRouteGraphBuilder.Build(GraphSettings,string[] map,RoutingNode[] nodes):RouteEdge[]` виконує Dijkstra по 4 сусідах від кожного вузла до Neighbors найближчих доступних вузлів. Вага кроку=(cost_1+cost_2)/2. Hours=max(1,ceil(weightedDistance·CellMeters/MetersPerHour)); DistanceCells=Cells.Length−1; Fee=DistanceCells·FeePerCell; Risk=1−exp(−DistanceCells·RiskPerCell). `IRoutingModel.Routes():RouteEdge[]`, `GetRoute(id):RouteEdge` повертають копії; `SetRouteOpen(id,bool)` змінює доступність; `FindRoute(from,to,double riskWeightHours):RoutePlan?` шукає Dijkstra у графі відкритих ребер, cost=Hours+riskWeightHours·Risk; null — немає шляху; from==to — порожній план. Підсумковий ризик=1−∏(1−risk_i). Модель не визначає прибутковість торгівлі чи положення NPC. Профілі різних агентів, грошова ціна в метриці пошуку, напрямні ребра і перебудова графа при зміні місцевості ще не реалізовані. Закриття ребра в Routing не закриває дифузію Resources автоматично.

**KnowledgeModel** (ID knowledge, v1) зберігає `messages:List<MarketMessage>`, `known:Dictionary<(string,string),KnownMarket>` (спостерігач, джерело), `sequence:long`. `MarketMessage(RecipientId:string,Report:MarketReport,DeliveryHour:double,Sequence:long)`; `KnownMarket(ObserverId,Report,ReceivedHour:double)`; `KnowledgeState(Pending:MarketMessage[],Known:KnownMarket[],Sequence:long)`. `NextHour` — min DeliveryHour або null. `Send(recipient,report,deliveryHour)` додає копію відомостей, забороняє самоповідомлення та delivery<=observed; `Receive(recipient,report,receivedHour)` відхиляє інформацію з майбутнього та ігнорує застарілий звіт, зберігає копію; `Known(observer):KnownMarket[]`, `Pending():MarketMessage[]` — діагностичні копії. Tick доставляє належні повідомлення за Sequence. У поточній версії затримка обчислюється Interactions через довжину маршруту, не через реальний NPC. Дані спостерігача не дорівнюють поточному ринку. Застарівання відомостей фіксується часовими мітками, але окремий коефіцієнт зниження довіри не реалізовано.

## 9. WorldGenerator, WorldBuilder та сценарні дані

`GenerationSettings` є конфігурацією створення світу, а не його змінним станом. `SiteTemplate` визначає діапазон випадкових характеристик групи поселень. `SiteInitial(Site:Site,Money:decimal,Food:double,Wood:double,Goods:double,InitialStocks:Dictionary<string,double>?)` — стартовий матеріальний та грошовий опис. `GeneratedWorld(Settings:GenerationSettings,NaturalWorld:WorldDefinition,Sites:SiteInitial[],Routes:RouteEdge[])` — результат генератора, достатній для передачі будівельнику. Не містить активного часу караванів/демографії.

### 9.1. GenerationSettings: параметри сценарію

Файли `Content/Campaigns/EconomyTest/Standard.json` та `CampaignScale.json`. Усі зазначені значення, крім розмірів кампанії та кількості об'єктів, збігаються в цих двох пресетах.

| Поле JSON | Тип | Standard / CampaignScale | Значення і межі |
|---|---|---|---|
| width, height | int | 48,48 / 400,400 | >=1; кількість комірок. |
| cellMeters | double | 250 | >0 скінченне; фізичний розмір. |
| seed | int | 421 | Початкове зерно випадковості. |
| landscape | string | Plains | ID пресета Landscapes. |
| terrainPreset, physicsPreset | string | EconomyIteration2, NGStandard | ID сумісних профілів. |
| cities, villages, estates | SiteTemplate | див. нижче | Кількість і діапазони типів. |
| minimumSiteDistanceCells | int | 4 / 8 | >=1, мінімальна евклідова відстань між поселеннями. |
| routeNeighbors | int | 4 | >=1, найближчі досяжні вузли для побудови графа. |
| caravanMetersPerHour | double | 300 | >0, швидкість на базовій місцевості. |
| routeFeePerCell | double | .08 | >=0, срібляки/комірку довжини. |
| routeRiskPerCell | double | .0015 | >=0, інтенсивність ризику на комірку. |
| influenceWarmupIterations | int | 100 | >=0, ітерації лише політичних шарів. |
| influenceSourcePerHour | double | 80 | >0, вплив/год на джерело. |
| influenceCapacity | double | 100 | >0, межа конкурентної суми на комірці. |
| influenceTerrainPreset | string | InfluenceDemo | Ідентифікатор профілів і фізики впливів. |
| movementCost | Dictionary<string,double> | meadow1, forest2, mountain4, swamp5, pasture1, settlement1, field1, road.5, bridge.5, woodland2 | Позитивні скінченні множники часу; пропущена місцевість непрохідна. |
| economyPreset | string | Standard.json | Ім'я Economy/Data пресета. |

SiteTemplate: Count:int (>=0), MinPopulation/MaxPopulation:int (>=0, max>=min, генерація включає обидві межі), MinMoney/MaxMoney:decimal (>=0, max>=min, округлення стартових коштів до двох знаків), InitialFoodDays:double (>=0, запас = Population·FoodPerPersonDay·InitialFoodDays, обмежений місткістю), InitialWood/InitialGoods:double (>=0, одиниці запасу), StorageCapacity:double (>0, на ресурс), MinCaravans/MaxCaravans:int (>=0, max>=min). Валідатор SiteTemplate не перевіряє всі double на скінченність; при підготовці даних додатково перевіряти NaN/Infinity і розумні масштаби.

| Поле | Місто | Село | Маєток |
|---|---:|---:|---:|
| Count (Standard/CampaignScale) | 2/12 | 6/60 | 3/15 |
| Population min..max | 500..800 | 80..120 | 12..20 |
| Money min..max | 2000..3500 | 100..200 | 800..1200 |
| InitialFoodDays | 5 | 14 | 12 |
| InitialWood | 500 | 50 | 100 |
| InitialGoods | 300 | 350 | 20 |
| StorageCapacity | 10000 | 8000 | 16000 |
| CaravanSlots min..max | 2..3 | 0..0 | 1..1 |

### 9.2. Створення світу

`WorldGenerator.Generate(g,e,data,IRouteGraphBuilder):GeneratedWorld` читає пресети Resources.Support.Files, генерує природну матрицю, відхиляє готові field/settlement. Випадково обирає meadow, дотримується мінімальної відстані; якщо неможливо розмістити запитану кількість — помилка, не мовчазне зменшення. Створює спочатку міста, потім маєтки, села; маєткам присвоює `lord:N`. Вузли Routing будуються на природній карті. Це ще не універсальний генератор довільних типів SiteDefinition.

`WorldBuilder.Build(initial,e,data):BuiltWorld` читає ObjectCatalog, перевіряє ресурси/ставки, створює ObjectModel; комірки поселень переводить у settlement. Будує окремі шари `influence:<ownerId>` для власників джерел та `influence_neutral`, використовує профіль influence_a як шаблон. `RegisterInfluence` додає групу political та ресурсні джерела `influence-source:<site.Id>` з типом `source:<ownerId>`. В окремому тимчасовому ResourceModel прокручує InfluenceWarmupIterations·StepHours, переносить лише масиви впливу у фінальну WorldDefinition; матеріальні запаси залишаються початковими, час 0. Джерела додаються повторно до остаточного екземпляра, а не лишаються тільки в прогріві. Ініціалізує ізольовані сховища поселень, тип caravan-store, рахунки, RoutingModel, KnowledgeModel, EconomicInteractions. Внутрішній Compose збирає WorldSimulator і викликає Initialize, якщо це новий світ. `Restore(SimulationSave):BuiltWorld` створює екземпляри за snapshot та відновлює їх через координатор, без повторного прогріву й генерації.

## 10. Interactions: виконання міжмодульних дій

`EconomicInteractions` (ID world.economic-interactions, version 2) залежить від resources,objects,economy,knowledge,routing. Посилання resource:Func<IResourceModel>, objects:IObjectModel, economy:IEconomyModel, knowledge:IKnowledgeModel, routing:IRoutingModel, seed:int; S:EconomySettings; next:double. `InteractionState(Next:double,RentBaseline:Dictionary<int,double>,LocalFood:Dictionary<string,double>,LocalFoodCollected:Dictionary<string,double>,FoodNeed:Dictionary<string,double>)` зберігає курсори генерації та добові лічильники. Власних матеріальних запасів чи гаманців клас не має. `Initialize()` переглядає ринки, відправляє повідомлення й планує освоєння в нульову годину.

### 10.1. Розклад, освоєння, оплата і поведінка

| Етап | Операція |
|---|---|
| FinishDevelopment | Щогодини завершити готові роботи, SetCellType зберігає запаси, встановити базовий лічильник генерації. |
| CollectRent | Кожні RentPeriodHours (168), розрахунок фактичного виробництва з різниці лічильників, пропорційні обмежені вилучення. |
| ConsumeAndProduce | Щогодини споживання населення, рецепти з фактичним nutrition; оплачуване вилучення з комірки. |
| ReviewStorage | StorageReviewHours (6), детерміновані потреби, отримання/видача конкретного ресурсу. |
| ReportLocalFood / ReviewPopulation | Кожні 24 год, журнал прямого/зібраного локального продовольства, демографія. |
| ReconcileLand | LandReviewHours (24), потреба в землі, старт/скасування робіт. |
| ReviewMarkets | MarketReviewHours, наявна формула цін. |
| AdvanceCaravans | Щогодини, обробка готових рейсів. |
| SendReports / Dispatch | MarketReportHours / TradeReviewHours, наявна торгова логіка. |
| Перевірка грошей | TotalMoney==InitialMoney; next=hour+1. |

`ReconcileLand` розраховує DesiredFields, віднімає поля і pending, при скороченні населення скасовує найдальші роботи та занедбує поля. Витрачена їжа не повертається. SetCellType(field→meadow) зберігає запаси; rentBaseline для занедбаного поля видаляється (ще не зібрана рента не стягується, тимчасова політика). Кандидати обмежені радіусом/типом, конкуруючі заявки впорядковані за відстанню, коміркою, ID. Для 100 осіб 25 робіт ×1 їжа; 12 год/комірку відстані. FinishDevelopment не додає початкового зерна та не списує насіння: поле використовує запас колишніх луків.

`CollectRent` використовує тільки лічильник фактичної генерації від моменту освоєння/попереднього збору. У пробному правилі належне кожному власнику обмежено місцем у складі, залишок загального зерна розподілено пропорційно можливим вимогам. Несплачена рента не накопичується як борг. Одержувач — найближчий маєток відповідного власника. Вплив оцінюється на момент збору; історія зміни власника всередині тижня не врахована.

`SettlementScripts.cs` містить PaymentShares, PaidQuantity, TakePaidField, CollectPaidField, ToolDemand, ReviewStorage. Фізична дифузія лишається безоплатним перенесенням. Вилучення з комірки сплачується пропорційно впливу на цій комірці: I_k=stock_k/groupCapacity; M_k=Q·P·I_k; P_eff=P·sum(I_k) для сторонніх власників. Нейтральна/незаповнена частка безоплатна; власному рахунку не платимо. P тимчасово дорівнює ask покупця (або базова ціна з множником за відсутності ринку). Q обмежено запасом, місцем і платоспроможністю, сума платежів перевіряється перед операцією. Перекази округлено вниз до 8 знаків; ресурс і гроші змінюються послідовно, загальної міжмодульної транзакції поки немає. Запас, уже отриманий у склад, повторно не оплачується при його споживанні. Вплив не блокує доступ до посівного мінімуму.

`ConsumeFood` спочатку споживає з комірки з оплатою, решту зі складу; на селі FamilyPeople прив’язує споживання до полів, інші люди споживають на комірці села. Збір надлишку поля понад HouseholdReserveDays також оплачуваний. Споживання зі складу та рецепти залишаються окремими явними операціями. `Demand` використовує per-person/fixed/per-dependent-family нормативи, DailyDemand також додає входи виробництва, їжу і ToolDemand. ToolDemand = кількість полів × ставка поповнення + дефіцит інструментів (за вирахуванням запасу на комірці села) / PriceTargetDays. `ReviewStorage` випускає потрібну кількість goods зі складу на комірку через чинний явний API (не більше StorageReleaseRate×StorageReviewHours), на час видачі отримання закрито. Пасивний фізичний обмін зберігає вирівнювання насиченості. Прийом матеріалу за потребою здійснюється явною оплачуваною командою; безкоштовне пасивне поглинання для економічних складів не використовується. Після операції канали закриваються. Прибрано безумовне щогодинне накопичення всіх ресурсів зі своєї комірки. Це детерміновані скрипти, не планувальник ШІ.

`LocalFoodDaily` фіксує потребу, пряме локальне споживання, локальне накопичення і відношення суми до потреби. Не відстежує точне походження зерна зі складу; показник є наближенням локального забезпечення, може перевищити 100% при накопиченні. Ціль для міст — до 20% потреб за сприятливих умов, не програмна стеля. Потребує довгого прогону.

### 10.2. Торгівля та інформація (Trade.cs)

`Candidate(Destination,Route:RoutePlan,Lines:TradeLine[],Cash/Fee:decimal,Score:double)` — оцінений варіант рейсу; `Claim(Caravan,Line:TradeLine,Quantity,Price:double)` — заявка на угоду в групі прибуття. Coin(double) округлює оплату вниз до 8 десяткових знаків. `Report` формує MarketReport через Quote; `SendReports` для всіх доступних пар використовує delay=max(1,DistanceCells·InfoHoursPerCell). `ExpectedInbound` читає вже заплановані закупівлі вихідних рейсів і реальний зворотний вантаж. Plan передає поточні власні дані та старий звіт іншого ринку до Economy.PlanTrade, маршрут отримує з Routing. Dispatch обирає найбільший позитивний Score; рівні оцінки за Destination. Кількість рейсів не перевищує Site.CaravanSlots. Виділяє склад каравану, гаманець, плату та вантаж. Транспортна плата йде найближчому живому селу, інакше контрагенту: тимчасовий механізм збереження грошей, не погоджена модель витрат.

`StartLeg` знаходить наступне відкрите ребро до торгової цілі, за відсутності шляху встановлює DueHour=hour+RouteRetryHours. `Target` фактично використовує Itinerary[1] або HomeId: багатоточковий торговий рейс ще не працює, транзит через проміжні вузли без торгівлі працює за задумом. `Roll` формує відтворюване псевдовипадкове число з seed, ID і LegIndex; `ApplyRisk` при Roll<edge.Risk списує CargoLossFraction кожного товару, не грошей. Закриття ребра під час руху не скасовує активний сегмент; наступний сегмент переплановується. Час руху задається DueHour, не анімацією.

`AdvanceCaravans` обробляє готові сегменти за DueHour, потім ID; групує відвідування одного ринку з однаковим DueHour для ExecuteBatch. Продажі караванів виконуються першими за фактичним Bid хоста, якщо він >= Limit, є попит і гроші. Спільні попит та бюджет пропорційно обмежують конкурентні заявки. Після продажів оновлюється Quote, покупки перевіряють Ask<=Limit, товарний резерв хоста, гроші та місце в каравані; пропорційний розподіл спільної пропозиції. RecordTrade оновлює Volume, SoldSinceReview та журнал; Reject і PartialTrade описують причини. Угода не гарантована; невиконаний обсяг не створюється. FinishTrip розвантажує в домашній склад (переповнення повертає на комірку), повертає гроші, видаляє порожній гаманець/склад і рейс, передає Visited у Knowledge. Реальна ціна угоди — котирування хоста, не середина цін сторін. Ліміт каравану зафіксовано на старті. Після прибуття код не проводить новий розрахунок ліміту від імені домашнього міста.

## 11. Пресети Resources, лабораторії та представлення даних

`Resources.Support.Files`: Read<T>(path), Write<T>(path,data) — JSON, запис через тимчасовий файл; SafeName(id) допускає 1..80 символів A–Z,a–z,0–9,_,-; FindData(requested?), PresetPath(root,category,id), List(root,category) — пошук зовнішнього каталогу; CreateWorld(root,terrain,physics,width,height,cellMeters,stepHours,map,start=0) — композиція профілів; ExtractTerrain/Physics/Objects(id,name,model) — експорт визначень, а не поточного запасу; ReadSave(file), Save(path,id,name,parent,forkHour,model,history?) — збереження окремої лабораторії schemaVersion 1.

| Тип Support | Зміст |
|---|---|
| TerrainPreset | Id,Name,Description:string; TerrainIds,ResourceIds:string[]; Profiles:Dictionary<string,Dictionary<string,CellProfile>> (ресурс → місцевість). |
| PhysicsPreset | Id,Name,Description:string; Layers:Dictionary<string,Physics>; InfluenceGroups:InfluenceGroup[]?; незалежні налаштування механік. |
| ObjectPreset | Id,Name,Description:string; Types:ObjectDefinition[]; бібліотека універсальних ресурсних об'єктів. |
| ExperimentPreset | Id,Name,TerrainPresetId,PhysicsPresetId,ObjectPresetId,FillTerrainId:string; Width,Height,Seed:int; CellMeters,StepHours:double. |
| GenerationRule | TerrainId:string, Weight:double>=0, Clustering:double>=0 (default1). |
| LandscapePreset | Id,Name,Description:string; RegionSize:int>0; Rules:GenerationRule[]; River:bool=false. |
| HistoryPoint | Hour, Field,Storage,Generated,Consumed,Lost,Displaced,Residual:double; ResourceId:string; діагностика. |
| SaveFile | SchemaVersion:int, Id,Name:string, ParentId:string?, ForkHour:double?, State:Snapshot, History:HistoryPoint[]?; гілка експерименту. |

`MapGenerator.Generate(w,h,seed,rules,regionSize)` застосовує детерміновані кластеризовані поля шуму, ваги типів визначають вибір, не гарантовану частку площі. GenerateLandscape додає зв'язну річку за River, якщо тип river існує. DecodeRgb(rgb,terrains,width,height)/EncodeRgb(map,terrains) перетворюють 3 байти RGB на точний ID місцевості та назад; невідомий колір — помилка. Це кодування технічної карти, не художня PNG. У `Data/Definitions` лежать каталоги, у `Data/Presets/{Terrain,Physics,Objects,Experiments,Landscapes}` — відповідні профілі. NGStandard — поточна загальна конфігурація; Legacy та EntityLab07 — профілі порівняння зі старими реалізаціями; InfluenceDemo — політичні шари; PureDiffusion — ізольована перевірка дифузії. Ландшафти Plains, Forest, Mountains, RiverValley, Wetlands, Uniform призначені для контрольованих стартових умов.

**Godot Resource Lab** (`Lab/Main.cs`, `Main.tscn`, `project.godot`): Main — Control і композиція незалежних ресурсних експериментів; Branch містить Id/Name/ParentId/ForkHour, IResourceModel, History; `branch[2]`, `active`, `running`, `synchronizing`, `selectedCell`, `linkedTime`, `linkedCamera` керують порівнянням A/B; `setupMap`, `mapW/mapH`, `setupObjects`, `objectUndo/objectRedo` — редагований початковий світ; `terrain`, `physics`, `objectPreset`, `catalog`, `resourceCatalog` — редаговані визначення; `accumulator`, `displayTimer` — час інтерфейсу, не фізичний запас. Main використовує API для кроків, читання, редакторів та збережень. `MapCanvas` — малювання комірок, ресурсних шарів, об'єктів та потоків, перетворення координат екрана/карти, камера і ввід; `HistoryGraph` — графік HistoryPoint, не розрахунок балансу; `ObjectPaletteButton` — UI перенесення типу об'єкта на карту. Поля Godot Control/Label/Button/SpinBox/OptionButton/CheckButton/LineEdit є посиланнями на віджети, їхні допустимі діапазони не є автоматично межами фізичного Core. Детальні UX-рішення залишаються в `Resources/Docs/UX_REVISION_2.md` та попередніх UX-документах; точні декларації допоміжних полів у CODE_INDEX. Наявна Lab не вміє керувати повною інтегрованою економікою.

**Apps/Headless/Program.cs** — CLI композиція WorldGenerator/WorldBuilder/Simulator, читає JSON, просуває час, експортує показники. `world` — BuiltWorld, `duration/sample/end` — модельні години; `cursor` — остання експортована Sequence; `history` — діагностичні зрізи; StreamWriter totals/siteHistory/eventLog — вихідні потоки. `Sample()` збирає показники, не змінює економічні правила; ExportEvents() читає журнал. Вивід history.csv (сумарні населення, поля, рейси, гроші, запаси, залишок балансу та демографія), sites.csv (населення/кошти/ресурси/ціни/голод за об'єктом), events.jsonl (послідовність подій), world.save.json (стан), inspector.json (зріз карти, шарів, поселень, маршрутів, караванів, знань, подій та історії). Експорт поки жорстко очікує food, wood, goods і групи SiteKind. `tools/WorldInspector/index.html` читає inspector.json, відображає карту, таблиці, статистику; не здійснює реального Tick чи команд.

### 11.1. Пресет EconomyIteration2 (пробні параметри)

У `Data/Presets/Terrain/EconomyIteration2.json` поле: food.Generation=.25/год, Minimum=14, залежність food(Minimum=10,Optimal=14,Floor=0), water(0,14,0), goods(0,10,.25), GenerationOverride=Constant. Різниця мінімуму генерації та дифузії — пробне рішення, не окремий захист споживання. Природний старт луків food.Initial=14, decay=.001; без автоматичного довнесення запасу при освоєнні. Ресурс goods: permeability=1 field/settlement/woodland/road/bridge, .005 forest/meadow/pasture, .001 mountain/swamp, 0 river; Minimum=0; Flat=.005/год на field/woodland, інакше 0; Decay=.0001/год. Capacity goods=10 field/woodland, 20 settlement, 100 інші. `woodland` (лісове господарство) має профіль wood з генерацією 1/год та залежностями wood(0,55,.1), goods(0,10,.25); інші властивості успадковані з forest. Автоматичного освоєння woodland немає; доступне ручне редагування типу. Старий NGStandard збережено; додано профіль woodland у InfluenceDemo для сумісності будівельника. Додаткової матриці дифузії немає. Для міст сценарію пробний діапазон 500–800; не затверджена історична норма, не підтверджений баланс з наявною кількістю сіл/караванів.

Resource Lab додає діалог «Залежності генерації» (тип місцевості, вихідний ресурс, залежний ресурс, поріг/оптимум/floor, локальна модель генерації) і керування каналом у діалозі об’єкта (вибраний ресурс, два прапори, ставка, квота). Основна таблиця фізичних властивостей зберігає залежності при редагуванні числових полів. Godot UI не запускався.

## 12. Збереження та перевірка

В інтегрованій симуляції `SimulationSave(Schema:int=3,Generation:GenerationSettings,World:WorldSave)` містить `WorldSave.Schema=1`, спільний Hour, ModuleSave[] з ID і версією. Існуючі версії: resources 2, objects 3, economy 3, routing 1, knowledge 1, world.economic-interactions 2. Старе інтегроване збереження schema 2 несумісне автоматично; явної міграції немає. Відновлення не генерує повторно поселення, не витрачає грошей і не просуває фізику лише заради читання. Якщо потрібна міграція, вона має бути явною, з тестами. JSON-формат enum — рядки; точність грошей decimal. Не редагувати активний save як пресет.

Команди із кореня архіву (.NET SDK 8):

```sh
dotnet build Apps/Headless/Economy.Headless.csproj -c Release
dotnet run --project tests/Integration/Economy.Integration.csproj -c Release -- .
dotnet run --project Apps/Headless/Economy.Headless.csproj -c Release -- --hours 720 --seed 421 --out out/economy
dotnet run --project Apps/Headless/Economy.Headless.csproj -c Release -- --resume out/economy/world.save.json --hours 720 --out out/continued
```

CLI: `--root path` — корінь, `--config path` — сценарій, `--seed N` — int, `--hours N` — скінченне >=0 (720), `--sample-hours N` — >0 (24), `--out path` — каталог експорту, `--resume save.json` — продовження, `--close-route ID` — закриття одного ребра, `--help` — довідка. Для інспектора відкрити HTML та завантажити inspector.json. Resource Lab запускається окремо через Godot .NET з `Resources/Lab/project.godot`. `Resources/Tests/Program.cs` — модульні числові та API перевірки; Fixtures — старі профілі/контрольні вектори; generate_oracle.py, legacy_reference_check.py, verify_static.py — допоміжні контрольні розрахунки; Benchmarks/Program.cs — вимірювання; Headless/Program.cs — автономний CLI фізики. PowerShell Run-Tests/Run-Benchmarks запускають відповідні проєкти.

Інтеграційний Program.cs перевіряє: прогрів без зміни часу, 25 робіт за 25 їжі, пропорційну відстані тривалість, перші чотири поля через 12 годин, унікальність ділянок, відновлення з дробової години, збереження запасу при зміні типу, баланс ізольованої передачі, legacy price на цільовому запасі та при дефіциті, відкладені звіти, відкидання старого звіту, альтернативний маршрут, грошовий баланс, джерело впливу маєтку, відсутність глобальних ринкових знань на старті та 14-денний випадковий прогін. Це перелік написаних тестів, не пройдених. CI economy-ci.yml встановлює .NET 8, збирає Headless, запускає Integration та 72-годинний smoke test, публікує його вихід. Додано модульні тести міжресурсної генерації, лічильників, квот, відновлення, проникності; CI запускає Resource Tests перед Integration. CI і тести в цьому середовищі не виконані.

## 13. Реальні межі поточної реалізації та критерії приймання

| Проблема | Стан і вимога |
|---|---|
| Міжмодульна атомарність | TransferStored і TransferMoney окремо, без rollback усієї угоди. Не вважати готовою транзакційною системою. |
| Центральний API | BuiltWorld дає прямі модифікуючі API, немає command dispatcher/центральної черги критичних подій. |
| Interactions | Частина предметних розрахунків перенесена у Core, але координація все ще містить розподіл угод, котирування попиту, розрахунок ренти й циклічну поведінку. Не заявляти повне усунення великого класу. |
| Універсальність даних | SiteKind, типи meadow/field/settlement у генераторі, три шаблони, food/wood/goods в експортах та початкових запасах; економічні налаштування містять Land/Demography/Routing параметри. Каталог можливостей не усуває всі зв'язки. |
| Посівний мінімум | Генерація припиняється нижче порогу; захист від споживання відкладено. Існуючі запаси луків зберігаються. Баланс перевірити прогоном. |
| Власність та рента | Рента та локальна оплата за частками впливу реалізовані, повна юридична модель і транзакційність ще не реалізовані. |
| Виживання міста | Позитивний Score і Bid>=Ask можуть блокувати терміновий рейс навіть при голоді. Ціль до 20% локальної їжі не підтверджена; аудит 10 і далі відкладено. |
| Routing | Окремий модуль є; метрика не враховує гроші, глобальні профілі агентів/динамічний перерахунок географії відсутні. |
| Каравани | Ризик оцінки одного напрямку, фактичні втрати на всіх сегментах; немає споживання продовольства в дорозі, плата не перераховується при зміні маршруту. Itinerary лише заготовка багатоточкової торгівлі. |
| Демографія | Населення агреговане, немає окремих родинних гаманців, міграції та повноцінного природного життєвого циклу. |
| Продуктивність | Копіювання матриць, щогодинні проходи полів, повторні пошуки графа, журнал Resources можуть бути дорогими. Вимірювань 400×400 і багаторічних прогонів немає. |
| Лабораторія | Resource Lab окрема; інтегрований інспектор офлайн. Живий World Lab, A/B інтегрованого світу та балансування не реалізовані. |
| Валідація | Не підтверджені збірка .NET 8, Godot/Windows, результати тестів та економічна рівновага. |

Приймання: спочатку збірка і модульні тести, потім міжмодульні інваріанти (гроші, маса, час, відсутність дубльованих полів, відмова від угоди без побічних втрат), після цього цільові кейси голоду, нульової генерації нижче посівного порогу, конкуренції караванів, руйнування маршруту та відновлення. Далі серія довгих прогонів з різним seed і дисбалансом стартових ресурсів. Оцінювати траєкторії населення, споживання, запасів, цін, грошового розподілу та торгівлі; вимагати не просто нульового residual, а життєздатності економічного циклу. Не підганяти параметри до одного демонстраційного світу. Числові пороги рівноваги та довжину контрольного вікна ще треба погодити.

## 14. Обов'язкова актуалізація документації

Ця специфікація є частиною вихідної поставки. **Кожна зміна коду, публічного API, конфігурації, типу, одиниці, правила симуляції, структури папок або формату збереження повинна супроводжуватися відповідною зміною цього документа в тій самій ітерації/коміті.** В `dev_history` записуються зміни, причини, зачеплені модулі, рішення без погодження, міграції, виконані перевірки та неперевірене. CODE_INDEX — допоміжний знімок декларацій; його можна генерувати інструментом, але він не замінює пояснення предметного сенсу.

Порядок роботи: прочитати специфікацію та актуальні API → визначити власника стану та межу змін → обговорити зміни контракту вже готового модуля → реалізувати → перевірити → оновити відповідні розділи/приклади/обмеження/версію збережень → записати dev_history → поставити код разом із документацією. Не заявляти про завершену ітерацію без цього. Якщо зміна не зачіпає специфікацію, в dev_history зазначити це явно. Непогоджені або майбутні механіки не описувати як реалізовані. Див. кореневий `AGENTS.md`.

### Джерела всередині поставки

Авторитетні сигнатури: `Engine/Contracts/WorldModule.cs`, `Engine/Models/*/API/*.cs`; алгоритми: відповідні Core-файли та `Engine/Interactions/*.cs`; параметри: JSON у Data і Content. Попередній `Economy-iteration-01.md` збережено як історичне пояснення першої ітерації, його застарілі формулювання (Objects, Economy з маршрутизацією/демографією, перший засів) не переважають цю редакцію. `Resources/Docs/Resource_API.md` та `Architecture_and_Physics.md` — детальна історія NG. Цей документ узгоджує їх з реальним кодом поточного рефакторингу; якщо знайдено розбіжність, зафіксувати її, а не мовчки змінити раніше погоджений закон.

Resource Lab rev2.2 підтримує вибір сумісних пресетів, початкові запаси комірок, перетягування об’єктів, захист ручних змін і крок із точністю до секунди. Редактори залежностей генерації та каналів сховища Economy Iteration 02 доступні в тому самому клієнті. Формат збережень без змін.


## Experimental own-field food exemption (60-day control)
For the diagnostic branch only, a village's food consumption and collection on its own registered fields are exempt from local influence payments. Existing stock/room constraints, household reserves, periodic rent, outside-field payments, prices, physics and trade remain unchanged. Entitlement uses current cell ownership, not resource provenance. No production balance change is approved by this experiment.

## Controlled economy experiments
`Content/Campaigns/EconomyTest/Test01FieldOnly.json` selects `EconomyTest01FieldOnly` terrain preset, standard economy and physics, seed 421, 48×48 map, zero cities, one estate and three villages with 160 people each (40 households under the standard four-person rule). Land is developed by existing rules, not pre-created. The terrain preset differs from EconomyIteration2 only by setting non-field food generation rates to zero (and descriptive metadata). Initial food stocks, other resources, field dependencies and economy rules are retained. The controlled workflow runs 1440 hours, samples every 24 hours and exports the unchanged headless outputs plus run metadata. No engine or save format changes.

## Canonical agricultural cycle (2026-12-09; supersedes prior food intake/rent descriptions)
The village site is the reeve's house, an isolated communal store; its spatial cell confers no right to collect food. `Agriculture.cs` in World.Interactions owns harvest/sowing/food consumption policy. Every RentPeriodHours (legacy name; 168 h) collect the entire stock of each registered field. For each lord rent = opening field stock × normalized local influence × RentFraction (0.25); net goes directly to the village store. Check all recipient storage capacities first; if any cannot fit its share defer the entire field harvest, log HarvestDeferred, leave stock unchanged. Disable harvest-resource generation on successfully harvested fields until sowing. SowingDelayHours (24, strictly between 0 and period) later, top fields up to SeedFoodPerField (14) by explicit transfer from village stores; insufficient seed apportioned by proportional deficit, no creation of food. Newly completed fields top up from their village immediately. Abandoned fields re-enable natural generation. The existing resource API persists the disabled-generation flag; deterministic calendar means no extra schedule state. Old RentBaseline and HouseholdReserveDays are retained for serialized compatibility but no longer used for food harvest. Existing saves switch to the new rules at the next scheduled agricultural event; no historic transactions are reinterpreted. Start new controlled tests at hour zero.
Food consumption every economic tick: all sites consume own isolated stores first; only villages may then consume registered own fields, first above seed norm across all fields, then seed if hungry. No local access fee or extra rent for own consumption. SeedConsumed logged separately. No automatic food intake from settlement cells for any site; non-food intake, payments, trade, tools distribution, influence, terrain profiles and Resource Core unchanged. No new natural-food collection mechanism until separately specified. Harvest, Rent, Sowing, SeedConsumed, HarvestDeferred events record actual transfers (Harvest quantity gross; Rent quantity paid; Sowing quantity transferred). Trade reserve policy is unchanged; no special seed reservation before sowing is added. The field-level capacity deferral and proportional allocation are explicit edge-case implementation decisions. Prior CODE_INDEX method listings are historical. Integration tests added; CI result pending at commit creation.

## Isolated political influence calibration (2026-12-10)
Added test-only `tests/Influence` console runner against public Resource Core APIs, without economy, demography, trade or engine modifications. Test data `Parameters.json`: uniform meadow 91×91, center settlement, 250 m cells, hourly steps, source 80/h, shared capacity 100, initial neutral 30, unchanged InfluenceDemo terrain generation and Model B. Only two active layers (one lord and neutral). Four independent runs override both active layers: control Mobility .12/Decay .01, A .12/.001, B .6/.01, C .12/0. Samples at 0, 24, 100 (existing warmup length), 168, 720, 1440 and 8760 hours from source creation; export full maps, cardinal and annular statistics at 0,1,2,4,8,12,20,40 cells, threshold areas in km² and resource balance. All runs check nonnegative finite state, shared capacity and ledger residual. Uniform landscape and source-centered grid are experimental design decisions, not game balance decisions; finite boundary can affect long-range results. No production preset or save-format changes. CI pending at commit creation.

## Current Windows distribution (2026-12-10)
The root Godot GDScript cart sample is legacy, not a current game client. Dedicated windows-current workflow exports Engine/Models/Resources/Lab via pinned Godot .NET and matching templates, with external writable Data beside ResourceLab.exe, and separately publishes self-contained Economy.Headless with external scenario/model data and WorldInspector. Package startup gate requires RESOURCE_LAB_NG_READY after actual initialization and no logged errors, plus packaged economy 24-hour smoke. No unified GUI for economy exists yet. Core mechanics and production presets unchanged. CI pending.

## Feudal influence calibration data (2026-12-10; supersedes earlier default lord profile values)
User-approved production InfluenceDemo presets: both lord templates influence_a and influence_b use Alpha 0.7 and Decay 0.0025 per hour on every terrain. Permeability: road/bridge 20, settlement 10, field 5, meadow/pasture 2, forest/woodland 1, mountain/swamp 0.5, river 0.1. WorldBuilder uses influence_a for each real lord; Resource Lab uses both templates. Neutral layer entirely unchanged (including Alpha 1, Decay 0.01 and previous terrain permeability). Mobility 0.12, Beta 0.7, Model B, generation, capacity, source strengths, warmup, all switches and Resource Core stability limiter unchanged. River now has positive cell permeability for lord influence; explicit zero-permeability edge barriers still block flows where present. These are calibration inputs, not a demonstrated balanced result. Earlier isolated A/B/C runs remain valid at commit 2d41273e8ff61c6cd06d70e9563cf34f0ecc07dd; rerunning their existing runner against the revised production preset is not a reproduction of that baseline, since it inherits Alpha and terrain permeability and overrides decay/mobility of both layers. Start fresh worlds to apply preset values; existing snapshots retain stored layer definitions. No engine or save format change.

## Controlled economy Test02 (2026-12-10)
Separate scenario Test02Household5 uses current calibrated InfluenceDemo, field-only food generation of Test01, seed 421, 48×48 map and existing development rules. Three villages of exactly 200 people each, 40 intended households per village at five people per household, one estate of 40, one city of 120; 760 initial inhabitants. Separate economy preset Test02Household5 changes only HouseholdPeople from Standard (4→5). Other initial template settings, starting food days, finances, caravans and physical parameters retained. Field registration remains dynamic, not pre-created; actual counts measured. City addition may alter generated site positions even with same seed. Controlled workflow defaults to Test02 for 1440 hours and records exact scenario, economy, terrain and influence presets with simulation results. No changes to mechanics or prior scenario. Runtime results pending.

## Controlled economy Test03 A/B (2026-12-10)
Scenario-authorable optional GenerationSettings.SiteCells dictionary maps every generated site ID to a row-major cell index. WorldGenerator validates complete count, meadow availability, uniqueness and existing minimum separation; null preserves prior procedural placement. This optional JSON property is backward-compatible with older settings/saves; CODE_INDEX is historical. Test03A/B retain seed 421, 48x48 Plains, 250m cells, 60 days, field-only food generation and Standard economy (four persons/household). Both use estate (29,10), city (5,42), villages (25,6), (33,6), (25,14); B adds (33,14). Zero-based coordinates, Euclidean center distances 10km and sqrt(32)*250m=1.414km respectively; existing route graph computes actual travel distance. Same shared site positions and initial random draws; adding a village changes subsequent economic outcomes. Each village 160 people/40 intended households, estate 40, city 120; A 640 people/120 intended households; B 800/160. Both select test-only InfluenceTest03 copied from calibrated InfluenceDemo with lord permeability road/bridge 50, all other terrains doubled; neutral and physics unchanged. No changes to production influence presets or resource/economy rules. Existing Plains has no road/bridge cells in previous run; route graph is not automatically road terrain; no roads added for this test. Controlled CI runs both in parallel and asserts exact coordinates at final sample, archives all input data. Runtime checks pending.

## Controlled economy Test04 A/B: villages only (2026-12-10)
Test04A contains village:1 (160 people, 40 intended households); Test04B adds village:2 (80 people, 20 intended households). Both have no city or estate; Standard economy, 4 people per household, 60 days, 48x48 Plains seed421, field-only food generation, shared village:1 cell313, second village cell321 (2 km straight-line). Optional GenerationSettings.SitePopulations dictionary sets exact initial population for listed site IDs; unlisted sites use original template/random draws, unknown IDs and negative overrides rejected. Population-dependent initial food uses overridden population; fixed template wood/goods/money ranges unchanged (including 350 goods and 50 wood for smaller village). Villages have zero caravan slots as before; no inter-village trade or rent expected, but passive resource diffusion and all other mechanisms remain active. No feudal sources, only neutral influence layer. CI checks actual initial population/site cells, absence of cities, estates, trade/rent/dispatch, final food residual and money conservation; archives full logs and state. No resource/economy mechanics changes. Optional setting backward compatible; CODE_INDEX historical. Runtime pending.

## Controlled economy Test05Tools100 (2026-12-10)
Single 30-day (720 hourly steps) run from Test04A scenario, same one village:1 at cell313 with 160 people and 40 intended households, no estates/cities/caravans. Separate terrain preset EconomyTest05Tools100 changes only goods.settlement.generation from 0 to 100 units/hour (apart from preset metadata). Natural generation targets the map settlement cell, not isolated village storage. Since the only settlement is village:1, only this cell receives the added generation. Retain existing Saturating generation model and settlement goods capacity20: 100/h is the nominal parameter, effective generation depends on opening stock and capacity/overflow rules. Goods diffusion, field dependencies, food generation, initial resources, agricultural cycle and all other mechanics unchanged. Workflow defaults to single Test05, 30 days; final hour assertion uses actual run duration rather than fixed 1440. Static preflight checks exact scenario/profile difference. Runtime pending.

## Controlled economy Test06 A/B (2026-12-10)
Two independent 60-day (1440 hourly steps) runs copied from Test05Tools100 with separate terrain presets EconomyTest06A/B. A changes only food.field.permeability 1→0.1; B retains standard food permeability and triples goods permeability on every terrain (road/bridge/settlement/field/woodland 1→3, forest/meadow/pasture .005→.015, mountain/swamp .001→.003, river 0→0). All other settings unchanged, including village map-cell goods generation100/h with Saturating model and capacity20, initial stocks, one village 160 people/40 intended households, no estate/city/trade, field-only food generation, seed421 and cell313. Interpretation of unspecified goods terrain scope is all terrain types, not Mobility or directional multipliers. CI parallel matrix runs both with exact input-difference preflight; full outputs preserved. No core or canonical preset changes. Runtime pending.

## Controlled economy Test07 A/D/E (2026-12-10)
Three independent 120-day (2880 hourly steps) runs from Test06A. Test07A changes food.field.generation .25→.35 units/h; Test07D changes food.field.minimum (diffusion retention) 14→30, not the sowing requirement or dependency threshold; Test07E changes food.field.permeability .1→.2 and triples goods permeability on every terrain, as in Test06B (zero remains zero). Each scenario retains one village of 160 inhabitants/40 intended households, no estate/city/caravan, seed421, cell313, settlement goods generation100/h with Saturating model and capacity20, and all other baseline parameters. Third variant interpreted as independent Test06A derivative, not cumulative with A or D. Separate scenario and terrain presets, parallel CI, exact input-difference and actual duration checks; existing scenarios and canonical physics unchanged. Runtime pending.

## 15. Economy Graph 0.2 · 2026-12-13

[Архітектура, запуск, одиниці, алгоритми й тестові параметри](ECONOMY_GRAPH.md). Додатковий автономний режим поряд з Economy Iteration 02. Пакети Economy.API та Economy.Core містять окремі простори імен Graph. Композиція посилається на World.Simulator, Routing.Core і Economy.Core. Ресурсний код не змінено. При роботі зі старою конфігурацією лишаються чинними розділи вище. Новий режим не читає старі збереження як власні.

- Незалежні набори ребер Ownership, MarketLink та Road. У конфігурації GraphSetup розділено каталог і сценарій. Опис типу задає доступні дії, допустимі рівні партнерів і рецепти. Фізична траса надходить через IRouteMap. Час у годинах, довжина в км, швидкість у км/год, складність безрозмірна. Кількості й гроші зберігаються як decimal. Заявка ділиться з точністю до 6 знаків, суми округлюються до 8.
- Публічний огляд IGraphEconomy.Inspect повертає копію стану й ринкові показники. Координатор викликає IWorldModule.Tick у момент NextHour. Лабораторія на 127.0.0.1 отримує GET /api/presets, надсилає POST /api/run з одним полем setup або save та 0–120 кроками steps. Сервер повертає save та markets, включно з датами найближчих запланованих польових робіт для об’єктів з полями. Клієнти не поділяють поточний стан.
- WorldSave схеми 1 містить модуль economy.graph версії 2. GraphState зберігає початкову конфігурацію, годину, послідовність угод, рахунки, поля, посівний фонд, активні рейси та останні 1 000 записів журналу. Відновлення перевіряє час, власників, вантажі й замкненість грошей. Міграція v1 описана нижче.
- Окремі перевірки містить Engine/Models/Economy/Tests. Фактичну рівновагу й масштабованість тривалих прогонів не перевірено.

### 15.1. Цикли, календар і стан партії

Виробничий цикл відокремлено від частоти торгів. World Simulator та модуль Resources без змін. Зовнішній каталог Data/Graph/catalog.json задає Recipe.CycleHours як додатне ціле число годин, за відсутності 24. Inputs та Outputs задають кількості за працівника за партію. Зменшення часу при тих самих кількостях прискорює випуск. StepHours залишається дільником 24. Добові раціони й надій не масштабуються зі зміною циклу.

- API/Graph/Definitions.cs містить необов’язковий Site.Calendar типу CropCalendar(PeriodDays, SowDays, HarvestDays). У Core/Graph/Network.cs для полів без перевизначення використовується спільний період Rules.CycleDays, сівба 1, збір в останню добу. Core/Graph/CropSchedule.cs перевіряє унікальність, чергування та межі дат протягом періоду. After(hour) повертає строго майбутні абсолютні години CropDates(NextSow, NextHarvest). Це єдине джерело дат для Step, Exchange та Assessment.Dates в інспекторі. Поля використовують розклад села. Ринковий резерв у добах обмежений ReserveDays і різницею цілих діб між найближчим збором та поточним часом, явна ціль може бути вищою. Погодні ефекти та повноцінний сезонний цикл ще не реалізовані.
- API/Graph/State.cs зберігає в Account.Batch одну активну WorkBatch(Started, Due, Workers) або null. Час у годинах, завантаження працівників у decimal. Рецепт береться з незмінної конфігурації об’єкта. Core/Graph/Workshops.cs належить Step. Гранична кількість працівників обмежена доступною працею і кожним відношенням запасу до витрати. Входи списуються при старті, виходи нараховуються тільки після завершення. Черга всередині кроку відновлюється з партій, порядок визначають година й ідентифікатор. На самій межі кроку відбуваються доставка, добовий надій, готові партії, добове споживання, польові роботи, початок нових партій і торги. Спостереження за станом не просуває час.
- GraphEconomy.Restore перевіряє час початку й завершення, тривалість, доступний персонал. Composition/EconomySession.Load застосовує GraphEconomy.UpgradeV1 до старого збереження перед відновленням. Для стандартної роботи без входів зберігається фаза доби. За відсутності старого обліку незавершеної роботи із сировиною відновлення розпочинає таку партію з моменту збереження. Зворотне відкриття v2 старим модулем забороняє World Simulator.
- Lab/wwwroot надає діалог циклів і місцевий календар у властивостях поселення. Зміни доступні у початковому стані. Точні дати та приклади наведено в [інструкції](ECONOMY_GRAPH.md).

### 15.2. Economy Lab 0.3 · моделі типів і спостереження

Дві точки входу в Lab/wwwroot. Economy.Lab.exe відкриває objects.html із моделлю типів, кореневий URL показує редактор графа. Ті самі GraphEconomy та World Simulator обслуговують обидва клієнти. Параметри типів зберігаються в Data/Studies/standard.json, закони та рецепти в Data/Graph/catalog.json. [Порядок роботи і формула сальдо](ECONOMY_GRAPH.md).

- API/Graph/ModelProfile.cs визначає файл economy.model v1. Catalog.Templates містить шаблон родини та два шаблони поселень. TrialConditions задає лише тестові початкові умови, км, частку впливу, тривалість і режим досліду. Шаблони не містять сценарію. GET /api/model читає зовнішні початкові дані. POST /api/model/study та /api/model/example одержують ModelProfile і повертають StudyResult або початковий GraphSetup. POST /api/model/site приймає NewSite. ModelLibrary.Instantiate використовується і для досліду, і для створення об’єктів редактора.
- POST /api/model/apply приймає ApplyModel. ModelLibrary.Apply переносить Rules, Templates, ціни за ключем та рецепти села й маєтку у сумісний каталог. За замовчуванням зберігаються усі об’єкти. Families замінює параметри родин, Policies замінює обрані рецепти, зайнятість і місцеві ринкові умови, RemoveLocalCalendars прибирає локальні календарі сіл. Кількість господарств і їхні ключі зберігаються. Перед зміною клієнтського стану перевіряються шаблони та весь результат. Нові необов’язкові поля не змінюють схему WorldSave 1 та economy.graph v2. Старі файли використовують попередні правила. Версії до 0.3 не розуміють нових варіантів і не підходять для продовження нових дослідів.
- Правила у Core/Graph/Step.cs. TwoStage зберігає формулу §15.1. Linear додає до базового виходу (BasicGain + FurtherGain × (OptimalTools − BasicTools)) × min(1, забезпечення / OptimalTools). Gross нараховує ренту від повного збору. AfterSeed використовує max(0, збір − початковий посів зібраних полів). AllowSlaughter керує екстреним забоєм. Ці перемикачі типово дорівнюють TwoStage, Gross і true. У CropSchedule пріоритет має локальний календар, далі Rules.DefaultCalendar, потім CycleDays.
- Для вимірювань API/Graph/State.cs додає Watch і Reading. EconomySession приймає необов’язкову ціль. Step та Observation.cs реєструють господарські потоки до обрізання журналу. IGraphEconomy.ReadWatch видає копію останнього вимірювання. Після відновлення події минулого кроку не дублюються. Вимірювання не є частиною збереження. Порівняння із запуском без спостереження перевіряє рівність станів.
- POST /api/study приймає StudyRequest для початкових умов конкретного графа. Composition/ObjectStudy.cs обмежує зовнішні зв’язки, або залишає увесь граф. У першому режимі село працює без торгівлі з пасивними одержувачами ренти. Одиночна родина отримує сільський склад з кінцевими запасами. Для маєтку можна залишити села-джерела ренти з власними ремеслами. Щокрокову історію для 1–730 діб створює окремий сеанс. Сальдо й невидані пайки розраховуються в C#, графік і перемотування в клієнті. Графова модель світу не набуває залежності від лабораторії.

### 15.3. Перенесення моделі у граф · 2026-12-14

ModelLibrary.Example та Apply записують назву моделі в необов’язкове Catalog.ProfileName. Редактор показує її поруч із назвою світу. Поле зберігається разом з каталогом у GraphSetup та WorldSave і не бере участі в обчисленнях. Воно позначає походження параметрів, локальне редагування не перейменовує модель. Раніші файли без поля відкриваються як раніше. У Lab/wwwroot/lab.js редактор «Цикли» показує успадкований спільний календар, дозволяє змінювати його дати або повертатися до простого періоду. Внутрішні вікна використовують openDialog, а «Дослідити» відкриває окрему вкладку через браузерний window.open. Передаються початкові умови графа разом із чинними правилами.
