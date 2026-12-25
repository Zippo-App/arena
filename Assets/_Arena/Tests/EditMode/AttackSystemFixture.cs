using System.Collections.Generic;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>Two enemies in an empty place, with the real data and the real attacks.</summary>
    public abstract class AttackSystemFixture
    {
        private const float Frame = 0.02f;

        private sealed class Aim : FighterController
        {
            public void At(Vector3 origin, Vector3 point)
            {
                AimOrigin = origin;
                AimPoint = point;
            }

            public override void Tick(float deltaSeconds)
            {
            }
        }

        private readonly List<GameObject> _created = new List<GameObject>();
        private GameCatalog _catalog;

        protected List<AttackHit> Hits { get; } = new List<AttackHit>();
        protected AttackSystem Attacks { get; private set; }
        protected FighterBody Owner { get; private set; }
        protected FighterBody Enemy { get; private set; }

        [TearDown]
        public void RemoveObjects()
        {
            Attacks.Clear();
            foreach (GameObject item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        protected CharacterData Character(string id)
        {
            Assert.IsTrue(_catalog.TryGetCharacter(id, out CharacterData character), id);
            return character;
        }

        protected void Place(string ownerId, string enemyId, float meters)
        {
            _catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            var assets = AssetDatabase.LoadAssetAtPath<GameplayAssets>("Assets/_Arena/Prefabs/GPL_Assets.asset");
            Hits.Clear();

            // Far from everything that an open scene can contain.
            Owner = CreateBody("a", 0, Character(ownerId), new Vector3(1000f, 0f, 0f));
            Enemy = CreateBody("b", 1, Character(enemyId), new Vector3(1000f, 0f, meters));
            var effects = new EffectPool((prefab, parent) => Create("Effect"), null);
            Attacks = new AttackSystem(
                new[] { Owner, Enemy }, assets, effects, Create("Match").transform, _ => Color.white, Hits.Add, _ => { });
        }

        protected static void Look(FighterBody body, Vector3 point) => ((Aim)body.Controller).At(body.Chest, point);

        protected void Wait(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                Physics.SyncTransforms();
                Attacks.Tick(Frame);
            }
        }

        private FighterBody CreateBody(string id, int team, CharacterData character, Vector3 position)
        {
            var player = new MatchPlayer(id, id, character.Id, team, 0, 0f, 0f);
            var fighter = new Fighter(player, false, character, _catalog.Fatigue, _catalog.Combos, _catalog.Ultimate, new EventBus());
            GameObject model = Create(id);
            model.transform.position = position;
            return new FighterBody(fighter, _catalog.Movement, model) { Controller = new Aim() };
        }

        private GameObject Create(string name)
        {
            var item = new GameObject(name);
            _created.Add(item);
            return item;
        }
    }
}
