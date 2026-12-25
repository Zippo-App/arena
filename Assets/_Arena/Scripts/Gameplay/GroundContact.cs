using Arena.Data;

namespace Arena.Gameplay
{
    /// <summary>An enemy is on a mark of the ground. For a crack this is repeated in every frame.</summary>
    public readonly struct GroundContact
    {
        public GroundContact(FighterBody owner, FighterBody target, StatusEffectData status, int stacks)
        {
            Owner = owner;
            Target = target;
            Status = status;
            Stacks = stacks;
        }

        public FighterBody Owner { get; }
        public FighterBody Target { get; }
        public StatusEffectData Status { get; }
        public int Stacks { get; }
    }
}
