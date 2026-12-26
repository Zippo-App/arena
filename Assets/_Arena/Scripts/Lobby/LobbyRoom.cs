using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;

namespace Arena.Lobby
{
    /// <summary>Everything a room needs to know about the content being played.</summary>
    public sealed class LobbyRules
    {
        public LobbyRules(
            string modeId, MatchFormat format, int teamCount, int playersPerTeam, int minPlayers,
            IEnumerable<string> arenaIds, IEnumerable<string> characterIds)
        {
            ModeId = modeId;
            Format = format;
            TeamCount = teamCount;
            PlayersPerTeam = playersPerTeam;
            MinPlayers = minPlayers;
            ArenaIds = new HashSet<string>(arenaIds);
            CharacterIds = new HashSet<string>(characterIds);
        }

        public string ModeId { get; }
        public MatchFormat Format { get; }
        public int TeamCount { get; }
        public int PlayersPerTeam { get; }
        public int MinPlayers { get; }
        public int MaxPlayers => TeamCount * PlayersPerTeam;
        public ISet<string> ArenaIds { get; }
        public ISet<string> CharacterIds { get; }
    }

    /// <summary>
    /// The authoritative room. It runs only on the host: other players receive the result of
    /// <see cref="CreateSnapshot"/>, so hidden picks never leave the host's machine.
    /// </summary>
    public sealed class LobbyRoom
    {
        private sealed class Player
        {
            public string Id;
            public string Name;
            public bool IsSimulated;
            public int Team;
            public string CharacterId;
            public bool IsReady;
            public float LoadProgress;
        }

        private readonly LobbyRules _rules;
        private readonly Random _random;
        private readonly List<Player> _players = new List<Player>();
        private string _arenaId;
        private RoomAccess _access = RoomAccess.Opening;
        private string _code = "";

        public LobbyRoom(LobbyRules rules, string arenaId, Random random)
        {
            if (!rules.ArenaIds.Contains(arenaId))
                throw new ArgumentException($"Arena '{arenaId}' non disponibile per {rules.ModeId}");

            _rules = rules;
            _random = random;
            _arenaId = arenaId;
        }

        public LobbyPhase Phase { get; private set; } = LobbyPhase.Gathering;
        public bool IsFull => _players.Count >= _rules.MaxPlayers;

        /// <summary>The first player in the room. When they leave, the next one takes over.</summary>
        private string HostId => _players.Count > 0 ? _players[0].Id : null;

        public void Open(string code)
        {
            _access = RoomAccess.Open;
            _code = code;
        }

        public void StayOffline()
        {
            _access = RoomAccess.Offline;
            _code = "";
        }

        public LobbyResult Join(string playerId, string displayName, bool isSimulated = false)
        {
            if (Phase != LobbyPhase.Gathering) return LobbyResult.WrongPhase;
            if (Find(playerId) != null) return LobbyResult.AlreadyJoined;
            if (IsFull) return LobbyResult.RoomFull;

            _players.Add(new Player { Id = playerId, Name = displayName, IsSimulated = isSimulated, Team = SmallestTeam() });
            return LobbyResult.Ok;
        }

        public LobbyResult Leave(string playerId)
        {
            Player player = Find(playerId);
            if (player == null) return LobbyResult.UnknownPlayer;

            _players.Remove(player);
            if (Phase == LobbyPhase.Gathering)
            {
                TryStartLoading();
            }
            else if (_players.Select(other => other.Team).Distinct().Count() < 2)
            {
                ReturnToGathering();
            }
            else if (Phase == LobbyPhase.Loading)
            {
                TryOpenBarrier();
            }
            return LobbyResult.Ok;
        }

        public LobbyResult SelectArena(string playerId, string arenaId)
        {
            if (Phase != LobbyPhase.Gathering) return LobbyResult.WrongPhase;
            if (playerId != HostId) return LobbyResult.HostOnly;
            if (!_rules.ArenaIds.Contains(arenaId)) return LobbyResult.UnknownArena;

            _arenaId = arenaId;
            return LobbyResult.Ok;
        }

