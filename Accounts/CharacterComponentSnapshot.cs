using System;
using System.Collections.Generic;

namespace DoThingsBot.Accounts
{
    public class CharacterComponentSnapshot
    {
        public DateTime CapturedAtUtc { get; set; }

        public List<ComponentInventoryEntry> Components { get; set; }
            = new List<ComponentInventoryEntry>();
    }

    public class ComponentInventoryEntry
    {
        public string Name { get; set; }

        public int Count { get; set; }

        public int LowWarning { get; set; }

        public bool IsLow()
        {
            return LowWarning > 0 && Count <= LowWarning;
        }
    }
}