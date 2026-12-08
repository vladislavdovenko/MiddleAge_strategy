# Resource API: інтеграційний контракт NG

Реалізація `Resources.Core.ResourceModel` internal. `Resources.Core.ResourceModelFactory` — єдина точка композиції. Зовнішні системи використовують `Resources.API.IResourceModel` або `IResourceModelFactory`. У контрактах лише C# типи; не Godot Node/Variant/Color/Expression. Модель має екземплярний стан. Повернені масиви, snapshots, профілі та об'єкти — копії або immutable records; caller-owned вхідні набори копіюються.

```csharp
IResourceModel model = factory.Create(worldDefinition);
model.CriticalEvent += e => centralQueue.Enqueue(e); // тільки enqueue, не змінювати модель у callback
// 14:15 модельного часу
model.AdvanceTo(14.25);
model.SetGenerationEnabled(cell, "wood", false);
model.AddResource(cell, "food", 30, "transfer from warehouse #17");
model.SetCellProperty(cell, "wood", Property.Generation, 0.2);
model.AddModifier(new Modifier("drought_1", "water", affectedCells,
    Property.Generation, ModifierOperation.Multiply, 0.2, 15, 39));
var report = model.AdvanceUntilCriticalOr(16);
// report.Hour can be before 16; handle event on coordinated boundary
var save = model.CaptureState();
IResourceModel restored = factory.Restore(save);
```

Це ілюстрація викликів, а не код центрального модуля. `worldDefinition`, `factory`, `centralQueue`, `cell`, `affectedCells` забезпечує композиція/World Simulator. Час 14.25 — 14:15. `AdvanceTo` відмовляється йти назад. Central module має просуватися послідовно до відповідної часової межі і тільки тоді викликати команду. Не передавати команди заднім числом. Наявна реалізація підтримує однопотокову координацію; методи не thread safe. Майбутня паралельність не реалізується цим кроком.

## API поверхні

- **Читання:** Hour, NextUpdateHour, StepHours, Width, Height; GetTerrains/Resources/TerrainIds/Profiles/ObjectTypes/Objects/Modifiers/InfluenceGroups; GetCell (base/effective/Physics/current generation), GetStocks, GetLastFlows, GetSummary (поле, ізольований запас, ledger, residual), ReadEvents(afterSequence).
- **Час:** AdvanceTo (довести до цілі), AdvanceUntilCriticalOr (до цілі або першого commit із критичним сигналом).
- **Запаси:** AddResource, RemoveResource, SetResourceStock, TransferResource. Недостатня кількість — відмова. Надходження/вилучення враховуються в ExternalIn/Out. Причина зовнішньої операції обов'язкова за договором координатора; джерело матеріалу визначає центральний модуль, а не довільне правило Core.
- **Комірки:** SetCellType (зберігає запас), SetCellProperty, ClearCellProperty, SetGenerationEnabled. Глобальний тип/пресет не мутує при локальній зміні.
- **Фізика:** SetPhysics, SetMechanicEnabled (null resourceId — всі шари), ApplyProfiles. Моделі дифузії A/B/C/Blend/Custom; генерація Constant/Saturating. Перевіряється вся сумісність профілів.
- **Впливи:** AddModifier, RemoveModifier; AddInfluenceGroup, RemoveInfluenceGroup. Group має спільну ємність і перелік полів; пропорційне абсолютне витіснення зараз експериментальне.
- **Об'єкти:** RegisterObjectType, ApplyObjectTypes, CreateObject, RemoveObject, SetObjectEnabled, SetObjectEfficiency; GetStored, StoreResource, ReleaseResource. Багато входів/виходів, незалежні склади; не можна випадково знищити непорожній склад.
- **Географічний зв'язок:** SetEdge(direction, multiplier); multiplier 0 — закрити, 1 — базовий. SetTransfer/RemoveTransfer — автоматична передача за ставкою; ручна TransferResource атомарна всередині моделі.
- **Events:** SetLowStockEvent(resource,threshold or null); CriticalEvent callback після завершеного commit, тільки на перетині порога згори. ReadEvents дозволяє дочитати за курсором. Помилка callback не відкачує вже завершену фізику, реєструється EventDeliveryFailed; повторна обробка має спиратися на event sequence. Сигнал є фактом, не рішенням про поведінку. Немає спеціалізованих подій міста, війни, пожежі, голоду NPC. Їх визначають інші модулі.
- **Persistence:** CaptureState, Fork, factory.Restore. Світ можна зберегти на спільний модельний момент. Збереження не запускає нову симуляцію і не перезаписує пресети.

Міжмодульна атомарність (наприклад, гроші за зерно) не реалізована у Resource Core. Central Interactions повинні перевіряти передумови обох модулів і забезпечувати атомарну операцію. Модель відповідає лише за власний баланс.