        public LobbyResult LockCharacter(string playerId, string characterId)
        {
            Player player = Find(playerId);
            if (player == null) return LobbyResult.UnknownPlayer;
            if (Phase != LobbyPhase.Gathering) return LobbyResult.WrongPhase;
            if (player.CharacterId != null) return LobbyResult.CharacterAlreadyLocked;
            if (characterId != RandomCharacter.Id && !_rules.CharacterIds.Contains(characterId)) return LobbyResult.UnknownCharacter;

            player.CharacterId = characterId;
            return LobbyResult.Ok;
        }

        public LobbyResult UnlockCharacter(string playerId)
        {
            Player player = Find(playerId);
            if (player == null) return LobbyResult.UnknownPlayer;
            if (Phase != LobbyPhase.Gathering) return LobbyResult.WrongPhase;
            if (player.IsReady) return LobbyResult.AlreadyReady;
            if (player.CharacterId == null) return LobbyResult.CharacterNotLocked;

            player.CharacterId = null;
            return LobbyResult.Ok;
        }

        public LobbyResult SetReady(string playerId, bool ready)
        {
            Player player = Find(playerId);
            if (player == null) return LobbyResult.UnknownPlayer;
            if (Phase != LobbyPhase.Gathering) return LobbyResult.WrongPhase;
            if (player.CharacterId == null) return LobbyResult.CharacterNotLocked;

            player.IsReady = ready;
            TryStartLoading();
            return LobbyResult.Ok;
        }

        /// <summary>Progress never goes back. The match starts when the last player reaches 1.</summary>
        public LobbyResult ReportLoadProgress(string playerId, float progress)
        {
            Player player = Find(playerId);
            if (player == null) return LobbyResult.UnknownPlayer;
            if (Phase != LobbyPhase.Loading) return LobbyResult.WrongPhase;

            player.LoadProgress = Math.Max(player.LoadProgress, Math.Min(progress, 1f));
            TryOpenBarrier();
            return LobbyResult.Ok;
        }

        public LobbyResult EndMatch(string playerId)
        {
            if (Phase != LobbyPhase.InMatch) return LobbyResult.WrongPhase;
            if (playerId != HostId) return LobbyResult.HostOnly;

            ReturnToGathering();
            return LobbyResult.Ok;
        }

        public LobbySnapshot CreateSnapshot(string viewerId)
        {
            bool picksAreRevealed = Phase != LobbyPhase.Gathering;
            List<LobbyPlayerView> views = _players.Select(player => new LobbyPlayerView(
                player.Id,
                player.Name,
                player.Team,
                player.Id == HostId,
                player.Id == viewerId,
                player.IsSimulated,
                player.CharacterId != null,
                picksAreRevealed || player.Id == viewerId ? player.CharacterId : null,
                player.IsReady,
                player.LoadProgress)).ToList();

            return new LobbySnapshot(
                Phase, _access, _code, _rules.ModeId, _arenaId, _rules.Format,
                _rules.TeamCount, _rules.PlayersPerTeam, _rules.MinPlayers, views);
        }

        private void TryStartLoading()
        {
            if (_players.Count < _rules.MinPlayers || !_players.All(player => player.IsReady)) return;

            // Only now, so not even who has asked for it knows the character before the others.
            foreach (Player player in _players.Where(player => player.CharacterId == RandomCharacter.Id))
                player.CharacterId = _rules.CharacterIds.ElementAt(_random.Next(_rules.CharacterIds.Count));
            Phase = LobbyPhase.Loading;
        }

        private void TryOpenBarrier()
        {
            if (_players.All(player => player.LoadProgress >= 1f)) Phase = LobbyPhase.InMatch;
        }

        private void ReturnToGathering()
        {
            Phase = LobbyPhase.Gathering;
            foreach (Player player in _players)
            {
                player.CharacterId = null;
                player.IsReady = false;
                player.LoadProgress = 0f;
            }
        }

        private int SmallestTeam() =>
            Enumerable.Range(0, _rules.TeamCount).OrderBy(team => _players.Count(player => player.Team == team)).First();

        private Player Find(string playerId) => _players.Find(player => player.Id == playerId);
    }
}
