using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Arena.Tests
{
    /// <summary>MD on an own pillar or wall throws it where the player looks.</summary>
    public sealed class StructureThrowTests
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

        private readonly List<AttackHit> _hits = new List<AttackHit>();
        private readonly List<GameObject> _created = new List<GameObject>();
        private GameCatalog _catalog;
        private CharacterData _terra;
        private AttackSystem _attacks;
        private FighterBody _owner;
        private FighterBody _enemy;

        [SetUp]
        public void PlaceFighters()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            _catalog.TryGetCharacter("terra", out _terra);
            var assets = AssetDatabase.LoadAssetAtPath<GameplayAssets>("Assets/_Arena/Prefabs/GPL_Assets.asset");
            _hits.Clear();

            // Far from everything that an open scene can contain.
            _owner = CreateBody("a", 0, new Vector3(1000f, 0f, 0f));
            _enemy = CreateBody("b", 1, new Vector3(1000f, 0f, 15f));
            var effects = new EffectPool((prefab, parent) => Create("Effect"), null);
            _attacks = new AttackSystem(
                new[] { _owner, _enemy }, assets, effects, Create("Match").transform, _ => Color.white, _hits.Add, _ => { });
        }

        [TearDown]
        public void RemoveObjects()
        {
            _attacks.Clear();
            foreach (GameObject item in _created) Object.DestroyImmediate(item);
            _created.Clear();
        }

        [TestCase(CombatInput.Signature)]
        [TestCase(CombatInput.Utility)]
        public void AimedStructure_FliesAndHitsOnce(CombatInput input)
        {
            Raise(input, 4f);
            Look(new Vector3(0f, 1.2f, 15f));
            Assert.IsTrue(_attacks.AimsAtStructure(_owner));

            Throw();
            Wait(2f);

            AttackHit hit = _hits.Single();
            Assert.AreSame(_enemy, hit.Target);
            Assert.AreEqual(_terra.StructureThrow.Damage, hit.Damage);
            Assert.Greater(hit.Direction.z, 0.9f);
            Assert.IsFalse(_attacks.AimsAtStructure(_owner), "la struttura non deve restare al suo posto");
        }

        [Test]
        public void StructureOutOfTheCrosshair_IsNotThrown()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(15f, 1.2f, 0f));

            _attacks.Grab(_owner);

            Assert.IsFalse(_attacks.HasGrabbed(_owner));
        }

        [Test]
        public void StructureOfAnEnemy_IsNotThrown()
        {
            Raise(CombatInput.Signature, 4f);
            ((Aim)_enemy.Controller).At(_enemy.Chest, _owner.Chest);

            Assert.IsFalse(_attacks.AimsAtStructure(_enemy));
        }

        [Test]
        public void EndedStructure_LeavesTheNormalHeavyAttack()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(0f, 1.2f, 15f));
            _attacks.Grab(_owner);

            Wait(5f);

            Assert.IsFalse(_attacks.HasGrabbed(_owner));
        }

        [Test]
        public void LookingAtItsFoot_ThrowsItForward()
        {
            Raise(CombatInput.Signature, 4f);
            Look(new Vector3(0f, 0f, 5f));
            _attacks.Grab(_owner);

            Vector3 direction = _attacks.Aim(_owner, _terra.StructureThrow).Direction;

            Assert.AreEqual(0f, direction.y, 0.001f);
            Assert.Greater(direction.z, 0.99f);
        }

        private void Raise(CombatInput input, float meters)
        {
            AbilityData ability = _terra.GetAbility(input);
            var release = new AbilityRelease(ability, Fighter.NoComboAttack);
            Vector3 position = _owner.Transform.position + new Vector3(0f, 0f, meters);
            _attacks.Launch(_owner, release, new AttackPlacement(position, Vector3.forward));
            Wait(ability.ImpactDelaySeconds + 0.1f);
            _hits.Clear();
        }

        /// <summary>The point is relative to the feet of the owner.</summary>
        private void Look(Vector3 point) => ((Aim)_owner.Controller).At(_owner.Chest, _owner.Transform.position + point);

        private void Throw()
        {
            AbilityData ability = _terra.StructureThrow;
            _attacks.Grab(_owner);
            _attacks.Launch(_owner, new AbilityRelease(ability, Fighter.NoComboAttack), _attacks.Aim(_owner, ability));
        }

        private void Wait(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                Physics.SyncTransforms();
                _attacks.Tick(Frame);
            }
        }

        private FighterBody CreateBody(string id, int team, Vector3 position)
        {
            var player = new MatchPlayer(id, id, _terra.Id, team, 0, 0f, 0f);
            var fighter = new Fighter(player, false, _terra, _catalog.Fatigue, _catalog.Combos, _catalog.Ultimate, new EventBus());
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
