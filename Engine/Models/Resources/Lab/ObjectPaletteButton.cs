using Godot;
namespace ResourceLabNG;
public partial class ObjectPaletteButton : Button
{
    public string TypeId {get;set;}="";
    public override Variant _GetDragData(Vector2 atPosition)
    {
        var preview=new Label{Text=Text,MouseFilter=MouseFilterEnum.Ignore};
        SetDragPreview(preview);
        return "resource-object:"+TypeId;
    }
}
