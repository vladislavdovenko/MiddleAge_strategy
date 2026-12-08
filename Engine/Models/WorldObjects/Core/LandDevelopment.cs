using WorldObjects.API;
namespace WorldObjects.Core;
internal static class LandDevelopment {
 public static int Desired(Site site,LandPolicy p)=>(int)Math.Ceiling(site.Population/(double)p.HouseholdPeople);
 public static int People(Site site,int index,LandPolicy p)=>Math.Clamp(site.Population-index*p.HouseholdPeople,0,p.HouseholdPeople);
 public static double Duration(double distance,LandPolicy p)=>Math.Max(1,Math.Ceiling(distance*p.HoursPerCell));
 public static LandCandidate[] Candidates(int w,int h,string[] map,LandPolicy p,Site[] villages,HashSet<int> occupied){var list=new List<LandCandidate>();foreach(var v in villages){int cx=v.Cell%w,cy=v.Cell/w;for(int y=Math.Max(0,cy-p.RadiusCells);y<=Math.Min(h-1,cy+p.RadiusCells);y++)for(int x=Math.Max(0,cx-p.RadiusCells);x<=Math.Min(w-1,cx+p.RadiusCells);x++){int c=y*w+x;if(occupied.Contains(c)||map[c]!=p.SourceTerrain)continue;double d=Math.Sqrt((double)(x-cx)*(x-cx)+(double)(y-cy)*(y-cy));if(d>0&&d<=p.RadiusCells)list.Add(new(v.Id,c,d));}}return list.OrderBy(c=>c.Distance).ThenBy(c=>c.Cell).ThenBy(c=>c.VillageId,StringComparer.Ordinal).ToArray();}
}
