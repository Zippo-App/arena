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
    /// <summary>Two enemies, or more, in an empty place, with the real data and the real attacks.</summary>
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

            public void Jump(bool isPressed) => WantsToJump = isPressed;

            public override void Tick(float deltaSeconds)
            {
            }
        }

        private readonly List<GameObject> _created = new List<GameObject>();
        private readonly List<FighterBody> _bodies = new List<FighterBody>();
        private GameCatalog _catalog;

        protected List<AttackHit> Hits { get; } = new List<AttackHit>();
        protected List<GroundContact> Contacts { get; } = new List<GroundContact>();
        protected List<EffectView> Shown { get; } = new List<EffectView>();
        protected AttackSystem Attacks { get; private set; }
        protected FighterBody Owner { get; private set; }
        protected FighterBody Enemy { get; private set; }

        [TearDown]
        public void RemoveObjects()
        {
            Attacks.Clear();
            foreach (GameObject item in _created) Object.DestroyImmediate(item);
            _created.Clear();
            _bodies.Clear();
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
            Contacts.Clear();
            Shown.Clear();

            // Far from everything that an open scene can contain.
            Owner = CreateBody("a", 0, Character(ownerId), new Vector3(1000f, 0f, 0f));
            Enemy = CreateBody("b", 1, Character(enemyId), new Vector3(1000f, 0f, meters));
            var effects = new EffectPool((prefab, parent) => Create(prefab.name), null);
            Attacks = new AttackSystem(
                _bodies, assets, _catalog.Hits, effects, Create("Match").transform, Player, Hits.Add, Contacts.Add, Shown.Add);
        }

        /// <summary>Somebody else in the match, after <see cref="Place"/>.</summary>
        protected FighterBody Add(string characterId, int team, Vector3 position) =>
            CreateBody("c" + _bodies.Count, team, Character(characterId), position);

        protected static void Look(FighterBody body, Vector3 point) => ((Aim)body.Controller).At(body.Chest, point);

        protected void Wait(float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                Physics.SyncTransforms();
                Attacks.Tick(Frame);
            }
        }

        /// <summary>A shot of an ability, aimed at a point.</summary>
        protected void Launch(FighterBody from, AbilityData ability, Vector3 point, int shot = 0)
        {
            Look(from, point);
            Attacks.Launch(from, new AbilityRelease(ability, Fighter.NoComboAttack), Attacks.Aim(from, ability, shot));
        }

        /// <summary>Solid ground under the two fighters, or a wall.</summary>
        protected void Build(Vector3 center, Vector3 size, Quaternion rotation = default)
        {
            GameObject item = Create("Block");
            item.transform.SetPositionAndRotation(center, rotation == default ? Quaternion.identity : rotation);
            item.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        /// <summary>Like <see cref="Wait"/>, with a body that moves on its own.</summary>
        protected void Move(FighterBody body, float seconds)
        {
            for (float elapsed = 0f; elapsed < seconds; elapsed += Frame)
            {
                body.Tick(Frame);
                body.Animate(Frame);
                Physics.SyncTransforms();
                Attacks.Tick(Frame);
            }
        }

        /// <summary>One frame with the jump pressed. Returns how much the body went up.</summary>
        protected float Jump(FighterBody body)
        {
            var aim = (Aim)body.Controller;
            float start = body.Transform.position.y;
            aim.Jump(true);
            Move(body, Frame);
            aim.Jump(false);
            return body.Transform.position.y - start;
        }

        private CharacterData Player(FighterBody body) => Character(body.Fighter.CharacterId);

        private FighterBody CreateBody(string id, int team, CharacterData character, Vector3 position)
        {
            var player = new MatchPlayer(id, id, character.Id, team, 0, 0f, 0f);
            var fighter = new Fighter(player, false, character, _catalog.Fatigue, _catalog.Combos, _catalog.Ultimate, new EventBus());
            GameObject model = Create(id);
            model.transform.position = position;
            var body = new FighterBody(fighter, _catalog.Movement, model) { Controller = new Aim() };
            // Outside Play physics never runs a step, so the raycasts would find the collider where it was before its center was set.
            // Turning it off and on builds it again in the right place.
            body.Teleport(position);
            _bodies.Add(body);
            return body;
        }

        private GameObject Create(string name)
        {
            var item = new GameObject(name);
            _created.Add(item);
            return item;
        }
    }
}
