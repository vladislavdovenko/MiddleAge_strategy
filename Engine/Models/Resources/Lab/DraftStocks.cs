using Godot;
using Resources.API;

namespace ResourceLabNG;

public partial class Main
{
    private readonly Dictionary<(int Cell, string Resource), double> draftStocks = new();
    private bool manuallyEdited;
    private void ReplaceDraft(Action action)
    {
        if (!manuallyEdited && setupObjects.Count == 0) { action(); return; }
        var dialog = new ConfirmationDialog {
            Title = "Замінити чернетку?",
            DialogText = "Нова карта замінить намальовану місцевість, об’єкти й початкові запаси.",
            OkButtonText = "Замінити карту", CancelButtonText = "Залишити чернетку"
        };
        AddChild(dialog);
        dialog.Confirmed += () => { dialog.QueueFree(); Guard(action); };
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered();
    }

    private void EditDraftCell()
    {
        int cell = setupCanvas.Selected;
        if (cell < 0 || cell >= setupMap.Length) return;
        Dialog($"Початкові умови · ({cell % mapW}, {cell / mapW})", (body, window) => {
            var scroll = Scroll(body);
            var form = Col(scroll, true);
            form.AddChild(Text("Початковий запас", 22));
            var fields = new GridContainer { Columns = 3 };
            form.AddChild(fields);
            var amounts = new Dictionary<string, (SpinBox Spin, CheckBox Override)>();
            foreach (var id in terrain.ResourceIds) {
                var resource = resourceCatalog.First(r => r.Id == id);
                var use = new CheckBox { Text = resource.Name, TooltipText = "Власний запас замість початкового значення типу місцевості" };
                fields.AddChild(use);
                var custom = draftStocks.TryGetValue((cell,id), out var value);
                use.ButtonPressed = custom;
                var field = Num(fields, custom ? value : terrain.Profiles[id][setupMap[cell]].Initial, 0, 1e12, .001);
                field.Editable = custom;
                use.Toggled += enabled => field.Editable = enabled;
                fields.AddChild(Text(resource.Unit));
                amounts[id] = (field, use);
            }
            var actions = Row(body);
            Btn(actions, "Застосувати", () => {
                foreach (var (id,field) in amounts) {
                    if (field.Override.ButtonPressed) draftStocks[(cell,id)] = field.Spin.Value;
                    else draftStocks.Remove((cell,id));
                }
                manuallyEdited = true;
                window.QueueFree();
            });
            Btn(actions, "Скасувати", window.QueueFree);
        }, 540, 580);
    }

    private WorldDefinition WithDraftStocks(WorldDefinition world)
    {
        var initial = new Dictionary<string,double[]>();
        foreach (var group in draftStocks.GroupBy(item => item.Key.Resource)) {
            var layer = world.Layers.FirstOrDefault(l => l.ResourceId == group.Key)
                ?? throw new InvalidOperationException($"Початковий запас використовує ресурс {group.Key}, відсутній у вибраному наборі.");
            var values = world.TerrainIds.Select(id => layer.TerrainProfiles[id].Initial).ToArray();
            foreach (var item in group) values[item.Key.Cell] = item.Value;
            initial.Add(group.Key, values);
        }
        return world with { InitialStocks = initial };
    }
}
