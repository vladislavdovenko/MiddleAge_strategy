namespace WorldObjects.API;
public enum SiteKind { City,Village,Estate }
public record Site(string Id,SiteKind Kind,string Name,int Cell,double X,double Y,int Population,int CaravanSlots,string? OwnerId,double StorageCapacity,string? DefinitionId=null);
public record Field(int Cell,string VillageId,double CreatedHour);
public record Development(int Cell,string VillageId,double StartedHour,double DueHour,double FoodCost);
public record Demography(string SiteId,double Need=0,double Fed=0,double HungerDays=0,double FedDays=0,double BirthCarry=0,double DeathCarry=0,long Births=0,long Deaths=0);
public record DemographicPolicy(double HungerGraceDays,double HungerDeathPerDay,double GrowthAfterFedDays,double GrowthPerYear);
public record PopulationChange(string SiteId,int Births,int Deaths,double Deficit);
public record LandPolicy(int HouseholdPeople,int RadiusCells,double FoodCost,double HoursPerCell,double ReserveDays,string SourceTerrain,string FieldTerrain);
public record LandCandidate(string VillageId,int Cell,double Distance);
public record ProductionRecipe(string Id,Dictionary<string,double> InputsPerPersonDay,Dictionary<string,double> OutputsPerPersonDay,bool ScaleByNutrition=true);
public record SiteDefinition(string Id,bool DevelopsLand,bool GeneratesInfluence,bool ReceivesRent,string[] PreferredExports,string[] Purchases,Dictionary<string,double> ConsumptionPerPersonDay,Dictionary<string,double> FixedDemandPerDay,Dictionary<string,double> DemandPerDependentFamilyDay,ProductionRecipe[] Production);
public record ObjectStateData(Site[] Sites,Field[] Fields,Development[] Pending,Demography[] Demography,SiteDefinition[] Definitions);
public interface IObjectModel
{
    SiteDefinition Definition(string siteId);
    Site[] Sites(); Site Get(string id); Field[] Fields(); Development[] Pending();
    Demography GetDemography(string site); Demography[] Demographics(); void RecordNutrition(string site,double need,double fed); PopulationChange ReviewPopulation(string site,DemographicPolicy policy);
    int DesiredFields(Site site,LandPolicy policy); int FamilyPeople(Site site,int index,LandPolicy policy); LandCandidate[] LandCandidates(int width,int height,string[] terrain,LandPolicy policy,Site[] villages); double DevelopmentDuration(double distance,LandPolicy policy);
    void SetPopulation(string id,int population);
    bool TryStartDevelopment(Development development);
    void CompleteDevelopment(int cell,double hour);
    void CancelDevelopment(int cell);
    void AbandonField(int cell);
}
