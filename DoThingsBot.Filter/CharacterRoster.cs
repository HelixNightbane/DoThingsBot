using System;

namespace DoThingsBot.Filter
{
    public sealed class CharacterRoster
    {
        public uint TotalSlots { get; set; }

        public string[] Characters { get; set; }

        public DateTime CapturedAtUtc { get; set; }
    }
}