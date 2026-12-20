
using System;
using System.Collections.Generic;
using System.Linq;

namespace DoThingsBot.Accounts
{
    public sealed class LostItemEntry
    {
        public string Customer { get; set; }

        public int ItemId { get; set; }

        public string ItemName { get; set; }
    }

    public sealed class CharacterLostItemsSnapshot
    {
        public DateTime CapturedAtUtc { get; set; }

        public List<LostItemEntry> Items { get; set; }
            = new List<LostItemEntry>();

        public int GetCount(string customer)
        {
            return Items.Count(i =>
                string.Equals(
                    i.Customer,
                    customer,
                    StringComparison.OrdinalIgnoreCase));
        }
    }
}
