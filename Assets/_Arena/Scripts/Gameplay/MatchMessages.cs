using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Combat;
using Arena.Core;
using Arena.Data;
using UnityEngine;

namespace Arena.Gameplay
{
    internal enum MatchMessage
    {
        // From a guest to the host.
        /// <summary>Where the guest is and where it aims. Not reliable.</summary>
        Pose = 0,
        Command = 1,
        // From the host to the guests.
        /// <summary>Positions and values of everybody. Not reliable.</summary>
        State = 10,
        Release = 11,
        /// <summary>The host did not accept a movement.</summary>
        Correction = 12,
        Event = 13,
        /// <summary>Somebody begins the gesture of an ability.</summary>
        Move = 14,
        /// <summary>A hit throws the guest who receives this.</summary>
        Push = 15,
        /// <summary>A hit throws down the guest who receives this.</summary>
        Slam = 16,
        /// <summary>An area draws the guest who receives this to its center.</summary>
        Pull = 17,
        /// <summary>An ability stays on who it has hit.</summary>
        Attach = 18,
        /// <summary>Another round begins: its number and who is still in the match.</summary>
        Round = 19
    }

    /// <summary>How match messages are written and read. Fighters are identified by their place in the match.</summary>
    internal static class MatchMessages
    {
        private const int NoCombo = 255;

        private enum EventKind
        {
            HitLanded = 0,
            ComboStarted = 1,
            ComboCompleted = 2,
            ComboMissed = 3,
            SignatureCancelUsed = 4,
            BurnoutChanged = 5,
            FighterEliminated = 6,
            MatchEnded = 7,
            FatigueRecovered = 8,
            RoundEnded = 9
        }

        public static PacketWriter Begin(MatchMessage message) => new PacketWriter().Byte((int)message);

        public static PacketWriter Vector(this PacketWriter writer, Vector3 value) =>
            writer.Float(value.x).Float(value.y).Float(value.z);

        public static Vector3 Vector(this PacketReader reader) =>
            new Vector3(reader.Float(), reader.Float(), reader.Float());

        public static void WriteState(PacketWriter writer, IFighterView fighter, GameCatalog catalog)
        {
            writer.Float(fighter.Health).Float(fighter.Fatigue).Float(fighter.DodgeSurchargeLeft).Float(fighter.UltimatePercent).Bool(fighter.IsInBurnout);
            writer.Byte(fighter.ComboHits.Count);
            foreach (CombatInput hit in fighter.ComboHits) writer.Byte((int)hit);
            writer.Byte(IndexOf(fighter.CancellableComboId, CombosOf(fighter, catalog)));

            writer.Byte(fighter.Statuses.Count);
            if (fighter.Statuses.Count == 0) return;
            List<string> statusIds = catalog.Statuses.Select(status => status.Id).ToList();
            foreach (StatusStacks active in fighter.Statuses) writer.Byte(statusIds.IndexOf(active.StatusId)).Byte(active.Stacks);
        }

        public static FighterState ReadState(PacketReader reader, IFighterView fighter, GameCatalog catalog)
        {
            float health = reader.Float();
            float fatigue = reader.Float();
            float dodgeSurcharge = reader.Float();
            float ultimate = reader.Float();
            bool burnout = reader.Bool();
            var hits = new CombatInput[reader.Byte()];
            for (int index = 0; index < hits.Length; index++) hits[index] = reader.Enum<CombatInput>();
            int combo = reader.Byte();
            string comboId = combo == NoCombo ? null : ItemAt(CombosOf(fighter, catalog), combo).Id;

            var statuses = new StatusStacks[reader.Byte()];
            for (int index = 0; index < statuses.Length; index++)
                statuses[index] = new StatusStacks(ItemAt(catalog.Statuses, reader.Byte()).Id, reader.Byte());
            return new FighterState(health, fatigue, dodgeSurcharge, ultimate, burnout, hits, comboId, statuses);
        }

        public static T ItemAt<T>(IReadOnlyList<T> items, int index) =>
            index < items.Count ? items[index] : throw new InvalidPacketException($"{typeof(T).Name} {index} inesistente");

