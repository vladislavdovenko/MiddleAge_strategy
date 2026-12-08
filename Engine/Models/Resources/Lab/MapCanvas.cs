using Godot;
using Resources.API;
namespace ResourceLabNG;
public partial class MapCanvas : Control
{
    private ImageTexture? texture;
    private int width,height;
    private int[] markers=[];
    private ObjectState[] editableObjects=[];
    private Dictionary<string,string> objectNames=new();
    private string? draggingObject, selectedObject;
    private int dragCell=-1;
    public event Action<string,int>? ObjectDropped,ObjectMoved;
    public event Action<string>? ObjectChosen;
    public void SetEditableObjects(ObjectState[] objects,ObjectDefinition[] types,string? selection){selectedObject=selection;editableObjects=objects;objectNames=types.ToDictionary(t=>t.Id,t=>t.Name);QueueRedraw();}
    public override bool _CanDropData(Vector2 atPosition,Variant data)=>ObjectDropped!=null&&data.VariantType==Variant.Type.String&&data.AsString().StartsWith("resource-object:")&&Hit(atPosition)>=0;
    public override void _DropData(Vector2 atPosition,Variant data){if(_CanDropData(atPosition,data))ObjectDropped?.Invoke(data.AsString()[16..],Hit(atPosition));}
    private ObjectState? HitObject(Vector2 point){if(width<=0||height<=0)return null;var r=MapRect();var size=new Vector2(r.Size.X/width,r.Size.Y/height);var close=editableObjects
            .Select(o=>(obj:o, distance:point.DistanceTo(r.Position+new Vector2((o.Cell%width+.5f)*size.X,(o.Cell/width+.5f)*size.Y))))
            .Where(candidate=>candidate.distance<=10)
            .OrderBy(candidate=>candidate.distance).ToArray();
        if(close.Length==0)return null;
        var stack=close.Where(candidate=>candidate.obj.Cell==close[0].obj.Cell).Select(candidate=>candidate.obj).ToArray();
        int previous=Array.FindIndex(stack,o=>o.Id==selectedObject);
        return stack[(previous+1)%stack.Length];}

