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
    public class HostMatch : MatchRunner
    {
        /// <summary>Short, because this is also how far in the past guests are hit.</summary>
        private const float GuestDelaySeconds = 0.05f;
        private const float SecondsBetweenCorrections = 0.2f;
        /// <summary>The countdown of a guest can end a little earlier than here.</summary>
        private const float EarlyCommandSeconds = 0.4f;
        /// <summary>To see how the round ended before everybody goes back.</summary>
        private const float SecondsBetweenRounds = 3f;
        /// <summary>From higher a guest who is thrown down goes on with the usual allowance.</summary>
        private const float SlamAllowanceMeters = 10f;
        /// <summary>Hits that repeat keep the target up instead of throwing it higher and higher.</summary>
        private const float MinRepeatedLiftMeters = 0.4f;

        /// <summary>A lifted fighter can still touch the ground, and a guest hears about it later.</summary>
        private const float TakeOffSeconds = 0.4f;

        /// <summary>A fighter lifted by an ability, until it lands.</summary>
        private sealed class Lifted
        {
            public StatusEffectData Status;
            public string SourceId;
            public float SecondsToTakeOff;
        }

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
        private readonly Dictionary<FighterBody, Lifted> _lifted = new Dictionary<FighterBody, Lifted>();
        /// <summary>Players who left the room: they do not come back in the next round.</summary>
        private readonly HashSet<string> _absent = new HashSet<string>();
        private readonly MatchScore _score = new MatchScore();
        /// <summary>Read once, and shared by the simulated opponents.</summary>
        private readonly WalkableGround _ground = new WalkableGround();
        private float _nextRoundTime;

        public override void KeepOnly(ICollection<string> playerIds)
        {
            foreach (FighterBody body in Bodies)
            {
                if (HasEnded || playerIds.Contains(body.Fighter.PlayerId)) continue;
                _absent.Add(body.Fighter.PlayerId);
                if (!body.Fighter.IsAlive) continue;
                FighterOf(body).TakeDamage(body.Fighter.Health);
                Eliminate(body, null);
            }
        }

        protected override IFighter CreateFighter(SpawnedPlayer player, CharacterData character) =>
            new Fighter(
                player.Player, player.Control == PlayerControl.Local, character,
                Setup.Catalog.Fatigue, Setup.Catalog.Combos, Setup.Catalog.Ultimate, Setup.Events, MaxHealthOf(player, character));

        protected virtual float MaxHealthOf(SpawnedPlayer player, CharacterData character) => character.MaxHealth;

        protected override FighterController CreateController(FighterBody body, SpawnedPlayer player)
        {
            if (player.Control == PlayerControl.Simulated)
                return new BotController(
                    body, Bodies, CharacterOf(body), Setup.Catalog.Bots, Setup.Catalog.Combos.Combos, Setup.Arena.EngagementRangeMeters, _ground);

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

        protected override void OnAdded(FighterBody body)
        {
            FighterOf(body).StatusDamaged += (attackerId, damage) => Damage(body, attackerId, damage);
            body.Fighter.MoveStarted += ability =>
            {
                // A guest leaps on its own machine as soon as the move begins. Up, and down again along the dive.
                if (ability.Delivery == AbilityDelivery.Dive && _guests.TryGetValue(body.Fighter.PlayerId, out Guest guest))
                    guest.Budget.Grant(ability.LeapMeters * 2f + ability.RangeMeters);
            };
        }

        protected override void OnBegin()
        {
            if (_guests.Count == 0) return;
            foreach (IDisposable subscription in MatchMessages.ForwardEvents(Setup.Events, message => Setup.Channel.SendToGuests(message, true)))
                Listen(subscription);
            foreach (FighterBody body in Bodies)
                body.Fighter.MoveStarted += ability => Setup.Channel.SendToGuests(
                    MatchMessages.Begin(MatchMessage.Move).Byte(IndexOf(body)).Byte(IndexOf(body, ability)).ToArray(), true);
        }

        protected override void TickBody(FighterBody body, float deltaSeconds)
        {
            if (_guests.TryGetValue(body.Fighter.PlayerId, out Guest guest))
            {
                guest.Budget.Tick(deltaSeconds);
                guest.Controller.Tick(deltaSeconds);
                if (!IsWaiting) FighterOf(body).Tick(deltaSeconds);
                body.Follow(guest.Controller.Position, guest.Controller.Yaw);
                return;
            }

            TickController(body, deltaSeconds);
            if (!IsWaiting) FighterOf(body).Tick(deltaSeconds);
            // Damage over time can have eliminated it just now.
            if (body.Fighter.IsAlive) body.Tick(deltaSeconds);
        }

        /// <summary>After all the attacks of the frame, so fighters who fall together are treated the same.</summary>
        protected override void OnFrameEnd()
        {
            if (HasEnded) return;
            if (IsRoundOver)
            {
                if (Clock >= _nextRoundTime) BeginNextRound();
                return;
            }
            TickAir();
            if (TryFindWinner(out int winner)) EndRound(winner);
        }

        /// <summary>False while the round goes on.</summary>
        private bool TryFindWinner(out int winner)
        {
            winner = MatchEnded.NoTeam;
            foreach (FighterBody body in Bodies)
            {
                if (!body.Fighter.IsAlive) continue;
                if (winner != MatchEnded.NoTeam && winner != body.Fighter.Team)
                {
                    if (!IsTimeOver) return false;
                    winner = RoundJudge.WinnerOnTime(Bodies.Select(other => other.Fighter));
                    return true;
                }
                winner = body.Fighter.Team;
            }
            return true;
        }

        /// <summary>A draw gives no round to anybody, so in a longer match it is played again.</summary>
        private void EndRound(int winner)
        {
            _score.Add(winner);
            if (!Setup.Format.HasManyRounds || Setup.Format.IsWonWith(_score.Of(winner)))
            {
                Setup.Events.Publish(new MatchEnded(winner));
                return;
            }
            _nextRoundTime = Clock + SecondsBetweenRounds;
            Setup.Events.Publish(new RoundEnded(winner));
        }

        private void BeginNextRound()
        {
            int number = Round + 1;
            List<bool> isPresent = Bodies.Select(body => !_absent.Contains(body.Fighter.PlayerId)).ToList();
            PacketWriter message = MatchMessages.Begin(MatchMessage.Round).Int(number);
            foreach (bool present in isPresent) message.Bool(present);
            Setup.Channel.SendToGuests(message.ToArray(), true);

            _lifted.Clear();
            foreach (Guest guest in _guests.Values) guest.LastPosition = StartOf(guest.Body);
            BeginRound(number, isPresent);
        }

        protected override void RestartFighter(FighterBody body) => FighterOf(body).BeginRound();

        protected override void OnReleased(FighterBody body, AbilityRelease release, int shot)
        {
            AbilityData ability = release.Ability;
            if (AttackSystem.Handles(ability))
            {
                AttackPlacement placement = Attacks.Aim(body, ability, shot);
                if (ability.Delivery == AbilityDelivery.Dive && !_guests.ContainsKey(body.Fighter.PlayerId))
                    body.Dive(placement.Direction, ability.MetersPerSecond);
                Attacks.Launch(body, release, placement);
                Setup.Channel.SendToGuests(
                    MatchMessages.Begin(MatchMessage.Release)
                        .Byte(IndexOf(body))
                        .Byte(IndexOf(body, ability))
                        .Vector(placement.Position)
                        .Vector(placement.Direction)
                        .ToArray(), true);
            }
            else
            {
                body.Fighter.ResolveAttack(release.ComboAttackId, false);
            }

            if (ability.Delivery != AbilityDelivery.Dash) return;
            // A guest has already started the dash on its own machine.
            if (_guests.TryGetValue(body.Fighter.PlayerId, out Guest guest))
                guest.Budget.Grant(ability.RangeMeters + ability.AirJumpMeters * 2f);
            else body.Dash(ability);
        }

        protected override void OnHit(AttackHit hit)
        {
            if (IsDecided || !hit.Target.Fighter.IsAlive) return;

            Fighter target = FighterOf(hit.Target);
            TargetEffect effect = hit.Ability.Target;

            float damage = hit.Damage;
            if (hit.IsHeadShot) damage *= Setup.Catalog.Hits.HeadDamageMultiplier;
            Damage(hit.Target, hit.Attacker.Fighter.PlayerId, damage, hit.IsHeadShot);
            if (!target.IsAlive || IsDecided) return;
            if (!hit.IsTick && hit.Ability.Attached.Exists) Attach(hit);

            if (hit.StatusStacks > 0) target.AddStatus(hit.Status, hit.StatusStacks, hit.Attacker.Fighter.PlayerId);
            bool goesInAir = hit.StatusStacks > 0 && hit.Status.MarksAirborne;
            if (goesInAir)
                _lifted[hit.Target] = new Lifted { Status = hit.Status, SourceId = hit.Attacker.Fighter.PlayerId, SecondsToTakeOff = TakeOffSeconds };
            switch (hit.Motion)
            {
                case HitMotion.Push:
                    float lift = effect.LiftMeters;
                    if (hit.IsTick && lift > 0f) lift = Mathf.Max(MinRepeatedLiftMeters, lift - hit.Target.MetersAboveGround());
                    Push(hit.Target, hit.Direction, effect.PushMeters, lift, goesInAir ? 1f - hit.Status.FallSlowPercent / 100f : 1f);
                    break;
                case HitMotion.Slam:
                    Slam(hit.Target);
                    break;
                case HitMotion.Pull:
                    Pull(hit.Target, hit.Center, hit.Ability);
                    break;
                case HitMotion.Carry:
                    Push(hit.Target, hit.Direction, hit.CarryMeters, 0f, 1f, hit.Ability.MetersPerSecond);
                    break;
            }
        }

        /// <summary>Only the host knows for sure who was hit, so guests wait for its word.</summary>
        private void Attach(AttackHit hit)
        {
            StatusEffectData stun = CharacterOf(hit.Attacker).StunEffect;
            if (hit.Ability.Attached.Stuns) FighterOf(hit.Target).AddStatus(stun, 1, hit.Attacker.Fighter.PlayerId);
            Attacks.Attach(hit.Attacker, hit.Ability, hit.Target);
            Setup.Channel.SendToGuests(
                MatchMessages.Begin(MatchMessage.Attach)
                    .Byte(IndexOf(hit.Attacker)).Byte(IndexOf(hit.Attacker, hit.Ability)).Byte(IndexOf(hit.Target)).ToArray(), true);
        }

        /// <summary>
        /// The status of who flies lasts until the ground. It is for the master of the air and for their enemies,
        /// also after an ordinary jump. Only who was lifted by an ability comes down more slowly.
        /// It goes to everybody with the other values, so guests see it too.
        /// </summary>
        protected void TickAir()
        {
            foreach (FighterBody body in Bodies) TickAir(body, Time.deltaTime);
        }

        private void TickAir(FighterBody body, float deltaSeconds)
        {
            bool isAirborne = body.Fighter.IsAlive && body.IsAirborne;
            if (_lifted.TryGetValue(body, out Lifted lifted))
            {
                lifted.SecondsToTakeOff -= deltaSeconds;
                if (body.Fighter.IsAlive && (isAirborne || lifted.SecondsToTakeOff > 0f)) FighterOf(body).AddStatus(lifted.Status, 1, lifted.SourceId);
                else _lifted.Remove(body);
            }

            if (!isAirborne || _lifted.ContainsKey(body)) return;
            FighterBody master = MarksAirborne(body) ? body : EnemyWhoMarks(body);
            if (master != null) FighterOf(body).AddStatus(CharacterOf(master).StatusEffect, 1, master.Fighter.PlayerId);
        }

        private FighterBody EnemyWhoMarks(FighterBody body)
        {
            foreach (FighterBody other in Bodies)
                if (other.Fighter.IsAlive && other.Fighter.Team != body.Fighter.Team && MarksAirborne(other)) return other;
            return null;
        }

        private bool MarksAirborne(FighterBody body)
        {
            StatusEffectData status = CharacterOf(body).StatusEffect;
            return status != null && status.MarksAirborne;
        }

        protected override void OnStepped(GroundContact contact)
        {
            if (!IsDecided) FighterOf(contact.Target).AddStatus(contact.Status, contact.Stacks, contact.Owner.Fighter.PlayerId);
        }

        /// <summary>The attacker may already be out of the match, when a status effect goes on without them.</summary>
        private void Damage(FighterBody target, string attackerId, float damage, bool isHeadShot = false)
        {
            if (IsDecided || !target.Fighter.IsAlive || damage <= 0f) return;

            float taken = FighterOf(target).TakeDamage(damage);
            FighterBody attacker = Bodies.First(body => body.Fighter.PlayerId == attackerId);
            FighterOf(attacker).OnDamageDealt(taken);
            FighterOf(attacker).Heal(taken * Attacks.HealPercentOf(attacker) / 100f);
            Setup.Events.Publish(new HitLanded(attackerId, target.Fighter.PlayerId, taken, isHeadShot));
            if (!target.Fighter.IsAlive) Eliminate(target, attackerId);
        }

        private void Push(FighterBody target, Vector3 direction, float pushMeters, float liftMeters, float fallMultiplier, float metersPerSecond = FighterBody.PushMetersPerSecond)
        {
            if (!_guests.TryGetValue(target.Fighter.PlayerId, out Guest guest))
            {
                target.Push(direction, pushMeters, liftMeters, fallMultiplier, metersPerSecond);
                return;
            }
            // Up and down again.
            guest.Budget.Grant(pushMeters + liftMeters * 2f);
            Setup.Channel.SendToGuest(
                target.Fighter.PlayerId,
                MatchMessages.Begin(MatchMessage.Push)
                    .Vector(direction).Float(pushMeters).Float(liftMeters).Float(fallMultiplier).Float(metersPerSecond).ToArray(), true);
        }

        private void Slam(FighterBody target)
        {
            // On the ground the status ends at once.
            if (_lifted.TryGetValue(target, out Lifted lifted)) lifted.SecondsToTakeOff = 0f;
            if (!_guests.TryGetValue(target.Fighter.PlayerId, out Guest guest))
            {
                target.Slam();
                return;
            }
            guest.Budget.Grant(Mathf.Min(target.MetersAboveGround(), SlamAllowanceMeters));
            Setup.Channel.SendToGuest(target.Fighter.PlayerId, MatchMessages.Begin(MatchMessage.Slam).ToArray(), true);
        }

        private void Pull(FighterBody target, Vector3 center, AbilityData ability)
        {
            float metersPerSecond = ability.Lingering.PullMetersPerSecond;
            float height = ability.HeightMeters > 0f ? ability.HeightMeters : GroundShape.CommonHeightMeters;
            float seconds = ability.Lingering.Seconds;
            if (!_guests.TryGetValue(target.Fighter.PlayerId, out Guest guest))
            {
                target.Pull(center, metersPerSecond, ability.RadiusMeters, height, seconds);
                return;
            }
            guest.Budget.Grant(metersPerSecond * seconds);
            Setup.Channel.SendToGuest(
                target.Fighter.PlayerId,
                MatchMessages.Begin(MatchMessage.Pull)
                    .Vector(center).Float(metersPerSecond).Float(ability.RadiusMeters).Float(height).Float(seconds).ToArray(), true);
        }

        protected override void OnMessage(string senderId, PacketReader message)
        {
            if (!_guests.TryGetValue(senderId, out Guest guest)) return;

            var kind = message.Enum<MatchMessage>();
            switch (kind)
            {
                case MatchMessage.Pose:
                    // Sent before the guest knew that everybody went back to the start.
                    if (message.Int() != Round) break;
                    OnPose(guest, message.Float(), message.Vector(), message.Float(), message.Vector(), message.Vector());
                    break;
                case MatchMessage.Command:
                    if (message.Int() != Round) break;
                    var input = message.Enum<CombatInput>();
                    guest.Controller.ReceiveAim(message.Vector(), message.Vector());
                    if (!IsDecided && Clock >= FightTime - EarlyCommandSeconds) guest.Body.Fighter.TryUse(input);
                    break;
                default:
                    throw new InvalidPacketException($"messaggio inatteso: {kind}");
            }
        }

        protected override void SendPacket()
        {
            if (_guests.Count == 0) return;

            PacketWriter state = MatchMessages.Begin(MatchMessage.State).Int(Round).Float(Clock);
            foreach (FighterBody body in Bodies)
            {
                state.Vector(body.Transform.position).Float(body.Controller.Yaw).Float(body.Controller.Pitch);
                MatchMessages.WriteState(state, body.Fighter, Setup.Catalog);
            }
            Setup.Channel.SendToGuests(state.ToArray(), false);
        }

        private void OnPose(Guest guest, float time, Vector3 position, float yaw, Vector3 aimOrigin, Vector3 aimPoint)
        {
            if (time <= guest.LastTime) return;
            guest.LastTime = time;
            guest.Controller.ReceiveAim(aimOrigin, aimPoint);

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

        protected static Fighter FighterOf(FighterBody body) => (Fighter)body.Fighter;
    }
}
