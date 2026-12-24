namespace Arena.Core
{
    /// <summary>
    /// The six combat commands. Values are serialized in data assets:
    /// add new entries at the end and never renumber the existing ones.
    /// </summary>
    public enum CombatInput
    {
        /// <summary>Shift</summary>
        Dodge = 0,
        /// <summary>MS, left mouse button</summary>
        Light = 1,
        /// <summary>MD, right mouse button</summary>
        Heavy = 2,
        /// <summary>E</summary>
        Signature = 3,
        /// <summary>F</summary>
        Utility = 4,
        /// <summary>Q</summary>
        Ultimate = 5
    }
}
