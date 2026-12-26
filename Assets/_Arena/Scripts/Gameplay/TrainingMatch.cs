using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// The training area. Hits and rules are the ones of a match, but the opponents are dummies that
    /// stand up again and nothing ends until the player leaves.
    /// </summary>
    public sealed class TrainingMatch : HostMatch, ITrainingControls
    {
        /// <summary>When the last hit was taken.</summary>
        private readonly Dictionary<string, float> _lastHits = new Dictionary<string, float>();
        private readonly HashSet<TrainingAid> _aids = new HashSet<TrainingAid>();

        protected override ITrainingControls Training => this;
        private FighterBody Local => Bodies.First(body => body.Fighter.IsLocal);

        public void SelectCharacter(string characterId)
        {
            FighterBody current = Local;
            if (current.Fighter.CharacterId == characterId) return;

            Setup.Catalog.TryGetCharacter(characterId, out CharacterData character);
            GameObject model = Setup.CreateModel(character);
            model.transform.SetPositionAndRotation(current.Transform.position, current.Transform.rotation);
            var player = new MatchPlayer(
                current.Fighter.PlayerId, current.Fighter.DisplayName, characterId, current.Fighter.Team, 0, 0f, 0f);
            FighterBody body = ReplaceLocal(current, new SpawnedPlayer(player, PlayerControl.Local, model));
            foreach (TrainingAid aid in _aids) FighterOf(body).Set(aid, true);
            Setup.Events.Publish(new LocalFighterChanged(body.Fighter));
        }

        public void StartBurnout() => FighterOf(Local).SetFatigue(Setup.Catalog.Fatigue.MaxFatigue);

        public void ResetFatigue() => FighterOf(Local).SetFatigue(0f);

        public bool IsOn(TrainingAid aid) => _aids.Contains(aid);

        public void Set(TrainingAid aid, bool on)
        {
            if (on) _aids.Add(aid);
            else _aids.Remove(aid);
            FighterOf(Local).Set(aid, on);
        }

        /// <summary>The players are the local one and then the dummies, in the order of the data.</summary>
        protected override FighterController CreateController(FighterBody body, SpawnedPlayer player) =>
            new DummyController(body, Setup.Catalog.Training.Dummies[IndexOf(body) - 1]);

        protected override float MaxHealthOf(SpawnedPlayer player, CharacterData character) =>
            player.Control == PlayerControl.Local ? character.MaxHealth : Setup.Catalog.Training.DummyHealth;

        /// <summary>A dummy shoots, and a player who is eliminated could not go on.</summary>
        protected override void OnAdded(FighterBody body)
        {
            base.OnAdded(body);
            if (body.Fighter.IsLocal) FighterOf(body).Survive();
        }

        protected override void OnBegin()
        {
            base.OnBegin();
            Listen(Setup.Events.Subscribe<HitLanded>(hit => _lastHits[hit.TargetId] = Clock));
        }

        /// <summary>There is no winner here. Who is left alone for a while is whole again, also the player.</summary>
        protected override void OnFrameEnd()
        {
            TickAir();
            TrainingData rules = Setup.Catalog.Training;
            foreach (FighterBody body in Bodies)
            {
                if (!_lastHits.TryGetValue(body.Fighter.PlayerId, out float lastHit)) continue;
                float wait = body.Fighter.IsAlive ? rules.RecoverySeconds : rules.RespawnSeconds;
                if (Clock - lastHit >= wait) Restore(body);
            }
        }

        private void Restore(FighterBody body)
        {
            _lastHits.Remove(body.Fighter.PlayerId);
            bool wasAlive = body.Fighter.IsAlive;
            FighterOf(body).Restore();
            // Only the dummies can be eliminated.
            if (!wasAlive) body.Return(((DummyController)body.Controller).Home);
        }
    }
}
