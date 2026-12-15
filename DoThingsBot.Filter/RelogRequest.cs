using System;
namespace DoThingsBot.Filter {
    public sealed class RelogRequest {
        public string RequestId { get; set; }
        public string CharacterName { get; set; }
        public string ServerName { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public int DelaySeconds { get; set; }
        public string JobId { get; set; }
    }
}
