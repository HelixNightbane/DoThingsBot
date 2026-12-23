namespace DoThingsBot.Navigation
{
    internal sealed class NavigationLocation
    {
        public string Name { get; set; }

        public string TravelMethod { get; set; } = "local";

        public string DestinationPosition { get; set; } = "";

        public int Heading { get; set; }
    }
}