        /// <summary>Sends every event that the interface of a guest needs.</summary>
        public static IDisposable[] ForwardEvents(IEventBus events, Action<byte[]> send)
        {
            PacketWriter Begin(EventKind kind) => MatchMessages.Begin(MatchMessage.Event).Byte((int)kind);
            return new[]
            {
                events.Subscribe<HitLanded>(hit =>
                    send(Begin(EventKind.HitLanded).Text(hit.AttackerId).Text(hit.TargetId).Float(hit.Damage).Bool(hit.IsHeadShot).ToArray())),
                events.Subscribe<ComboStarted>(combo =>
                    send(Begin(EventKind.ComboStarted).Text(combo.PlayerId).ToArray())),
                events.Subscribe<ComboCompleted>(combo =>
                    send(Begin(EventKind.ComboCompleted).Text(combo.PlayerId).Text(combo.ComboId).ToArray())),
                events.Subscribe<FatigueRecovered>(recovered =>
                    send(Begin(EventKind.FatigueRecovered).Text(recovered.PlayerId).Float(recovered.Amount).ToArray())),
                events.Subscribe<ComboMissed>(combo =>
                    send(Begin(EventKind.ComboMissed).Text(combo.PlayerId).ToArray())),
                events.Subscribe<SignatureCancelUsed>(cancel =>
                    send(Begin(EventKind.SignatureCancelUsed).Text(cancel.PlayerId).Text(cancel.ComboId).ToArray())),
                events.Subscribe<BurnoutChanged>(burnout =>
                    send(Begin(EventKind.BurnoutChanged).Text(burnout.PlayerId).Bool(burnout.Active).ToArray())),
                events.Subscribe<FighterEliminated>(eliminated =>
                    send(Begin(EventKind.FighterEliminated).Text(eliminated.PlayerId).Text(eliminated.AttackerId).ToArray())),
                events.Subscribe<MatchEnded>(ended =>
                    send(Begin(EventKind.MatchEnded).Int(ended.WinningTeam).ToArray())),
                events.Subscribe<RoundEnded>(ended =>
                    send(Begin(EventKind.RoundEnded).Int(ended.WinningTeam).ToArray()))
            };
        }

        /// <summary>Publishes on this machine an event that happened on the host.</summary>
        public static void PublishEvent(PacketReader reader, IEventBus events)
        {
            var kind = reader.Enum<EventKind>();
            switch (kind)
            {
                case EventKind.HitLanded:
                    events.Publish(new HitLanded(reader.Text(), reader.Text(), reader.Float(), reader.Bool()));
                    break;
                case EventKind.ComboStarted:
                    events.Publish(new ComboStarted(reader.Text()));
                    break;
                case EventKind.ComboCompleted:
                    events.Publish(new ComboCompleted(reader.Text(), reader.Text()));
                    break;
                case EventKind.FatigueRecovered:
                    events.Publish(new FatigueRecovered(reader.Text(), reader.Float()));
                    break;
                case EventKind.ComboMissed:
                    events.Publish(new ComboMissed(reader.Text()));
                    break;
                case EventKind.SignatureCancelUsed:
                    events.Publish(new SignatureCancelUsed(reader.Text(), reader.Text()));
                    break;
                case EventKind.BurnoutChanged:
                    events.Publish(new BurnoutChanged(reader.Text(), reader.Bool()));
                    break;
                case EventKind.FighterEliminated:
                    events.Publish(new FighterEliminated(reader.Text(), reader.Text()));
                    break;
                case EventKind.MatchEnded:
                    events.Publish(new MatchEnded(reader.Int()));
                    break;
                case EventKind.RoundEnded:
                    events.Publish(new RoundEnded(reader.Int()));
                    break;
            }
        }

        private static IReadOnlyList<ComboDefinition> CombosOf(IFighterView fighter, GameCatalog catalog)
        {
            catalog.TryGetCharacter(fighter.CharacterId, out CharacterData character);
            return character.Combos;
        }

        private static int IndexOf(string comboId, IReadOnlyList<ComboDefinition> combos)
        {
            for (int index = 0; index < combos.Count; index++)
                if (combos[index].Id == comboId) return index;
            return NoCombo;
        }
    }
}
