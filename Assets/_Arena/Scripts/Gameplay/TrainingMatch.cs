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

        protected override ITrainingControls Training => this;
        private FighterBody Local => Bodies.First(body => body.Fighter.IsLocal);
        private IEnumerable<FighterBody> Dummies => Bodies.Where(body => !body.Fighter.IsLocal);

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
            Setup.Events.Publish(new LocalFighterChanged(body.Fighter));
        }

        public void SetFatigue(float value) => FighterOf(Local).SetFatigue(value);

        public void StartBurnout() => SetFatigue(Setup.Catalog.Fatigue.MaxFatigue);

        public void EndBurnout() => SetFatigue(0f);

        public void FillUltimate() => FighterOf(Local).FillUltimate();

        public void RestoreDummies()
        {
            foreach (FighterBody dummy in Dummies) Restore(dummy);
        }

        /// <summary>The players are the local one and then the dummies, in the order of the data.</summary>
        protected override FighterController CreateController(FighterBody body, SpawnedPlayer player) =>
            new DummyController(body.Transform, Setup.Catalog.Training.Dummies[IndexOf(body) - 1]);

        protected override void OnBegin()
        {
            base.OnBegin();
            Listen(Setup.Events.Subscribe<HitLanded>(hit => _lastHits[hit.TargetId] = Clock));
        }

        /// <summary>There is no winner here.</summary>
        protected override void OnFrameEnd()
        {
            TrainingData rules = Setup.Catalog.Training;
            foreach (FighterBody dummy in Dummies)
            {
                if (!_lastHits.TryGetValue(dummy.Fighter.PlayerId, out float lastHit)) continue;
                float wait = dummy.Fighter.IsAlive ? rules.RecoverySeconds : rules.RespawnSeconds;
                if (Clock - lastHit >= wait) Restore(dummy);
            }
        }

        private void Restore(FighterBody dummy)
        {
            _lastHits.Remove(dummy.Fighter.PlayerId);
            bool wasAlive = dummy.Fighter.IsAlive;
            FighterOf(dummy).Restore();
            if (!wasAlive) dummy.Return(((DummyController)dummy.Controller).Home);
        }
    }
}
