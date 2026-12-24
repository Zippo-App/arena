using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// The match that counts. It runs on the machine of the host, or alone when playing offline,
    /// and it is the only one that decides hits, damage and the result.
    /// </summary>
    public sealed class HostMatch : MatchRunner
    {
        /// <summary>Short, because this is also how far in the past guests are hit.</summary>
        private const float GuestDelaySeconds = 0.05f;
        private const float SecondsBetweenCorrections = 0.2f;

        /// <summary>What the host remembers about a player on another machine.</summary>
        private sealed class Guest
        {
            public FighterBody Body;
            public NetworkController Controller;
            public MovementBudget Budget;
            public Vector3 LastPosition;
            public float LastTime = float.NegativeInfinity;
            public float NextCorrection;
        }

        private readonly Dictionary<string, Guest> _guests = new Dictionary<string, Guest>();

        public override void KeepOnly(ICollection<string> playerIds)
        {
            foreach (FighterBody body in Bodies)
            {
                if (HasEnded || !body.Fighter.IsAlive || playerIds.Contains(body.Fighter.PlayerId)) continue;
                FighterOf(body).TakeDamage(body.Fighter.Health);
                Eliminate(body, null);
            }
        }

        protected override IFighter CreateFighter(SpawnedPlayer player, CharacterData character) =>
            new Fighter(
                player.Player, player.Control == PlayerControl.Local, character,
                Setup.Catalog.Fatigue, Setup.Catalog.Combos, Setup.Catalog.Ultimate, Setup.Events);

        protected override FighterController CreateController(FighterBody body, SpawnedPlayer player)
        {
            if (player.Control == PlayerControl.Simulated)
                return new BotController(body, Bodies, Setup.Catalog.Bots, Setup.Catalog.Combos.Combos, Setup.Arena.EngagementRangeMeters);

            var controller = new NetworkController(GuestDelaySeconds, body.Transform);
            _guests.Add(body.Fighter.PlayerId, new Guest
            {
                Body = body,
                Controller = controller,
                Budget = new MovementBudget(CharacterOf(body).MoveSpeed),
                LastPosition = body.Transform.position
            });
            return controller;
        }

        protected override void OnBegin()
        {
            if (_guests.Count == 0) return;
            foreach (IDisposable subscription in MatchMessages.ForwardEvents(Setup.Events, message => Setup.Channel.SendToGuests(message, true)))
                Listen(subscription);
        }

        protected override void TickBody(FighterBody body, float deltaSeconds)
        {
            if (_guests.TryGetValue(body.Fighter.PlayerId, out Guest guest))
            {
                guest.Budget.Tick(deltaSeconds);
                guest.Controller.Tick(deltaSeconds);
                FighterOf(body).Tick(deltaSeconds);
                body.Follow(guest.Controller.Position, guest.Controller.Yaw);
                return;
            }

            TickController(body, deltaSeconds);
            FighterOf(body).Tick(deltaSeconds);
            body.Tick(deltaSeconds);
        }

        /// <summary>After all the attacks of the frame, so fighters who fall together are treated the same.</summary>
        protected override void OnFrameEnd()
        {
            if (HasEnded) return;
            List<int> teams = Bodies.Where(body => body.Fighter.IsAlive).Select(body => body.Fighter.Team).Distinct().ToList();
            if (teams.Count <= 1) Setup.Events.Publish(new MatchEnded(teams.Count == 1 ? teams[0] : MatchEnded.NoTeam));
        }

        protected override void OnReleased(FighterBody body, AbilityRelease release)
        {
            AbilityData ability = release.Ability;
            if (AttackSystem.Handles(ability))
            {
                AttackPlacement placement = Attacks.Aim(body, ability);
                Attacks.Launch(body, release, placement);
                Setup.Channel.SendToGuests(
                    MatchMessages.Begin(MatchMessage.Release)
                        .Byte(IndexOf(body))
                        .Byte(CharacterOf(body).AllAbilities.ToList().IndexOf(ability))
                        .Vector(placement.Position)
                        .Vector(placement.Direction)
                        .ToArray(), true);
                return;
            }

            if (ability.Delivery == AbilityDelivery.Dash)
            {
                // A guest has already started the dash on its own machine.
                if (_guests.TryGetValue(body.Fighter.PlayerId, out Guest guest)) guest.Budget.Grant(ability.RangeMeters);
                else body.Dash(ability);
            }
            body.Fighter.ResolveAttack(release.ComboAttackId, false);
        }

        protected override void OnHit(FighterBody attacker, FighterBody target, float damage)
        {
            if (HasEnded || !target.Fighter.IsAlive) return;

            FighterOf(target).TakeDamage(damage);
            FighterOf(attacker).OnDamageDealt(damage);
            Setup.Events.Publish(new HitLanded(attacker.Fighter.PlayerId, target.Fighter.PlayerId, damage));
            if (!target.Fighter.IsAlive) Eliminate(target, attacker.Fighter.PlayerId);
        }

        protected override void OnMessage(string senderId, PacketReader message)
        {
            if (!_guests.TryGetValue(senderId, out Guest guest)) return;

            var kind = message.Enum<MatchMessage>();
            switch (kind)
            {
                case MatchMessage.Pose:
                    OnPose(guest, message.Float(), message.Vector(), message.Float(), message.Vector());
                    break;
                case MatchMessage.Command:
                    var input = message.Enum<CombatInput>();
                    if (!HasEnded) guest.Body.Fighter.TryUse(input);
                    break;
                default:
                    throw new InvalidPacketException($"messaggio inatteso: {kind}");
            }
        }

        protected override void SendPacket()
        {
            if (_guests.Count == 0) return;

            PacketWriter state = MatchMessages.Begin(MatchMessage.State).Float(Clock);
            foreach (FighterBody body in Bodies)
            {
                state.Vector(body.Transform.position).Float(body.Controller.Yaw);
                MatchMessages.WriteState(state, body.Fighter, Setup.Catalog.Combos);
            }
            Setup.Channel.SendToGuests(state.ToArray(), false);
        }

        private void OnPose(Guest guest, float time, Vector3 position, float yaw, Vector3 aimPoint)
        {
            if (time <= guest.LastTime) return;
            guest.LastTime = time;
            guest.Controller.ReceiveAim(aimPoint);

            if (guest.Budget.TrySpend((position - guest.LastPosition).magnitude))
            {
                guest.LastPosition = position;
                guest.Controller.Receive(time, position, yaw);
            }
            else if (Clock >= guest.NextCorrection)
            {
                guest.NextCorrection = Clock + SecondsBetweenCorrections;
                Setup.Channel.SendToGuest(
                    guest.Body.Fighter.PlayerId,
                    MatchMessages.Begin(MatchMessage.Correction).Vector(guest.LastPosition).ToArray(), true);
            }
        }

        private void Eliminate(FighterBody body, string attackerId)
        {
            body.Remove();
            Setup.Events.Publish(new FighterEliminated(body.Fighter.PlayerId, attackerId));
        }

        private static Fighter FighterOf(FighterBody body) => (Fighter)body.Fighter;

        private int IndexOf(FighterBody body)
        {
            for (int index = 0; index < Bodies.Count; index++)
                if (Bodies[index] == body) return index;
            throw new ArgumentException("combattente estraneo al match");
        }
    }
}
