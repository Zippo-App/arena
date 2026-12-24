using System.Collections.Generic;
using Arena.Core;

namespace Arena.Settings
{
    /// <summary>Options that depend on the player's machine, such as screen resolutions.</summary>
    public interface ISystemChoices
    {
        /// <summary>Never empty.</summary>
        IReadOnlyList<SettingChoice> GetChoices(string settingId);
        string GetDefault(string settingId);
    }
}
