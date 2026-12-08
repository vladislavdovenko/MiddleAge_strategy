using Godot;
using Resources.Support;
namespace ResourceLabNG;
public partial class HistoryGraph : Control
{
    public HistoryPoint[] A=[]; public HistoryPoint[] B=[];
    public string Metric="Stock";
    public override void _Ready(){CustomMinimumSize=new(400,260);SizeFlagsHorizontal=SizeFlags.ExpandFill;SizeFlagsVertical=SizeFlags.ExpandFill;Resized+=QueueRedraw;}
    private double Y(HistoryPoint p)=>Metric switch{"Generation"=>p.Generated,"Consumption"=>p.Consumed,"Losses"=>p.Lost,"Displacement"=>p.Displaced,"Residual"=>p.Residual,_=>p.Field+p.Storage};
    public override void _Draw(){DrawRect(new Rect2(Vector2.Zero,Size),new Color("#121C28"));var all=A.Concat(B).ToArray();if(all.Length==0)return;var font=ThemeDB.FallbackFont;float left=76,top=20,right=Math.Max(left+1,Size.X-18),bottom=Math.Max(top+1,Size.Y-35);double minX=all.Min(p=>p.Hour),maxX=all.Max(p=>p.Hour),minY=Math.Min(0,all.Min(Y)),maxY=all.Max(Y);if(maxY<=minY)maxY=minY+1;if(maxX<=minX)maxX=minX+1;for(int k=0;k<=5;k++){float y=bottom-(bottom-top)*k/5;DrawLine(new(left,y),new(right,y),new Color("#293749"));DrawString(font,new(8,y+4),(minY+(maxY-minY)*k/5).ToString("G4"),fontSize:12,modulate:new Color("#A8B6C4"));}for(int k=0;k<=5;k++){float x=left+(right-left)*k/5;DrawString(font,new(x-10,bottom+20),(minX+(maxX-minX)*k/5).ToString("G4"),fontSize:12,modulate:new Color("#A8B6C4"));}void Plot(HistoryPoint[] s,Color c){var points=s.Select(p=>new Vector2(left+(right-left)*(float)((p.Hour-minX)/(maxX-minX)),bottom-(bottom-top)*(float)((Y(p)-minY)/(maxY-minY)))).ToArray();if(points.Length>1)DrawPolyline(points,c,2,true);else if(points.Length==1)DrawCircle(points[0],3,c);}Plot(A,new Color("#58A5FF"));Plot(B,new Color("#EAB46F"));}
}
