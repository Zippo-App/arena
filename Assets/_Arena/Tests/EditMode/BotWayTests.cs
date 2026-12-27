using System.Collections.Generic;
using Arena.Combat;
using Arena.Data;
using Arena.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Arena.Tests
{
    /// <summary>A simulated opponent, and a target that stands still on a raised floor.</summary>
    public sealed class BotWayTests : AttackSystemFixture
    {
        private const float Frame = 0.02f;
        private const float FloorMeters = 2.4f;
        private static readonly Vector3 OnTheFloor = new Vector3(1000f, FloorMeters, 10f);

        [SetUp]
        public void PlaceAndBuild()
        {
            Random.InitState(7);
            Place("fuoco", "terra", 10f);
            Build(new Vector3(1000f, -0.5f, 0f), new Vector3(50f, 1f, 50f));
            Build(new Vector3(1000f, FloorMeters / 2f, 10f), new Vector3(12f, FloorMeters, 8f));
            Enemy.Teleport(OnTheFloor);
            Physics.SyncTransforms();
        }

        [Test]
        public void Ground_WithoutARamp_HasNoWayUp()
        {
            WalkableGround ground = ReadGround();

            Assert.IsFalse(ground.TryFindWay(Owner.Transform.position, OnTheFloor, new List<Vector3>()));
        }

        [Test]
        public void Ground_WithARamp_GoesAroundToClimbIt()
        {
            BuildRamp();
            var way = new List<Vector3>();

            Assert.IsTrue(ReadGround().TryFindWay(Owner.Transform.position, OnTheFloor, way));
            Assert.IsTrue(way.Exists(point => point.x > 1008f), "la strada passa dalla rampa");
            for (int index = 1; index < way.Count; index++)
                Assert.Less(Mathf.Abs(way[index].y - way[index - 1].y), 0.8f, "nessun salto fra un punto e l'altro");
        }

        [Test]
        public void Bot_ReachesATargetOnARaisedFloor_AndStaysThere()
        {
            BuildRamp();
            BotController bot = CreateBot();

            float seconds = 0f;
            while (Owner.Transform.position.y < FloorMeters - 0.1f && seconds < 15f) seconds += Step(bot);
            Assert.Less(seconds, 15f, "il BOT non è salito");

            for (float elapsed = 0f; elapsed < 8f; elapsed += Step(bot)) { }
            // Turning around the target it can stand at the top of the ramp.
            Assert.Greater(Owner.Transform.position.y, FloorMeters - 0.6f, "il BOT è sceso");
        }

        [Test]
        public void Bot_ComesDownToATargetOnTheGround()
        {
            BuildRamp();
            BotController bot = CreateBot();
            Owner.Teleport(OnTheFloor);
            Enemy.Teleport(new Vector3(1000f, 0f, -8f));
            Physics.SyncTransforms();

            float seconds = 0f;
            while (Owner.Transform.position.y > 0.2f && seconds < 15f) seconds += Step(bot);

            Assert.Less(seconds, 15f, "il BOT non è sceso");
        }

        [Test]
        public void Bot_DoesNotStayOnTheHeadOfTheTarget()
        {
            BotController bot = CreateBot();
            Owner.Teleport(OnTheFloor + Vector3.up * 1.9f);
            Physics.SyncTransforms();

            float seconds = 0f;
            while (Owner.Transform.position.y > FloorMeters + 0.3f && seconds < 3f) seconds += Step(bot);

            Assert.Less(seconds, 3f, "il BOT è rimasto sulla testa");
        }

        private float Step(BotController bot)
        {
            bot.Tick(Frame);
            ((Fighter)Owner.Fighter).Tick(Frame);
            Owner.Tick(Frame);
            Physics.SyncTransforms();
            return Frame;
        }

        private BotController CreateBot()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/_Arena/Data/CAT_Game.asset");
            var bot = new BotController(
                Owner, new[] { Owner, Enemy }, Character("fuoco"), catalog.Bots, catalog.Combos.Combos, new Vector2(12f, 28f), new WalkableGround());
            Owner.Controller = bot;
            return bot;
        }

        private WalkableGround ReadGround()
        {
            var ground = new WalkableGround();
            for (int turn = 0; turn < 200 && !ground.IsComplete; turn++) ground.Grow(Owner.Transform.position, 100);
            Assert.IsTrue(ground.IsComplete);
            return ground;
        }

        /// <summary>On the right side of the raised floor, from the ground to its edge.</summary>
        private void BuildRamp()
        {
            const float Meters = 5.5f;
            float degrees = Mathf.Atan2(FloorMeters, Meters) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, -degrees);
            Vector3 center = new Vector3(1006f + Meters / 2f, FloorMeters / 2f, 10f) - rotation * Vector3.up * 0.25f;
            Build(center, new Vector3(Mathf.Sqrt(Meters * Meters + FloorMeters * FloorMeters) + 0.05f, 0.5f, 3f), rotation);
        }
    }
}
