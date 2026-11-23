namespace LiteGame.Business.Lobby.Rooms.Logic.Contracts
{
    public readonly struct LobbyMapOption
    {
        public LobbyMapOption(int id, string name)
        {
            Id = id;
            Name = name ?? string.Empty;
        }

        public int Id { get; }
        public string Name { get; }
    }
}
