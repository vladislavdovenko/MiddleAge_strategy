using Economy.API;
namespace Knowledge.API;
public record MarketMessage(string RecipientId,MarketReport Report,double DeliveryHour,long Sequence);
public record KnownMarket(string ObserverId,MarketReport Report,double ReceivedHour);
public record KnowledgeState(MarketMessage[] Pending,KnownMarket[] Known,long Sequence);
public interface IKnowledgeModel
{
    void Send(string recipient,MarketReport report,double deliveryHour);
    void Receive(string recipient,MarketReport report,double receivedHour);
    KnownMarket[] Known(string observer);
    MarketMessage[] Pending();
}
