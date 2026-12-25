using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    /// <summary>
    /// The match seen from a machine that is not the host. The local fighter moves at once,
    /// everything else follows what the host sends. Attacks are only drawn: hits are decided by the host.
    /// </summary>
    public sealed class GuestMatch : MatchRunner
    {
        /// <summary>About three packets, so a lost one does not stop the movement.</summary>
        private const float DelaySeconds = 0.1f;

        private float _lastStateTime = float.NegativeInfinity;

        private FighterBody LocalBody => Bodies.First(body => body.Fighter.IsLocal);

        protected override IFighter CreateFighter(SpawnedPlayer player, CharacterData character)
        {
            var fighter = new GuestFighter(
                player.Player, player.Control == PlayerControl.Local, character, Setup.Catalog);
            fighter.Used += OnUsed;
            return fighter;
        }

        protected override FighterController CreateController(FighterBody body, SpawnedPlayer player) =>
            new NetworkController(DelaySeconds, body.Transform);

        protected override void OnBegin() => Listen(Setup.Events.Subscribe<FighterEliminated>(OnEliminated));

        protected override void TickBody(FighterBody body, float deltaSeconds)
        {
            if (body.Controller is NetworkController network)
            {
                network.Tick(deltaSeconds);
                body.Follow(network.Position, network.Yaw);
                return;
            }

            TickController(body, deltaSeconds);
            if (!IsWaiting) ((GuestFighter)body.Fighter).Tick(deltaSeconds);
            body.Tick(deltaSeconds);
        }

        /// <summary>Only the local fighter releases moves here. The others arrive as messages.</summary>
        protected override void OnReleased(FighterBody body, AbilityRelease release, int shot)
        {
            AbilityData ability = release.Ability;
            if (AttackSystem.Handles(ability))
            {
                AttackPlacement placement = Attacks.Aim(body, ability, shot);
                if (ability.Delivery == AbilityDelivery.Dive) body.Dive(placement.Direction, ability.MetersPerSecond);
                Attacks.Launch(body, release, placement);
            }
            if (ability.Delivery == AbilityDelivery.Dash) body.Dash(ability);
        }

        protected override void OnHit(AttackHit hit)
        {
        }

        protected override void OnStepped(GroundContact contact)
        {
        }

        protected override void SendPacket()
        {
            FighterBody body = LocalBody;
            if (!body.Fighter.IsAlive) return;
            Setup.Channel.SendToHost(
                MatchMessages.Begin(MatchMessage.Pose)
                    .Float(Clock)
                    .Vector(body.Transform.position)
                    .Float(body.Controller.Yaw)
                    .Vector(body.Controller.AimOrigin)
                    .Vector(body.Controller.AimPoint)
                    .ToArray(), false);
        }

        protected override void OnMessage(string senderId, PacketReader message)
        {
            var kind = message.Enum<MatchMessage>();
            switch (kind)
            {
                case MatchMessage.State:
                    OnState(message);
                    break;
                case MatchMessage.Release:
                    OnRemoteRelease(message);
                    break;
                case MatchMessage.Move:
                    OnRemoteMove(message);
                    break;
                case MatchMessage.Push:
                    LocalBody.Push(message.Vector(), message.Float(), message.Float(), message.Float(), message.Float());
                    break;
                case MatchMessage.Slam:
                    LocalBody.Slam();
                    break;
                case MatchMessage.Pull:
                    LocalBody.Pull(message.Vector(), message.Float(), message.Float(), message.Float(), message.Float());
                    break;
                case MatchMessage.Attach:
                    FighterBody owner = MatchMessages.ItemAt(Bodies, message.Byte());
                    AbilityData ability = MatchMessages.ItemAt(CharacterOf(owner).AllAbilities, message.Byte());
                    Attacks.Attach(owner, ability, MatchMessages.ItemAt(Bodies, message.Byte()));
                    break;
                case MatchMessage.Correction:
                    LocalBody.Teleport(message.Vector());
                    break;
                case MatchMessage.Event:
                    MatchMessages.PublishEvent(message, Setup.Events);
                    break;
                default:
                    throw new InvalidPacketException($"messaggio inatteso: {kind}");
            }
        }

        private void OnState(PacketReader message)
        {
            float time = message.Float();
            if (time <= _lastStateTime) return;
            _lastStateTime = time;

            foreach (FighterBody body in Bodies)
            {
                Vector3 position = message.Vector();
                float yaw = message.Float();
                float pitch = message.Float();
                ((GuestFighter)body.Fighter).Apply(MatchMessages.ReadState(message, Setup.Catalog));
                if (body.Controller is NetworkController network)
                {
                    network.Receive(time, position, yaw);
                    network.ReceiveAim(position, position + Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward);
                }
            }
        }

        private void OnRemoteMove(PacketReader message)
        {
            FighterBody body = MatchMessages.ItemAt(Bodies, message.Byte());
            AbilityData ability = MatchMessages.ItemAt(CharacterOf(body).AllAbilities, message.Byte());
            if (body.Fighter.IsLocal) return;
            body.Play(ability);
            ShowGesture(body, ability);
        }

        private void OnRemoteRelease(PacketReader message)
        {
            FighterBody body = MatchMessages.ItemAt(Bodies, message.Byte());
            AbilityData ability = MatchMessages.ItemAt(CharacterOf(body).AllAbilities, message.Byte());
            var placement = new AttackPlacement(message.Vector(), message.Vector());
            // The local fighter has already shown its own attack.
            if (!body.Fighter.IsLocal && AttackSystem.Handles(ability))
                Attacks.Launch(body, new AbilityRelease(ability, Fighter.NoComboAttack), placement);
        }

        private void OnEliminated(FighterEliminated eliminated)
        {
            FighterBody body = Bodies.FirstOrDefault(candidate => candidate.Fighter.PlayerId == eliminated.PlayerId);
            if (body == null) return;
            ((GuestFighter)body.Fighter).Defeat();
            body.Remove();
        }

        /// <summary>With the aim of this moment, so the host sees the same structure under the crosshair.</summary>
        private void OnUsed(CombatInput input) =>
            Setup.Channel.SendToHost(
                MatchMessages.Begin(MatchMessage.Command)
                    .Byte((int)input)
                    .Vector(LocalBody.Controller.AimOrigin)
                    .Vector(LocalBody.Controller.AimPoint)
                    .ToArray(), true);
    }
}
