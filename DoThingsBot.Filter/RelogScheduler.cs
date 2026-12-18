using System;
namespace DoThingsBot.Filter {
    public sealed class RelogScheduler {
        public string CharacterName { get; private set; }
        public DateTime LoginAtUtc { get; private set; }
        public bool Pending { get; private set; }
        public bool LoginRequested { get; private set; }
        public void Schedule(string characterName, int delaySeconds = 185) {
            if (string.IsNullOrWhiteSpace(characterName)) throw new ArgumentException(nameof(characterName));
            if (delaySeconds < 0) throw new ArgumentOutOfRangeException(nameof(delaySeconds));
            CharacterName = characterName; LoginAtUtc = DateTime.UtcNow.AddSeconds(delaySeconds); LoginRequested = false; Pending = true;
        }
        public bool ShouldLogin(bool atCharacterSelection) { return Pending && !LoginRequested && atCharacterSelection && DateTime.UtcNow >= LoginAtUtc; }
        public void MarkLoginRequested() { LoginRequested = true; }
        public void Complete() { Pending = false; LoginRequested = false; }
        public void Cancel() { Complete(); }
        public int SecondsRemaining { get { return Pending ? Math.Max(0, (int)Math.Ceiling((LoginAtUtc-DateTime.UtcNow).TotalSeconds)) : 0; } }
    }
}