    private FlowSample[] flows=[];
    private Vector2 pan=Vector2.Zero;
    private float zoom=1;
    public int Selected {get;private set;}=-1;
    public bool PaintMode {get;set;}
    public event Action<int>? CellChosen;
    public event Action<int>? CellPainted;
    public event Action<Vector2,float>? CameraChanged;
    public override void _Ready(){MouseFilter=MouseFilterEnum.Stop;TextureFilter=TextureFilterEnum.Nearest;ClipContents=true;CustomMinimumSize=new(200,200);SizeFlagsHorizontal=SizeFlags.ExpandFill;SizeFlagsVertical=SizeFlags.ExpandFill;Resized+=QueueRedraw;}
    public void SetCamera(Vector2 p,float z){pan=p;zoom=z;QueueRedraw();}
    public void ResetCamera(){SetCamera(Vector2.Zero,1);CameraChanged?.Invoke(pan,zoom);}
    public void Select(int cell){Selected=cell;QueueRedraw();}
    public void UpdateMap(int w,int h,string[] types,TerrainType[] catalog,double[]? values=null,double heatMax=100,bool difference=false){width=w;height=h;var colors=catalog.ToDictionary(t=>t.Id,t=>new Color(t.Color));var rgba=new byte[checked(w*h*4)];for(int i=0;i<w*h;i++){Color c=colors[types[i]];if(values!=null){float t=(float)Math.Clamp(Math.Abs(values[i])/Math.Max(heatMax,1e-12),0,1);c=difference?new Color("#1B2533").Lerp(values[i]>=0?new Color("#F3B65C"):new Color("#589AE5"),t):c.Lerp(new Color("#FFDB74"),t);}int j=i*4;rgba[j]=(byte)Math.Round(c.R*255);rgba[j+1]=(byte)Math.Round(c.G*255);rgba[j+2]=(byte)Math.Round(c.B*255);rgba[j+3]=255;}using var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,rgba);if(texture==null||texture.GetWidth()!=w||texture.GetHeight()!=h)texture=ImageTexture.CreateFromImage(image);else texture.Update(image);QueueRedraw();}
    public void SetOverlays(int[] objectCells,FlowSample[] samples){markers=objectCells;flows=samples;QueueRedraw();}
    public void UpdateInfluence(int w,int h,ResourceType[] resources,Dictionary<string,double[]> values,double capacity){width=w;height=h;var rgba=new byte[checked(w*h*4)];var colors=resources.ToDictionary(r=>r.Id,r=>new Color(r.Color));for(int i=0;i<w*h;i++){double sum=values.Values.Sum(a=>a[i]);double intensity=Math.Clamp(sum/capacity,0,1);var c=new Color("#131B25");if(sum>0){double rr=0,gg=0,bb=0;foreach(var (id,a) in values){double share=a[i]/sum;rr+=colors[id].R*share;gg+=colors[id].G*share;bb+=colors[id].B*share;}c=c.Lerp(new Color((float)rr,(float)gg,(float)bb),(float)intensity);}rgba[i*4]=(byte)Math.Round(c.R*255);rgba[i*4+1]=(byte)Math.Round(c.G*255);rgba[i*4+2]=(byte)Math.Round(c.B*255);rgba[i*4+3]=255;}using var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,rgba);if(texture==null||texture.GetWidth()!=w||texture.GetHeight()!=h)texture=ImageTexture.CreateFromImage(image);else texture.Update(image);QueueRedraw();}
    private Rect2 MapRect(){float scale=Math.Min(Size.X/Math.Max(1,width),Size.Y/Math.Max(1,height))*zoom;var ext=new Vector2(width,height)*scale;return new Rect2((Size-ext)/2+pan,ext);}
    private int Hit(Vector2 p){if(width==0||height==0)return -1;var r=MapRect();if(!r.HasPoint(p))return -1;int x=(int)((p.X-r.Position.X)/r.Size.X*width),y=(int)((p.Y-r.Position.Y)/r.Size.Y*height);return x>=0&&x<width&&y>=0&&y<height?y*width+x:-1;}
    public override void _Draw(){DrawRect(new Rect2(Vector2.Zero,Size),new Color("#131B25"));if(texture==null)return;var r=MapRect();DrawTextureRect(texture,r,false);var cellSize=new Vector2(r.Size.X/width,r.Size.Y/height);Vector2 Center(int i)=>r.Position+new Vector2((i%width+.5f)*cellSize.X,(i/width+.5f)*cellSize.Y);if(cellSize.X>=4&&cellSize.Y>=4){foreach(var i in markers)if(i>=0&&i<width*height)DrawCircle(Center(i),Math.Clamp(cellSize.X*.22f,2,6),new Color("#FFFFFF"));foreach(var f in flows){var a=Center(f.From);var b=Center(f.To);var dir=(b-a).Normalized();var end=a+(b-a)*.75f;var c=new Color(.796f,.91f,1,.8f);DrawLine(a,end,c,1.3f,true);var side=new Vector2(-dir.Y,dir.X);DrawLine(end,end-dir*4+side*2,c,1.3f,true);DrawLine(end,end-dir*4-side*2,c,1.3f,true);}}foreach(var stack in editableObjects.GroupBy(o=>o.Id==draggingObject&&dragCell>=0?dragCell:o.Cell)){
        int i=stack.Key;
        if(i<0||i>=width*height)continue;
        var o=stack.FirstOrDefault(item=>item.Id==selectedObject)??stack.First();
        var center=Center(i);
        var col=new Color(o.Id==selectedObject?"#A6D8BF":"#26313A");
        DrawCircle(center,8,col);
        DrawArc(center,8,0,Mathf.Tau,24,new Color("#DBECE0"),1.5f,true);
        string label=objectNames.GetValueOrDefault(o.TypeId,o.TypeId);
        if(stack.Count()>1)label+=$" ×{stack.Count()}";
        DrawString(ThemeDB.FallbackFont,center+new Vector2(12,-5),label,HorizontalAlignment.Left,-1,13,Colors.White);
    }if(Selected>=0&&Selected<width*height){var step=new Vector2(r.Size.X/width,r.Size.Y/height);var pos=r.Position+new Vector2(Selected%width*step.X,Selected/width*step.Y);DrawRect(new Rect2(pos,step),Colors.White,false,2);}}
    public override void _GuiInput(InputEvent ev){
        if(ev is InputEventMouseButton ob&&ob.ButtonIndex==MouseButton.Left){
            if(ob.Pressed&&HitObject(ob.Position) is ObjectState obj){draggingObject=obj.Id;selectedObject=obj.Id;dragCell=obj.Cell;Select(obj.Cell);ObjectChosen?.Invoke(obj.Id);QueueRedraw();AcceptEvent();return;}
            if(!ob.Pressed&&draggingObject!=null){var id=draggingObject;draggingObject=null;dragCell=-1;int cell=Hit(ob.Position);if(cell>=0){Select(cell);ObjectMoved?.Invoke(id,cell);}QueueRedraw();AcceptEvent();return;}
        }
        if(ev is InputEventMouseMotion om&&draggingObject!=null){dragCell=Hit(om.Position);QueueRedraw();AcceptEvent();return;}
if(ev is InputEventMouseButton b&&b.Pressed){if(b.ButtonIndex==MouseButton.WheelUp||b.ButtonIndex==MouseButton.WheelDown){var r=MapRect();var anchor=(b.Position-r.Position)/r.Size;zoom=Math.Clamp(zoom*(b.ButtonIndex==MouseButton.WheelUp?1.2f:1/1.2f),.5f,200);var n=MapRect();pan+=b.Position-(n.Position+n.Size*anchor);QueueRedraw();CameraChanged?.Invoke(pan,zoom);AcceptEvent();return;}if(b.ButtonIndex==MouseButton.Left){int i=Hit(b.Position);if(i>=0){selectedObject=null;Select(i);CellChosen?.Invoke(i);if(PaintMode)CellPainted?.Invoke(i);}AcceptEvent();}}else if(ev is InputEventMouseMotion m){if((m.ButtonMask&MouseButtonMask.Middle)!=0||(m.ButtonMask&MouseButtonMask.Right)!=0){pan+=m.Relative;QueueRedraw();CameraChanged?.Invoke(pan,zoom);AcceptEvent();}else if(PaintMode&&(m.ButtonMask&MouseButtonMask.Left)!=0){int i=Hit(m.Position);if(i>=0&&i!=Selected){Select(i);CellPainted?.Invoke(i);}AcceptEvent();}}}
}
