using WorldObjects.API;
namespace WorldObjects.Core;
internal static class Demographics {
 public static (int Population,Demography State,PopulationChange Change) Review(int population,Demography d,DemographicPolicy p){
 if(population==0)return (0,d with{Need=0,Fed=0},new(d.SiteId,0,0,0));
 double deficit=d.Need<=0?0:Math.Clamp(1-d.Fed/d.Need,0,1);double hunger=Math.Max(0,d.HungerDays+(deficit>1e-6?deficit:-1));double fed=deficit>1e-6?0:d.FedDays+1;
 double death=d.DeathCarry+(hunger>=p.HungerGraceDays&&deficit>0?population*p.HungerDeathPerDay*deficit:0);int deaths=Math.Min(population,(int)Math.Floor(death));death-=deaths;double birth=d.BirthCarry+(fed>=p.GrowthAfterFedDays?population*p.GrowthPerYear/365:0);int births=deaths==population?0:(int)Math.Floor(birth);birth-=births;
 return (population-deaths+births,d with{Need=0,Fed=0,HungerDays=hunger,FedDays=fed,BirthCarry=birth,DeathCarry=death,Births=d.Births+births,Deaths=d.Deaths+deaths},new(d.SiteId,births,deaths,deficit));}
}
