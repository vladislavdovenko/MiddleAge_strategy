using Resources.API;
namespace Resources.Support;
public record GenerationRule(string TerrainId,double Weight,double Clustering=1);
public record LandscapePreset(string Id,string Name,string Description,int RegionSize,GenerationRule[] Rules,bool River=false);
public static class MapGenerator
{
    // Small independent laboratory generator. Not the future campaign WorldGenerator.
    // Each type is data driven; no terrain names or indices embedded in the algorithm.
    public static string[] Generate(int w,int h,int seed,GenerationRule[] rules,int regionSize){if(w<=0||h<=0||regionSize<=0||rules.Length==0||rules.Any(r=>!double.IsFinite(r.Weight)||r.Weight<0||!double.IsFinite(r.Clustering)||r.Clustering<0)||rules.Sum(r=>r.Weight)<=0||!double.IsFinite(rules.Sum(r=>r.Weight))||rules.Select(r=>r.TerrainId).Distinct().Count()!=rules.Length)throw new ArgumentException("Invalid generation configuration");var ordered=rules.OrderBy(r=>r.TerrainId,StringComparer.Ordinal).ToArray();var output=new string[checked(w*h)];
        static double RandomAt(int seed,int x,int y,int channel){unchecked{uint a=(uint)seed^((uint)x*0x9E3779B9u)^((uint)y*0x85EBCA6Bu)^((uint)channel*0xC2B2AE35u);a^=a>>16;a*=0x7FEB352Du;a^=a>>15;a*=0x846CA68Bu;a^=a>>16;return (a+0.5)/4294967296.0;}}
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){int best=0;double high=double.NegativeInfinity;for(int i=0;i<ordered.Length;i++){var r=ordered[i];if(r.Weight==0)continue;int size=Math.Max(1,(int)Math.Clamp(regionSize*r.Clustering,1,100000));int gx=x/size,gy=y/size;double fx=(double)(x%size)/size,fy=(double)(y%size)/size;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);double n00=RandomAt(seed,gx,gy,i),n10=RandomAt(seed,gx+1,gy,i),n01=RandomAt(seed,gx,gy+1,i),n11=RandomAt(seed,gx+1,gy+1,i);double v=(n00*(1-fx)+n10*fx)*(1-fy)+(n01*(1-fx)+n11*fx)*fy;double score=Math.Log(r.Weight)-Math.Log(-Math.Log(Math.Clamp(v,1e-9,1-1e-9)));if(score>high){high=score;best=i;}}output[y*w+x]=ordered[best].TerrainId;}return output;}
    public static string[] GenerateLandscape(int w,int h,int seed,LandscapePreset preset,string[] terrainIds){
        var map=Generate(w,h,seed,preset.Rules,preset.RegionSize);
        if(preset.River&&terrainIds.Contains("river")){
            // Continuous, four-connected river across the map, with deterministic seed phase.
            int previous=w/2; double phase=(seed%997)*.031;
            for(int y=0;y<h;y++){int x=(int)Math.Clamp(w*.5+w*.16*Math.Sin(y/(double)Math.Max(1,h)*6.28+phase),0,w-1);for(int k=Math.Min(previous,x);k<=Math.Max(previous,x);k++)map[y*w+k]="river";previous=x;}
        }return map;
    }
    public static string[] DecodeRgb(byte[] rgb,TerrainType[] terrains,int width,int height){if(rgb.Length!=checked(width*height*3))throw new ArgumentException("RGB buffer length");var colors=terrains.ToDictionary(t=>Convert.ToInt32(t.Color[1..],16),t=>t.Id);var map=new string[width*height];for(int i=0;i<map.Length;i++){int c=(rgb[i*3]<<16)|(rgb[i*3+1]<<8)|rgb[i*3+2];if(!colors.TryGetValue(c,out string? id))throw new InvalidDataException($"Unknown pixel #{c:X6} at {i%width},{i/width}");map[i]=id;}return map;}
    public static byte[] EncodeRgb(string[] map,TerrainType[] terrains){var colors=terrains.ToDictionary(t=>t.Id,t=>Convert.ToInt32(t.Color[1..],16));var rgb=new byte[checked(map.Length*3)];for(int i=0;i<map.Length;i++){int c=colors[map[i]];rgb[i*3]=(byte)(c>>16);rgb[i*3+1]=(byte)(c>>8);rgb[i*3+2]=(byte)c;}return rgb;}
}
