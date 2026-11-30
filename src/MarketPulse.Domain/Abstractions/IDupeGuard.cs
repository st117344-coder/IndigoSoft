using MarketPulse.Domain.Models;

namespace MarketPulse.Domain.Abstractions;

public interface IDupeGuard
{
    bool Admit(PricePrint print);
}
