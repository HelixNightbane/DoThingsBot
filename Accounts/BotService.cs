using System;

namespace DoThingsBot.Accounts
{
    [Flags]
    public enum BotService
    {
        None = 0,
        Receptionist = 1 << 0,
        Tinkering = 1 << 1,
        Alchemy = 1 << 2,
        Cooking = 1 << 3,
        Fletching = 1 << 4,
        Brilliance = 1 << 5,
        Stock = 1 << 6,
        Portals = 1 << 7,
        Buffing = 1 << 8,
        InfiniteRations = 1 << 9,
        InfiniteLeather = 1 << 10,
        InfiniteDye = 1 << 11
    }
}